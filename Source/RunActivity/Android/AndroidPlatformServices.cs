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
using System.IO;
using Android.App;
using Android.Content;
using Android.Widget;
using ORTS.Common.Platform;

namespace Orts.Droid
{
    /// <summary>
    /// Android implementation of the platform services. Android has no registry and no
    /// desktop dialogs, so the file based defaults are kept; only the content location and
    /// the display metrics need Android specific values.
    /// </summary>
    public sealed class AndroidPlatformServices : DefaultPlatformServices
    {
        readonly Context context;

        public AndroidPlatformServices(Context context)
        {
            this.context = context;

            // Settings, saves, logs and screenshots must live in a directory that is always
            // writable on Android; Environment.GetFolderPath is not reliable there.
            var files = context.FilesDir?.AbsolutePath;
            if (!string.IsNullOrEmpty(files))
                SettingsDirectory = Path.Combine(files, "OpenRails");

            // MSTS content cannot live inside the APK, so it is read from the app specific
            // external folder, which is writable without any runtime permission. Fall back
            // to the private files directory if external storage is not mounted.
            var external = context.GetExternalFilesDir(null)?.AbsolutePath;
            if (!string.IsNullOrEmpty(external))
                ContentRoot = Path.Combine(external, "OpenRails");
            else if (!string.IsNullOrEmpty(files))
                ContentRoot = Path.Combine(files, "OpenRails");
            else
                ContentRoot = Path.Combine(System.IO.Path.GetTempPath(), "OpenRails");
        }

        /// <summary>
        /// The APK assets are extracted to the private files directory on startup (see
        /// <see cref="AndroidAssets"/>), so the bundled Content folder lives below it.
        /// </summary>
        public override string ApplicationDirectory => context.FilesDir?.AbsolutePath ?? base.ApplicationDirectory;

        /// <summary>
        /// There is no modal message loop on Android, so the default (logging) behaviour is
        /// kept and a toast is posted when the message is important enough to be seen.
        /// </summary>
        public override void ShowMessage(string message, string caption, MessageKind kind)
        {
            base.ShowMessage(message, caption, kind);

            try
            {
                var text = caption + ": " + message;
                if (text.Length > 500)
                    text = text.Substring(0, 500) + "...";

                var activity = context as Activity;
                if (activity != null && !activity.IsFinishing)
                {
                    activity.RunOnUiThread(() => Toast.MakeText(activity, text, ToastLength.Long).Show());
                }
                else if (kind == MessageKind.Error || kind == MessageKind.Warning)
                {
                    Android.Util.Log.Error("OpenRails", text);
                }
            }
            catch
            {
                // Showing a message must never bring down the game.
            }
        }

        public override ScreenMetrics ScreenMetrics
        {
            get
            {
                var metrics = context.Resources?.DisplayMetrics;
                if (metrics == null)
                    return new ScreenMetrics(0, 0, 1f);

                return new ScreenMetrics(metrics.WidthPixels, metrics.HeightPixels, metrics.Density);
            }
        }
    }
}
