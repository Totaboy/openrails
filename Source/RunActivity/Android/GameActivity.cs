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
using System.Linq;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;
using ORTS.Common.Platform;
using ORTS.Settings;

namespace Orts.Droid
{
    /// <summary>
    /// Hosts the Open Rails simulation. It takes the same command line tokens as the desktop
    /// activity runner (supplied by <see cref="MainActivity"/>) and runs them in MonoGame.
    /// </summary>
    [Activity(
        Label = "Open Rails",
        Exported = false,
        Theme = "@style/MainTheme",
        AlwaysRetainTaskState = true,
        LaunchMode = LaunchMode.SingleTop,
        ScreenOrientation = ScreenOrientation.Landscape,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenSize | ConfigChanges.UiMode)]
    public class GameActivity : Microsoft.Xna.Framework.AndroidGameActivity
    {
        /// <summary>Intent extra holding the raw activity runner argument tokens.</summary>
        public const string ExtraArguments = "org.openrails.android.ARGUMENTS";

        Orts.Viewer3D.Processes.Game game;
        bool finishing;

        protected override void OnCreate(Bundle savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // The activity may be recreated directly from the recent tasks list after the
            // process was killed, so the platform services must be installed here too.
            PlatformServices.Current = new AndroidPlatformServices(this);

            try
            {
                var arguments = Intent?.GetStringArrayExtra(ExtraArguments) ?? new string[0];

                // The desktop entry point passes command line options separately from the data
                // arguments; options are all tokens starting with '-' or a bare '/switch'
                // (absolute Unix paths start with '/' as well and are data, not options).
                var options = arguments
                    .Where(a => a.StartsWith("-") || (a.StartsWith("/") && a.IndexOf('/', 1) < 0))
                    .Select(a => a.Substring(1));
                var settings = new UserSettings(options);

                game = new Orts.Viewer3D.Processes.Game(settings);
                game.ExitRequested += Game_ExitRequested;
                game.PushState(new Orts.Viewer3D.Processes.GameStateRunActivity(arguments));

                SetContentView((View)game.Services.GetService(typeof(View)));
                game.Run();
            }
            catch (Exception ex)
            {
                // Startup problems (settings, content or graphics device) should produce a
                // readable message instead of closing the whole application process.
                var message = ex.Message ?? ex.GetType().Name;
                if (message.Length > 500)
                    message = message.Substring(0, 500) + "...";
                Android.Util.Log.Error("OpenRails", "Unable to start game: " + ex);
                Toast.MakeText(this, "Open Rails could not start: " + message, ToastLength.Long)?.Show();

                var failedGame = game;
                game = null;
                if (failedGame != null)
                {
                    failedGame.ExitRequested -= Game_ExitRequested;
                    try
                    {
                        failedGame.Shutdown();
                    }
                    catch
                    {
                        // Best effort cleanup of an incompletely started game.
                    }
                }

                if (!IsFinishing)
                    Finish();
            }
        }

        void Game_ExitRequested(object sender, EventArgs e)
        {
            if (finishing)
                return;
            finishing = true;

            RunOnUiThread(() =>
            {
                if (!IsFinishing)
                    Finish();
            });
        }

        /// <summary>
        /// MonoGame's game view swallows the Android Back key, so intercept it before the view
        /// sees it and leave the activity, returning to the launcher.
        /// </summary>
        public override bool DispatchKeyEvent(KeyEvent e)
        {
            if (e != null && e.KeyCode == Keycode.Back)
            {
                if (e.Action == KeyEventActions.Up)
                    game?.Exit();
                return true;
            }
            return base.DispatchKeyEvent(e);
        }

        protected override void OnDestroy()
        {
            if (game != null)
            {
                var closingGame = game;
                game = null;
                closingGame.ExitRequested -= Game_ExitRequested;
                try
                {
                    closingGame.Shutdown();
                }
                catch (Exception ex)
                {
                    Android.Util.Log.Error("OpenRails", "Error while closing game: " + ex);
                }
            }
            base.OnDestroy();
        }
    }
}
