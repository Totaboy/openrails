// COPYRIGHT 2026 by the Open Rails project.
//
// This file is part of Open Rails.
//
// Open Rails is free software: you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
//
// Open Rails is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU General Public License for more details.
//
// You should have received a copy of the GNU General Public License
// along with Open Rails.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Android.Content;
using Android.Provider;
using AndroidUri = Android.Net.Uri;

namespace Orts.Droid
{
    /// <summary>
    /// How a folder picked through the Storage Access Framework is placed in the content root.
    /// </summary>
    public enum ImportMode
    {
        Auto,
        ContentRoot,
        NewRoute,
        SelectedRoute,
    }

    public sealed class ImportResult
    {
        public int Files;
        public long Bytes;
        public string Destination;
    }

    /// <summary>
    /// Copies a folder tree selected through Android's folder picker into the Open Rails
    /// content folder. Android 11+ does not let ordinary file managers write into the
    /// application folders directly, so imports go through the system document provider.
    /// </summary>
    public static class ContentImporter
    {
        sealed class Entry
        {
            public string Id;
            public string Name;
            public bool IsDirectory;
        }

        static readonly string[] Projection =
        {
            DocumentsContract.Document.ColumnDocumentId,
            DocumentsContract.Document.ColumnDisplayName,
            DocumentsContract.Document.ColumnMimeType,
        };

        public static string GetDisplayName(ContentResolver resolver, AndroidUri documentUri)
        {
            try
            {
                using (var cursor = resolver.Query(documentUri, new[] { DocumentsContract.Document.ColumnDisplayName }, null, null, null))
                {
                    if (cursor != null && cursor.MoveToFirst())
                        return cursor.GetString(0);
                }
            }
            catch
            {
                // Providers are allowed to reject metadata queries; the caller has a fallback.
            }

            return null;
        }

        public static ImportResult Import(ContentResolver resolver, AndroidUri treeUri, string contentRoot, ImportMode mode, string selectedRouteFolder, Action<string> progress)
        {
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));
            if (treeUri == null)
                throw new ArgumentNullException(nameof(treeUri));
            if (string.IsNullOrEmpty(contentRoot))
                throw new InvalidOperationException("The Open Rails content folder is not available.");

