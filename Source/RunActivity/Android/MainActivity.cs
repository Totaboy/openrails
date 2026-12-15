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

using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using ORTS.Common.Platform;
using ORTS.Settings;

namespace Orts.Droid
{
    /// <summary>
    /// Android entry point. The activity takes the place of <c>Program.Main</c>: it installs
    /// the Android platform services, creates the game and hands it to the MonoGame view.
    /// </summary>
    [Activity(
        Label = "Open Rails",
        MainLauncher = true,
        Theme = "@style/MainTheme",
        AlwaysRetainTaskState = true,
        LaunchMode = LaunchMode.SingleInstance,
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
    public class MainActivity : Microsoft.Xna.Framework.AndroidGameActivity
    {
        Orts.Viewer3D.Processes.Game game;

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            PlatformServices.Current = new AndroidPlatformServices(this);

            // Copy the bundled Content (shaders, textures, web assets) out of the APK so the
            // existing file based loaders find it under the application directory.
            AndroidAssets.ExtractContent(this);

            var arguments = new string[0];
            var settings = new UserSettings(arguments);

            game = new Orts.Viewer3D.Processes.Game(settings);
            game.PushState(new Orts.Viewer3D.Processes.GameStateRunActivity(arguments));

            SetContentView((View)game.Services.GetService(typeof(View)));
            game.Run();
        }
    }
}
