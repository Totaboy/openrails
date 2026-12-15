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
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ORTS.Common.Platform
{
    /// <summary>
    /// Default, fully managed <see cref="IPlatformServices"/> implementation. It stores settings
    /// in INI files below the user's application data directory, takes the content root from the
    /// <c>ORTS_CONTENT_ROOT</c> (or legacy <c>ORTS_MSTS_PATH</c>) environment variable, and treats
    /// dialogs as log output. This is the fallback on Android and on other non Windows hosts; a
    /// host may still derive from it to provide richer implementations.
    /// </summary>
    public class DefaultPlatformServices : IPlatformServices
    {
        string contentRoot;

        public DefaultPlatformServices()
        {
            IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);
            SettingsDirectory = GetDefaultSettingsDirectory();
            contentRoot = Environment.GetEnvironmentVariable("ORTS_CONTENT_ROOT");
            if (string.IsNullOrEmpty(contentRoot))
                contentRoot = Environment.GetEnvironmentVariable("ORTS_MSTS_PATH");
        }

        public bool IsWindows { get; }

        public string SettingsDirectory { get; protected set; }

        public virtual string ApplicationDirectory => ApplicationInfo.ProcessDirectory;

        public string ContentRoot
        {
            get => contentRoot;
            set => contentRoot = value;
        }

        public virtual ScreenMetrics ScreenMetrics => new ScreenMetrics(0, 0, 1f);

        /// <summary>
        /// Pick the first usable per-user writable directory. Android returns the app private
        /// data folder for <see cref="Environment.SpecialFolder.ApplicationData"/>.
        /// </summary>
        static string GetDefaultSettingsDirectory()
        {
            var candidates = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.Personal),
            };

            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrEmpty(candidate))
                    return Path.Combine(candidate, "Open Rails");
            }

            return Path.Combine(AppContext.BaseDirectory, "Settings");
        }

        public string GetSettingsFilePath(string section)
        {
            Directory.CreateDirectory(SettingsDirectory);

            var fileName = string.IsNullOrEmpty(section)
                ? "OpenRails.ini"
                : "OpenRails." + SanitizeFileName(section) + ".ini";

            return Path.Combine(SettingsDirectory, fileName);
        }

        static string SanitizeFileName(string value)
        {
            foreach (var invalid in Path.GetInvalidFileNameChars())
                value = value.Replace(invalid, '_');

            return value.Replace('\\', '_').Replace('/', '_');
        }

        public SettingsStore CreateSettingsStore(string filePath, string registryKey, string section)
        {
            if (string.IsNullOrEmpty(filePath))
                filePath = GetSettingsFilePath(section);

            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            return new SettingsStoreLocalIni(filePath, section);
        }

        public virtual void ShowMessage(string message, string caption, MessageKind kind)
        {
            var line = string.Format("[{0}] {1}: {2}", kind, caption, message);
            Trace.WriteLine(line);
            Debug.WriteLine(line);
        }

        public virtual bool Confirm(string message, string caption)
        {
            // Headless default: never confirm destructive actions implicitly.
            ShowMessage(message, caption, MessageKind.Question);
            return false;
        }
    }
}
