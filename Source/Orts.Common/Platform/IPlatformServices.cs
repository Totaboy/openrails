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

namespace ORTS.Common.Platform
{
    /// <summary>
    /// Classification of a modal message, allowing a platform to pick an icon or severity.
    /// </summary>
    public enum MessageKind
    {
        Information,
        Warning,
        Error,
        Question,
    }

    /// <summary>
    /// Platform independent description of the display used by the game window.
    /// Replaces Windows Forms' <c>Screen</c> where only the primary display metrics are needed.
    /// </summary>
    public readonly struct ScreenMetrics
    {
        public ScreenMetrics(int width, int height, float density)
        {
            Width = width;
            Height = height;
            Density = density;
        }

        /// <summary>Width of the primary display in pixels.</summary>
        public int Width { get; }

        /// <summary>Height of the primary display in pixels.</summary>
        public int Height { get; }

        /// <summary>Scale factor between logical and physical pixels (1.0 when unknown).</summary>
        public float Density { get; }

        /// <summary>True when the platform did not provide any usable display metrics.</summary>
        public bool IsEmpty => Width <= 0 || Height <= 0;
    }

    /// <summary>
    /// Minimal set of operating system services required by the simulation, settings and
    /// content layers. Desktop implementations can supply richer behaviour (registry backed
    /// settings, Windows Forms dialogs and screen metrics) while mobile or headless hosts use
    /// the file based, non interactive defaults.
    /// </summary>
    /// <remarks>
    /// The single ambient instance is exposed through <see cref="PlatformServices.Current"/>.
    /// Hosts (for example the Android bootstrap) replace it during startup before any settings
    /// or content is loaded.
    /// </remarks>
    public interface IPlatformServices
    {
        /// <summary>True when running on Windows; used to keep Windows specific paths intact.</summary>
        bool IsWindows { get; }

        /// <summary>Directory where user settings are persisted on this platform.</summary>
        string SettingsDirectory { get; }

        /// <summary>
        /// Directory that contains the application's bundled <c>Content</c> folder (shaders,
        /// textures and web assets). On desktop this is the folder of the executable; on
        /// Android it is the app's private files directory, filled from the APK assets on
        /// startup.
        /// </summary>
        string ApplicationDirectory { get; }

        /// <summary>
        /// Root directory of the MSTS / Open Rails content installation (the folder that
        /// contains <c>ROUTES</c>, <c>TRAINS</c>, <c>GLOBAL</c>, ...). May be <c>null</c> when
        /// no content root has been configured yet.
        /// </summary>
        string ContentRoot { get; set; }

        /// <summary>
        /// Full path of the settings file for the given section. A <c>null</c> or empty section
        /// refers to the default settings file.
        /// </summary>
        string GetSettingsFilePath(string section);

        /// <summary>
        /// Create a <see cref="SettingsStore"/> for the given backing store. Implementations may
        /// ignore <paramref name="registryKey"/> on platforms without a registry.
        /// </summary>
        SettingsStore CreateSettingsStore(string filePath, string registryKey, string section);

        /// <summary>Metrics of the primary display, or an empty value when unknown.</summary>
        ScreenMetrics ScreenMetrics { get; }

        /// <summary>
        /// Show a modal message. Headless implementations should log the message and return
        /// immediately instead of blocking.
        /// </summary>
        void ShowMessage(string message, string caption, MessageKind kind);

        /// <summary>
        /// Ask the user to confirm an action. Headless implementations return <c>false</c> so
        /// that destructive actions are never taken implicitly.
        /// </summary>
        bool Confirm(string message, string caption);
    }

    /// <summary>
    /// Holds the ambient <see cref="IPlatformServices"/> implementation for the process.
    /// </summary>
    public static class PlatformServices
    {
        static IPlatformServices current = new DefaultPlatformServices();

        /// <summary>
        /// The active platform services. Hosts should assign their implementation during startup.
        /// </summary>
        public static IPlatformServices Current
        {
            get => current;
            set => current = value ?? throw new ArgumentNullException(nameof(value));
        }
    }
}