            var treeDocumentId = DocumentsContract.GetTreeDocumentId(treeUri);
            var rootUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, treeDocumentId);
            var rootName = GetDisplayName(resolver, rootUri) ?? "Imported folder";
            var children = GetChildren(resolver, treeUri, treeDocumentId);
            var destination = ResolveDestination(contentRoot, rootName, children, mode, selectedRouteFolder);

            Directory.CreateDirectory(destination);
            progress?.Invoke("Importing " + rootName + "...");

            var result = new ImportResult { Destination = destination };
            foreach (var child in children)
                CopyEntry(resolver, treeUri, child, destination, result, progress);

            return result;
        }

        static string ResolveDestination(string contentRoot, string rootName, List<Entry> children, ImportMode mode, string selectedRouteFolder)
        {
            var routeRoot = Path.Combine(contentRoot, "ROUTES");
            var selectedRouteRoot = string.IsNullOrEmpty(selectedRouteFolder)
                ? null
                : Path.Combine(routeRoot, SanitizeName(selectedRouteFolder));

            switch (mode)
            {
                case ImportMode.ContentRoot:
                    return contentRoot;
                case ImportMode.NewRoute:
                    return Path.Combine(routeRoot, SanitizeName(rootName));
                case ImportMode.SelectedRoute:
                    if (selectedRouteRoot == null)
                        throw new InvalidOperationException("Select a route before importing into it.");
                    return selectedRouteRoot;
            }

            // A folder that is itself one of the MSTS content folders should be merged at
            // the matching level rather than being nested one level too deep.
            if (IsName(rootName, "ROUTES"))
                return routeRoot;
            if (IsName(rootName, "TRAINS"))
                return Path.Combine(contentRoot, "TRAINS");
            if (IsName(rootName, "CONSISTS"))
                return Path.Combine(contentRoot, "TRAINS", "CONSISTS");
            if (IsName(rootName, "TRAINSET"))
                return Path.Combine(contentRoot, "TRAINS", "TRAINSET");
            if (IsName(rootName, "GLOBAL"))
                return Path.Combine(contentRoot, "GLOBAL");
            if (IsName(rootName, "SOUND"))
                return Path.Combine(contentRoot, "SOUND");
            if (IsName(rootName, "ACTIVITIES") && selectedRouteRoot != null)
                return Path.Combine(selectedRouteRoot, "ACTIVITIES");
            if (IsName(rootName, "PATHS") && selectedRouteRoot != null)
                return Path.Combine(selectedRouteRoot, "PATHS");
            if (IsName(rootName, "SERVICES") && selectedRouteRoot != null)
                return Path.Combine(selectedRouteRoot, "SERVICES");

            // A complete addon usually contains one or more of the standard content folders.
            if (children.Any(child => child.IsDirectory && IsContentFolder(child.Name)))
                return contentRoot;

            // A route folder contains a .trk file directly in its root.
            if (children.Any(child => !child.IsDirectory && child.Name.EndsWith(".trk", StringComparison.OrdinalIgnoreCase)))
                return Path.Combine(routeRoot, SanitizeName(rootName));

            // An activity, path or service pack needs a route to belong to.
            if (selectedRouteRoot != null)
            {
                if (children.Any(child => !child.IsDirectory && child.Name.EndsWith(".act", StringComparison.OrdinalIgnoreCase)))
                    return Path.Combine(selectedRouteRoot, "ACTIVITIES");
                if (children.Any(child => !child.IsDirectory && child.Name.EndsWith(".pat", StringComparison.OrdinalIgnoreCase)))
                    return Path.Combine(selectedRouteRoot, "PATHS");
                if (children.Any(child => !child.IsDirectory && child.Name.EndsWith(".srv", StringComparison.OrdinalIgnoreCase)))
                    return Path.Combine(selectedRouteRoot, "SERVICES");
            }

            // Individual consist and trainset folders are common addon layouts.
            if (children.Any(child => !child.IsDirectory && child.Name.EndsWith(".con", StringComparison.OrdinalIgnoreCase)))
                return Path.Combine(contentRoot, "TRAINS", "CONSISTS");
            if (children.Any(child => !child.IsDirectory
                && (child.Name.EndsWith(".eng", StringComparison.OrdinalIgnoreCase)
                    || child.Name.EndsWith(".wag", StringComparison.OrdinalIgnoreCase)
                    || child.Name.EndsWith(".sd", StringComparison.OrdinalIgnoreCase))))
                return Path.Combine(contentRoot, "TRAINS", "TRAINSET", SanitizeName(rootName));

            // Unknown folder: merge it into the content root. The import dialog lets the
            // user choose another placement when automatic detection is not right.
            return contentRoot;
        }

        static bool IsContentFolder(string name)
        {
            return IsName(name, "ROUTES")
                || IsName(name, "TRAINS")
                || IsName(name, "CONSISTS")
                || IsName(name, "GLOBAL")
                || IsName(name, "SOUND")
                || IsName(name, "ACTIVITIES")
                || IsName(name, "PATHS")
                || IsName(name, "SERVICES");
        }

        static bool IsName(string value, string expected)
        {
            return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }

        static List<Entry> GetChildren(ContentResolver resolver, AndroidUri treeUri, string parentDocumentId)
        {
            var entries = new List<Entry>();
            var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, parentDocumentId);
            using (var cursor = resolver.Query(childrenUri, Projection, null, null, null))
            {
                if (cursor == null)
                    return entries;

                var idIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId);
                var nameIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName);
                var mimeIndex = cursor.GetColumnIndex(DocumentsContract.Document.ColumnMimeType);
                if (idIndex < 0 || nameIndex < 0 || mimeIndex < 0)
                    return entries;

                while (cursor.MoveToNext())
                {
                    var id = cursor.GetString(idIndex);
                    var name = cursor.GetString(nameIndex);
                    var mimeType = cursor.GetString(mimeIndex);
                    if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(name))
                        continue;

                    entries.Add(new Entry
                    {
                        Id = id,
                        Name = name,
                        IsDirectory = string.Equals(mimeType, DocumentsContract.Document.MimeTypeDir, StringComparison.Ordinal),
                    });
                }
            }

            return entries;
        }

        static void CopyEntry(ContentResolver resolver, AndroidUri treeUri, Entry entry, string destination, ImportResult result, Action<string> progress)
        {
            var name = SanitizeName(entry.Name);
            var target = Path.Combine(destination, name);

            if (entry.IsDirectory)
            {
                Directory.CreateDirectory(target);
                foreach (var child in GetChildren(resolver, treeUri, entry.Id))
                    CopyEntry(resolver, treeUri, child, target, result, progress);
                return;
            }

            var documentUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, entry.Id);
            using (var input = resolver.OpenInputStream(documentUri))
            {
                if (input == null)
                    return;

                long length;
                using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    input.CopyTo(output, 81920);
                    length = output.Length;
                }

                result.Files++;
                result.Bytes += length;
                if (result.Files % 25 == 0)
                    progress?.Invoke(string.Format("Imported {0} file(s)...", result.Files));
            }
        }

        static string SanitizeName(string name)
        {
            name = Path.GetFileName(name ?? string.Empty);
            foreach (var invalid in Path.GetInvalidFileNameChars())
                name = name.Replace(invalid, '_');

            name = name.Trim();
            if (name.Length == 0 || name == "." || name == "..")
                return "item";
            return name;
        }
    }
}
