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

using System.IO;
using Android.Content;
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

            // MSTS content cannot live inside the APK, so it is read from the app specific
            // external folder, which is writable without any runtime permission.
            var external = context.GetExternalFilesDir(null)?.AbsolutePath;
            if (!string.IsNullOrEmpty(external))
                ContentRoot = Path.Combine(external, "OpenRails");
        }

        /// <summary>
        /// The APK assets are extracted to the private files directory on startup (see
        /// <see cref="AndroidAssets"/>), so the bundled Content folder lives below it.
        /// </summary>
        public override string ApplicationDirectory => context.FilesDir?.AbsolutePath ?? base.ApplicationDirectory;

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
