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
using Android.Content.Res;

namespace Orts.Droid
{
    /// <summary>
    /// The game and simulation layers read their bundled content (shaders, textures, web
    /// assets) with ordinary file APIs, which cannot look inside an APK. On startup the
    /// assets are therefore copied into the app's private files directory, where they are
    /// exposed to the rest of the code through <see cref="AndroidPlatformServices.ApplicationDirectory"/>.
    /// </summary>
    public static class AndroidAssets
    {
        const string AssetRoot = "Content";

        /// <summary>
        /// Copy everything under the APK's <c>assets/Content</c> folder into
        /// <c>files/Content</c>. Existing files are replaced so an app update also refreshes
        /// the content.
        /// </summary>
        public static void ExtractContent(Context context)
        {
            var filesDir = context.FilesDir?.AbsolutePath;
            if (string.IsNullOrEmpty(filesDir))
                return;

            var assets = context.Assets;
            if (assets == null)
                return;

            ExtractDirectory(assets, AssetRoot, Path.Combine(filesDir, AssetRoot));
        }

        static void ExtractDirectory(AssetManager assets, string assetPath, string targetPath)
        {
            Directory.CreateDirectory(targetPath);

            var children = assets.List(assetPath);
            if (children == null)
                return;

            foreach (var child in children)
            {
                var childAssetPath = assetPath + "/" + child;
                var childTargetPath = Path.Combine(targetPath, child);

                // AssetManager.List returns the children for a directory and an empty array
                // for a file. Only directories are shipped (no empty ones), so this is exact.
                var grandChildren = assets.List(childAssetPath);
                if (grandChildren != null && grandChildren.Length > 0)
                {
                    ExtractDirectory(assets, childAssetPath, childTargetPath);
                    continue;
                }

                using (var input = assets.Open(childAssetPath))
                using (var output = File.Create(childTargetPath))
                {
                    input.CopyTo(output);
                }
            }
        }
    }
}
