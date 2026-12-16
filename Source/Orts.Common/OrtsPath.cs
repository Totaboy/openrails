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
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace ORTS.Common
{
    /// <summary>
    /// Helpers for building and accessing file system paths. MSTS content stores many path
    /// fragments with Windows directory separators and relies on the Windows file system
    /// being case insensitive. On non-Windows platforms these helpers normalize separators,
    /// resolve existing paths case-insensitively and filter directory listings ignoring case,
    /// so the same content loads on Android and Linux. On Windows all values are passed
    /// through unchanged.
    /// </summary>
    public static class OrtsPath
    {
        static readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> DirectoryCache =
            new ConcurrentDictionary<string, ConcurrentDictionary<string, string>>(StringComparer.Ordinal);
        static readonly ConcurrentDictionary<string, Regex> PatternCache =
            new ConcurrentDictionary<string, Regex>(StringComparer.Ordinal);

        /// <summary>
        /// Converts Windows directory separators in a path or path fragment to the separator of
        /// the current platform. Empty or null values are returned as <see cref="string.Empty"/>.
        /// </summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
#if WINDOWS
            return path;
#else
            return path.Replace('\\', Path.DirectorySeparatorChar);
#endif
        }

        /// <summary>
        /// Combines path fragments after normalizing Windows separators inside each fragment.
        /// </summary>
        public static string Combine(params string[] parts)
        {
            if (parts == null || parts.Length == 0)
                return string.Empty;

            var normalized = new string[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                normalized[i] = Normalize(parts[i]);
            return Path.Combine(normalized);
        }

        /// <summary>
        /// Resolves an existing file or directory path case-insensitively on platforms with a
        /// case-sensitive file system. If nothing matches, the normalized path is returned so
        /// the caller produces its normal "not found" behaviour. On Windows the input is
        /// returned unchanged.
        /// </summary>
        public static string Resolve(string path)
        {
            if (string.IsNullOrEmpty(path))
                return path;
#if WINDOWS
            return path;
#else
            var normalized = Normalize(path);
            if (File.Exists(normalized) || Directory.Exists(normalized))
                return normalized;

            string full;
            try
            {
                full = Path.GetFullPath(normalized);
            }
            catch
            {
                return normalized;
            }
            if (File.Exists(full) || Directory.Exists(full))
                return full;

            var root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root))
                return normalized;

            var relative = full.Substring(root.Length);
            var parts = relative.Split(new[] { Path.DirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            var current = root;
            foreach (var part in parts)
            {
                var candidate = Path.Combine(current, part);
                if (File.Exists(candidate) || Directory.Exists(candidate))
                {
                    current = candidate;
                    continue;
                }

                var match = FindEntry(current, part);
                if (match == null)
                    return normalized;
                current = match;
            }
            return current;
#endif
        }

#if !WINDOWS
        static string FindEntry(string directory, string name)
        {
            if (!DirectoryCache.TryGetValue(directory, out var entries) || entries == null)
            {
                entries = BuildDirectoryCache(directory);
            }
            if (entries != null && entries.TryGetValue(name, out var match))
            {
                if (File.Exists(match) || Directory.Exists(match))
                    return match;
            }

            // The entry may have been added after the directory was cached; refresh once.
            entries = BuildDirectoryCache(directory);
            if (entries != null && entries.TryGetValue(name, out match))
            {
                if (File.Exists(match) || Directory.Exists(match))
                    return match;
            }
            return null;
        }

        static ConcurrentDictionary<string, string> BuildDirectoryCache(string directory)
        {
            var map = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    var name = Path.GetFileName(entry);
                    if (!string.IsNullOrEmpty(name))
                        map.TryAdd(name, entry);
                }
            }
            catch
            {
                return null;
            }
            DirectoryCache[directory] = map;
            return map;
        }
#endif

        /// <summary>
        /// Case-insensitive equivalent of <see cref="File.Exists(string)"/> on non-Windows
        /// platforms; identical to it on Windows.
        /// </summary>
        public static bool FileExists(string path)
        {
#if WINDOWS
            return File.Exists(path);
#else
            return File.Exists(Resolve(path));
#endif
        }

        /// <summary>
        /// Case-insensitive equivalent of <see cref="Directory.Exists(string)"/> on non-Windows
        /// platforms; identical to it on Windows.
        /// </summary>
        public static bool DirectoryExists(string path)
        {
#if WINDOWS
            return Directory.Exists(path);
#else
            return Directory.Exists(Resolve(path));
#endif
        }

        /// <summary>
        /// Returns all files in <paramref name="directory"/>, resolving the directory path
        /// case-insensitively on non-Windows platforms.
        /// </summary>
        public static string[] GetFiles(string directory)
        {
#if WINDOWS
            return Directory.GetFiles(directory);
#else
            return Directory.GetFiles(Resolve(directory));
#endif
        }

        /// <summary>
        /// Returns the files in <paramref name="directory"/> whose names match the wildcard
        /// <paramref name="pattern"/>, ignoring case on non-Windows platforms.
        /// </summary>
        public static string[] GetFiles(string directory, string pattern)
        {
            return GetFiles(directory, pattern, SearchOption.TopDirectoryOnly);
        }

        /// <summary>
        /// Returns the files in <paramref name="directory"/> (optionally recursively) whose
        /// names match the wildcard <paramref name="pattern"/>, ignoring case on non-Windows
        /// platforms.
        /// </summary>
        public static string[] GetFiles(string directory, string pattern, SearchOption searchOption)
        {
#if WINDOWS
            return Directory.GetFiles(directory, pattern, searchOption);
#else
            var resolved = Resolve(directory);
            if (!Directory.Exists(resolved))
                return Directory.GetFiles(resolved, pattern, searchOption);

            var files = searchOption == SearchOption.AllDirectories
                ? Directory.GetFiles(resolved, "*", SearchOption.AllDirectories)
                : Directory.GetFiles(resolved);
            return files.Where(file => MatchesPattern(Path.GetFileName(file), pattern)).ToArray();
#endif
        }

        /// <summary>
        /// Returns the subdirectories of <paramref name="directory"/>, resolving the directory
        /// path case-insensitively on non-Windows platforms.
        /// </summary>
        public static string[] GetDirectories(string directory)
        {
#if WINDOWS
            return Directory.GetDirectories(directory);
#else
            var resolved = Resolve(directory);
            return Directory.GetDirectories(resolved);
#endif
        }

        /// <summary>
        /// Matches a file name against a simple wildcard pattern (<c>*</c> and <c>?</c>)
        /// ignoring case.
        /// </summary>
        public static bool MatchesPattern(string name, string pattern)
        {
            if (name == null || pattern == null)
                return false;

            var regex = PatternCache.GetOrAdd(pattern, p =>
            {
                var expression = "^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".") + "$";
                return new Regex(expression, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);
            });
            return regex.IsMatch(name);
        }
    }
}
