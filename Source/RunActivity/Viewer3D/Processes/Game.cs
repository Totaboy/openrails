// COPYRIGHT 2013, 2014 by the Open Rails project.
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

// This file is the responsibility of the 3D & Environment Team. 

using Orts.Common;
using ORTS.Common;
using ORTS.Common.Platform;
using ORTS.Settings;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Orts.Viewer3D.Processes
{
    /// <summary>
    /// Provides the foundation for running the game.
    /// </summary>
    [CallOnThread("Render")]
    public class Game : Microsoft.Xna.Framework.Game
    {
        /// <summary>
        /// Gets the <see cref="UserSettings"/> for the game.
        /// </summary>
        public UserSettings Settings { get; private set; }

        /// <summary>
        /// Gets the directory path containing game-specific content.
        /// </summary>
        public string ContentPath { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="WatchdogProcess"/> for the game.
        /// </summary>
        public WatchdogProcess WatchdogProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="RenderProcess"/> for the game.
        /// </summary>
        public RenderProcess RenderProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="UpdaterProcess"/> for the game.
        /// </summary>
        public UpdaterProcess UpdaterProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="LoaderProcess"/> for the game.
        /// </summary>
        public LoaderProcess LoaderProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="SoundProcess"/> for the game.
        /// </summary>
        public SoundProcess SoundProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="WebServer"/> for the game.
        /// </summary>
        public WebServerProcess WebServerProcess { get; private set; }

        /// <summary>
        /// Exposes access to the <see cref="HostProcess"/> for the game.
        /// </summary>
        public HostProcess HostProcess { get; private set; }

        /// <summary>
        /// Gets the current <see cref="GameState"/>, if there is one, or <c>null</c>.
        /// </summary>
        public GameState State { get { return States.Count > 0 ? States.Peek() : null; } }

        Stack<GameState> States;

        bool ExitSignalled;
        bool ShutdownCompleted;

        /// <summary>
        /// Raised once when the game requests to exit. On Android the activity host uses this
        /// to finish the game activity instead of relying on MonoGame's backgrounding behaviour.
        /// </summary>
        public event System.EventHandler ExitRequested;

        /// <summary>
        /// Requests the game to exit. On Windows this ends the game loop; on Android the host
        /// activity is notified through <see cref="ExitRequested"/> so it can be finished.
        /// </summary>
        public new void Exit()
        {
            if (ExitSignalled)
                return;
            ExitSignalled = true;
#if WINDOWS
            base.Exit();
            ExitRequested?.Invoke(this, EventArgs.Empty);
#else
            // MonoGame's Android platform only moves the task to the back on Exit(), which
            // leaves the game loop and its worker processes alive. The activity host finishes
            // the activity instead, or falls back to backgrounding if nobody is listening.
            var handler = ExitRequested;
            if (handler != null)
                handler(this, EventArgs.Empty);
            else
                base.Exit();
#endif
        }

        /// <summary>
        /// Stops the background processes owned by this game. Safe to call more than once and
        /// after processes have already been stopped.
        /// </summary>
        public void Shutdown()
        {
            if (ShutdownCompleted)
                return;
            ShutdownCompleted = true;
            WatchdogProcess.Stop();
            RenderProcess.Stop();
            UpdaterProcess.Stop();
            LoaderProcess.Stop();
            SoundProcess.Stop();
            WebServerProcess.Stop();
            HostProcess.Stop();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Game"/> based on the specified <see cref="UserSettings"/>.
        /// </summary>
        /// <param name="settings">The <see cref="UserSettings"/> for the game to use.</param>
        public Game(UserSettings settings)
        {
            Settings = settings;
            ContentPath = System.IO.Path.Combine(PlatformServices.Current.ApplicationDirectory, "Content");
            Exiting += new System.EventHandler<System.EventArgs>(Game_Exiting);
            WatchdogProcess = new WatchdogProcess(this);
            RenderProcess = new RenderProcess(this);
            UpdaterProcess = new UpdaterProcess(this);
            LoaderProcess = new LoaderProcess(this);
            SoundProcess = new SoundProcess(this);
            WebServerProcess = new WebServerProcess(this);
            HostProcess = new HostProcess(this);
            States = new Stack<GameState>();
        }

        [ThreadName("Render")]
        protected override void BeginRun()
        {
            // At this point, GraphicsDevice is initialized and set up.
            HostProcess.Start();
            WebServerProcess.Start();
            SoundProcess.Start();
            LoaderProcess.Start();
            UpdaterProcess.Start();
            RenderProcess.Start();
            WatchdogProcess.Start();
            base.BeginRun();
        }

        [ThreadName("Render")]
        protected override void Update(Microsoft.Xna.Framework.GameTime gameTime)
        {
            // The first Update() is called before the window is displayed, with a gameTime == 0. The second is called
            // after the window is displayed.
            if (State == null)
                Exit();
            else
                RenderProcess.Update(gameTime);
            base.Update(gameTime);
        }

        [ThreadName("Render")]
        protected override bool BeginDraw()
        {
            if (!base.BeginDraw())
                return false;
            RenderProcess.BeginDraw();
            return true;
        }

        [ThreadName("Render")]
        protected override void Draw(Microsoft.Xna.Framework.GameTime gameTime)
        {
            RenderProcess.Draw();
            base.Draw(gameTime);
        }

        [ThreadName("Render")]
        protected override void EndDraw()
        {
            RenderProcess.EndDraw();
            base.EndDraw();
        }

        [ThreadName("Render")]
        protected override void EndRun()
        {
            base.EndRun();
            Shutdown();
        }

        [ThreadName("Render")]
        void Game_Exiting(object sender, EventArgs e)
        {
            while (State != null)
                PopState();
        }

        [CallOnThread("Loader")]
        internal void PushState(GameState state)
        {
            state.Game = this;
            States.Push(state);
            Trace.TraceInformation("Game.PushState({0})  {1}", state.GetType().Name, String.Join(" | ", States.Select(s => s.GetType().Name).ToArray()));
        }

        [CallOnThread("Loader")]
        internal void PopState()
        {
            State.Dispose();
            States.Pop();
            Trace.TraceInformation("Game.PopState()  {0}", String.Join(" | ", States.Select(s => s.GetType().Name).ToArray()));
        }

        [CallOnThread("Loader")]
        internal void ReplaceState(GameState state)
        {
            if (State != null)
            {
                State.Dispose();
                States.Pop();
            }
            state.Game = this;
            States.Push(state);
            Trace.TraceInformation("Game.ReplaceState({0})  {1}", state.GetType().Name, String.Join(" | ", States.Select(s => s.GetType().Name).ToArray()));
        }

        /// <summary>
        /// Updates the calling thread's <see cref="Thread.CurrentUICulture"/> to match the <see cref="Game"/>'s <see cref="Settings"/>.
        /// </summary>
        [CallOnThread("Render")]
        [CallOnThread("Updater")]
        [CallOnThread("Loader")]
        [CallOnThread("Watchdog")]
        public void SetThreadLanguage()
        {
            if (Settings.Language.Length > 0)
            {
                try
                {
                    CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(Settings.Language);
                }
                catch (CultureNotFoundException) { }
            }
        }

        /// <summary>
        /// Reports an <see cref="Exception"/> to the log file and/or user, exiting the game in the process.
        /// </summary>
        /// <param name="error">The <see cref="Exception"/> to report.</param>
        [CallOnThread("Render")]
        [CallOnThread("Updater")]
        [CallOnThread("Loader")]
        [CallOnThread("Sound")]
        public void ProcessReportError(Exception error)
        {
            // Turn off the watchdog since we're going down.
            WatchdogProcess.Stop();
            // Log the error first in case we're burning.
            Trace.WriteLine(new FatalException(error));
            // Stop the world!
            Exit();
            // Show the user that it's all gone horribly wrong.
            if (Settings.ShowErrorDialogs)
                PlatformServices.Current.ShowMessage(error.ToString(), ApplicationInfo.ProductName + " " + VersionInfo.VersionOrBuild, MessageKind.Error);
        }
    }
}
