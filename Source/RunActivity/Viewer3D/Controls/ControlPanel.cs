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
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Orts.Simulation.RollingStocks;
using Orts.Viewer3D.Popups;
using ORTS.Common;

namespace Orts.Viewer3D.Controls
{
    /// <summary>
    /// Train Simulator Classic style control panel. It is a pure input overlay: every
    /// lever and button feeds the existing <see cref="UserInput"/> command pipeline and
    /// reads its displayed values back from the simulation, so keyboard, mouse, RailDriver
    /// and this panel all stay in sync.
    ///
    /// Basic mode shows the driving essentials; full mode adds the auxiliary controls.
    /// Steam locomotives replace the reverser with a continuous cutoff lever and expose
    /// the whistle, injectors and cylinder cocks instead of the diesel-only controls.
    /// </summary>
    public class ControlPanel
    {
        enum PanelMode
        {
            Basic,
            Full
        }

        enum HitTarget
        {
            None,
            LeverThrottle,
            LeverTrainBrake,
            LeverIndependentBrake,
            LeverDynamicBrake,
            LeverCutoff,
            ReverserForward,
            ReverserNeutral,
            ReverserReverse,
            Horn,
            Bell,
            Sander,
            Headlight,
            Wiper,
            Pantograph,
            BailOff,
            Injector1,
            Injector2,
            CylinderCocks,
            Hide,
            ShowTab,
            Mode
        }

        sealed class PointerState
        {
            public HitTarget Target;
        }

        const int FullWidth = 1200;
        const int BasicWidth = 820;
        const int ReferenceHeight = 210;
        const int MaxLevers = 4;
        const int MaxButtons = 9;

        static readonly Color PanelBackground = new Color(18, 22, 26, 210);
        static readonly Color StripBackground = new Color(0, 0, 0, 150);
        static readonly Color TrackColor = new Color(56, 61, 66, 255);
        static readonly Color TickColor = new Color(110, 116, 122, 255);
        static readonly Color ThrottleColor = new Color(70, 190, 140, 255);
        static readonly Color BrakeColor = new Color(220, 110, 70, 255);
        static readonly Color IndependentColor = new Color(225, 150, 60, 255);
        static readonly Color DynamicColor = new Color(90, 145, 220, 255);
        static readonly Color CutoffColor = new Color(190, 120, 220, 255);
        static readonly Color ButtonColor = new Color(52, 58, 64, 255);
        static readonly Color ButtonActiveColor = new Color(78, 150, 215, 255);
        static readonly Color LightDimColor = new Color(200, 170, 80, 255);
        static readonly Color LightFullColor = new Color(235, 225, 140, 255);
        static readonly Color DisabledColor = new Color(92, 96, 100, 255);
        static readonly Color TextColor = new Color(240, 240, 240, 255);
        static readonly Color DimTextColor = new Color(180, 186, 192, 255);
        static readonly Color OverSpeedColor = new Color(240, 80, 80, 255);

        readonly Viewer Viewer;
        readonly WindowManager Owner;

        readonly ControlPanelState State = new ControlPanelState();
        readonly Dictionary<int, PointerState> Pointers = new Dictionary<int, PointerState>();

        Rectangle Bounds;
        Rectangle SpeedStrip;
        Rectangle SpeedTextBounds;
        Rectangle LimitTextBounds;
        Rectangle HideButton;
        Rectangle ModeButton;
        Rectangle[] ReverserButtons = new Rectangle[3];
        Rectangle ShowTabButton;
        readonly Rectangle[] LeverTracks = new Rectangle[MaxLevers];
        readonly Rectangle[] LeverLabels = new Rectangle[MaxLevers];
        readonly HitTarget[] LeverTargets = new HitTarget[MaxLevers];
        int LeverCount;
        readonly Rectangle[] ButtonBounds = new Rectangle[MaxButtons];
        readonly HitTarget[] ButtonTargets = new HitTarget[MaxButtons];
        int ButtonCount;

        bool Minimized;
        PanelMode Mode;
        bool IsSteam;

        float ThrottleValue;
        float TrainBrakeValue;
        float IndependentBrakeValue;
        float DynamicBrakeValue;
        float CutoffValue;
        bool DynamicBrakeEnabled;
        Direction ReverserValue = Direction.N;
        bool BellOn;
        int HeadlightState;
        bool WiperOn;
        bool PantographUp;
        bool BailOffActive;
        bool Injector1On;
        bool Injector2On;
        bool CylinderCocksOpen;
        int ScalePercent = 100;
        float DisplaySpeedMpS;
        float DisplayLimitMpS;
        bool DisplayMetric;

        // The headlight command only moves one state per press, so turning the lights
        // off from "full" schedules a second decrement on the following frames.
        int PendingHeadlightSteps;
        bool HeadlightPulseActive;

        public bool Visible { get; set; }

        /// <summary>
        /// True while a pointer is over the panel or is being dragged on it. The viewer uses
        /// this to keep the camera and cab controls from reacting to the same pointer.
        /// </summary>
        public bool CapturesPointer { get; private set; }

        public ControlPanel(WindowManager windowManager)
        {
            Owner = windowManager;
            Viewer = windowManager.Viewer;
            Visible = Viewer.Settings.ControlPanelAuto ? OperatingSystem.IsAndroid() : Viewer.Settings.ControlPanelVisible;
            Mode = Viewer.Settings.ControlPanelMode == (int)PanelMode.Full ? PanelMode.Full : PanelMode.Basic;
            IsSteam = Viewer.PlayerLocomotive is MSTSSteamLocomotive;
            UserInput.HudState = State;
        }

        /// <summary>
        /// Toggles the whole panel (keyboard shortcut or settings), remembering the choice.
        /// </summary>
        public void Toggle()
        {
            if (Minimized)
            {
                Minimized = false;
                Visible = true;
            }
            else
            {
                Visible = !Visible;
            }

            Viewer.Settings.ControlPanelAuto = false;
            Viewer.Settings.ControlPanelVisible = Visible;
            Viewer.Settings.Save("ControlPanelAuto");
            Viewer.Settings.Save("ControlPanelVisible");
        }

        /// <summary>
        /// Switches between the essential and the complete control set.
        /// </summary>
        void ToggleMode()
        {
            Mode = Mode == PanelMode.Full ? PanelMode.Basic : PanelMode.Full;
            Viewer.Settings.ControlPanelMode = (int)Mode;
            Viewer.Settings.Save("ControlPanelMode");
        }

        /// <summary>
        /// Reads the current simulation values, lays the panel out and processes mouse and
        /// touch pointers. Called once per update before <see cref="Viewer.HandleUserInput"/>.
        /// </summary>
        public void Update(ElapsedTime elapsedTime)
        {
            IsSteam = Viewer.PlayerLocomotive is MSTSSteamLocomotive;
            Layout(Viewer.DisplaySize);
            if (!Visible)
            {
                Pointers.Clear();
                ReleaseAllButtons();
                CapturesPointer = false;
                UserInput.PointerCaptured = false;
                return;
            }
            UpdateSimulationValues();
            AdvancePendingHeadlight();

            var touches = TouchPanel.GetState();
            if (touches.Count > 0)
            {
                foreach (var touch in touches)
                {
                    var position = new Point((int)touch.Position.X, (int)touch.Position.Y);
                    ProcessPointer(touch.Id, position, touch.State != TouchLocationState.Released);
                }
            }
            else
            {
                var mouse = Mouse.GetState();
                var mouseDown = mouse.LeftButton == ButtonState.Pressed;
                ProcessPointer(-1, new Point(mouse.X, mouse.Y), mouseDown);
            }

            var mousePosition = new Point(Mouse.GetState().X, Mouse.GetState().Y);
            var mousePressed = Mouse.GetState().LeftButton == ButtonState.Pressed;
            var interactionBounds = Minimized ? ShowTabButton : Bounds;
            CapturesPointer = Pointers.Count > 0 || (Visible && interactionBounds.Contains(mousePosition) && (mousePressed || touches.Count > 0));
            UserInput.PointerCaptured = CapturesPointer;
        }

        void UpdateSimulationValues()
        {
            var train = Viewer.PlayerTrain;
            DisplaySpeedMpS = train != null ? Math.Abs(train.SpeedMpS) : 0f;
            DisplayLimitMpS = train != null ? train.AllowedMaxSpeedMpS : 0f;
            DisplayMetric = Viewer.MilepostUnitsMetric;

            if (!(Viewer.PlayerLocomotive is MSTSLocomotive locomotive))
                return;

            ThrottleValue = MathHelper.Clamp(locomotive.ThrottlePercent / 100f, 0f, 1f);
            TrainBrakeValue = locomotive.TrainBrakeController != null
                ? MathHelper.Clamp(locomotive.TrainBrakeController.CurrentValue, 0f, 1f)
                : 0f;
            IndependentBrakeValue = locomotive.EngineBrakeController != null
                ? MathHelper.Clamp(locomotive.EngineBrakeController.CurrentValue, 0f, 1f)
                : 0f;

            DynamicBrakeEnabled = locomotive.DynamicBrakeController != null
                && locomotive.CombinedControlType != MSTSLocomotive.CombinedControl.ThrottleAir;
            DynamicBrakeValue = DynamicBrakeEnabled
                ? MathHelper.Clamp(locomotive.DynamicBrakeController.CurrentValue, 0f, 1f)
                : 0f;

            ReverserValue = locomotive.Direction;
            BellOn = locomotive.ManualBell;
            HeadlightState = locomotive.Headlight;
            WiperOn = locomotive.Wiper;
            PantographUp = locomotive.Pantographs.List.Any(pantograph => pantograph.CommandUp);
            BailOffActive = locomotive.BailOff;

            if (locomotive is MSTSSteamLocomotive steam)
            {
                CutoffValue = steam.CutoffController.CurrentValue;
                Injector1On = steam.Injector1IsOn;
                Injector2On = steam.Injector2IsOn;
                CylinderCocksOpen = steam.CylinderCocksAreOpen;
            }
        }

        void ProcessPointer(int id, Point position, bool down)
        {
            if (!down)
            {
                if (Pointers.TryGetValue(id, out var released))
                {
                    ReleasePress(released.Target);
                    Pointers.Remove(id);
                }
                return;
            }

            if (Pointers.TryGetValue(id, out var pointer))
            {
                if (IsLever(pointer.Target))
                    SetLeverFromPosition(pointer.Target, position.Y);
                return;
            }

            var target = HitTest(position);
            if (target == HitTarget.None)
                return;

            Pointers[id] = new PointerState { Target = target };
            if (IsLever(target))
                SetLeverFromPosition(target, position.Y);
            else
                ApplyPress(target);
        }

        static bool IsLever(HitTarget target)
        {
            switch (target)
            {
                case HitTarget.LeverThrottle:
                case HitTarget.LeverTrainBrake:
                case HitTarget.LeverIndependentBrake:
                case HitTarget.LeverDynamicBrake:
                case HitTarget.LeverCutoff:
                    return true;
                default:
                    return false;
            }
        }

        void ApplyPress(HitTarget target)
        {
            switch (target)
            {
                case HitTarget.ReverserForward:
                    SetReverser(Direction.Forward);
                    break;
                case HitTarget.ReverserNeutral:
                    SetReverser(Direction.N);
                    break;
                case HitTarget.ReverserReverse:
                    SetReverser(Direction.Reverse);
                    break;
                case HitTarget.Horn:
                    State.Horn.IsDown = true;
                    break;
                case HitTarget.Bell:
                    State.Bell.IsDown = true;
                    break;
                case HitTarget.Sander:
                    State.Sander.IsDown = true;
                    break;
                case HitTarget.Headlight:
                    if (PendingHeadlightSteps > 0 || State.HeadlightUp.IsDown || State.HeadlightDown.IsDown)
                        break;
                    if (HeadlightState >= 2)
                    {
                        State.HeadlightDown.IsDown = true;
                        PendingHeadlightSteps = 1;
                    }
                    else
                    {
                        State.HeadlightUp.IsDown = true;
                    }
                    break;
                case HitTarget.Wiper:
                    State.Wiper.IsDown = true;
                    break;
                case HitTarget.Pantograph:
                    State.Pantograph.IsDown = true;
                    break;
                case HitTarget.BailOff:
                    State.BailOff.IsDown = true;
                    break;
                case HitTarget.Injector1:
                    State.Injector1.IsDown = true;
                    break;
                case HitTarget.Injector2:
                    State.Injector2.IsDown = true;
                    break;
                case HitTarget.CylinderCocks:
                    State.CylinderCocks.IsDown = true;
                    break;
                case HitTarget.Hide:
                    Minimized = true;
                    break;
                case HitTarget.ShowTab:
                    Minimized = false;
                    break;
                case HitTarget.Mode:
                    ToggleMode();
                    break;
            }
        }

        void ReleasePress(HitTarget target)
        {
            switch (target)
            {
                case HitTarget.Horn:
                    State.Horn.IsDown = false;
                    break;
                case HitTarget.Bell:
                    State.Bell.IsDown = false;
                    break;
                case HitTarget.Sander:
                    State.Sander.IsDown = false;
                    break;
                case HitTarget.Headlight:
                    State.HeadlightUp.IsDown = false;
                    State.HeadlightDown.IsDown = false;
                    break;
                case HitTarget.Wiper:
                    State.Wiper.IsDown = false;
                    break;
                case HitTarget.Pantograph:
                    State.Pantograph.IsDown = false;
                    break;
                case HitTarget.BailOff:
                    State.BailOff.IsDown = false;
                    break;
                case HitTarget.Injector1:
                    State.Injector1.IsDown = false;
                    break;
                case HitTarget.Injector2:
                    State.Injector2.IsDown = false;
                    break;
                case HitTarget.CylinderCocks:
                    State.CylinderCocks.IsDown = false;
                    break;
            }
        }

        void ReleaseAllButtons()
        {
            PendingHeadlightSteps = 0;
            HeadlightPulseActive = false;
            State.Horn.IsDown = false;
            State.Bell.IsDown = false;
            State.Sander.IsDown = false;
            State.HeadlightUp.IsDown = false;
            State.HeadlightDown.IsDown = false;
            State.Wiper.IsDown = false;
            State.Pantograph.IsDown = false;
            State.BailOff.IsDown = false;
            State.Injector1.IsDown = false;
            State.Injector2.IsDown = false;
            State.CylinderCocks.IsDown = false;
        }

        /// <summary>
        /// Emits the extra headlight decrement presses: press, release, press. Each step
        /// lasts one frame, which is short enough to be invisible but keeps the command
        /// handling identical to pressing the keyboard shortcut repeatedly.
        /// </summary>
        void AdvancePendingHeadlight()
        {
            if (PendingHeadlightSteps <= 0)
            {
                if (HeadlightPulseActive)
                {
                    State.HeadlightDown.IsDown = false;
                    HeadlightPulseActive = false;
                }
                return;
            }

            if (State.HeadlightDown.IsDown)
            {
                State.HeadlightDown.IsDown = false;
            }
            else
            {
                State.HeadlightDown.IsDown = true;
                PendingHeadlightSteps--;
                HeadlightPulseActive = PendingHeadlightSteps <= 0;
            }
        }

        void SetLeverFromPosition(HitTarget target, int y)
        {
            for (var i = 0; i < LeverCount; i++)
            {
                if (LeverTargets[i] != target)
                    continue;

                var track = LeverTracks[i];
                if (track.Height <= 0)
                    return;

                // Fraction measured from the top of the track.
                var topFraction = MathHelper.Clamp((track.Bottom - y) / (float)track.Height, 0f, 1f);
                switch (target)
                {
                    case HitTarget.LeverThrottle:
                        State.Throttle.Value = topFraction;
                        break;
                    case HitTarget.LeverTrainBrake:
                        State.TrainBrake.Value = 1f - topFraction;
                        break;
                    case HitTarget.LeverIndependentBrake:
                        State.IndependentBrake.Value = 1f - topFraction;
                        break;
                    case HitTarget.LeverDynamicBrake:
                        if (DynamicBrakeEnabled)
                            State.DynamicBrake.Value = 1f - topFraction;
                        break;
                    case HitTarget.LeverCutoff:
                        State.Reverser.Value = MathHelper.Clamp((topFraction * 1.8f - 0.9f) / 0.9f, -1f, 1f);
                        break;
                }
                return;
            }
        }

        void SetReverser(Direction direction)
        {
            ReverserValue = direction;
            State.Reverser.Value = direction == Direction.Forward ? 1f : direction == Direction.Reverse ? -1f : 0f;
        }

        HitTarget HitTest(Point position)
        {
            if (Minimized)
                return ShowTabButton.Contains(position) ? HitTarget.ShowTab : HitTarget.None;
            if (HideButton.Contains(position))
                return HitTarget.Hide;
            if (ModeButton.Contains(position))
                return HitTarget.Mode;

            for (var i = 0; i < LeverCount; i++)
            {
                var target = LeverTargets[i];
                if (target == HitTarget.LeverDynamicBrake && !DynamicBrakeEnabled)
                    continue;
                if (Expand(LeverTracks[i], 16, 12).Contains(position))
                    return target;
            }

            if (!IsSteam)
            {
                if (ReverserButtons[0].Contains(position))
                    return HitTarget.ReverserForward;
                if (ReverserButtons[1].Contains(position))
                    return HitTarget.ReverserNeutral;
                if (ReverserButtons[2].Contains(position))
                    return HitTarget.ReverserReverse;
            }

            for (var i = 0; i < ButtonCount; i++)
            {
                if (ButtonBounds[i].Contains(position))
                    return ButtonTargets[i];
            }
            return HitTarget.None;
        }

        static Rectangle Expand(Rectangle rectangle, int horizontal, int vertical)
        {
            return new Rectangle(rectangle.X - horizontal, rectangle.Y - vertical, rectangle.Width + horizontal * 2, rectangle.Height + vertical * 2);
        }

        void Layout(Point displaySize)
        {
            ScalePercent = Viewer.Settings.ControlPanelScale;
            var requestedScale = MathHelper.Clamp(ScalePercent / 100f, 0.6f, 2f);
#if ANDROID
            // The panel is laid out in device pixels. On high density Android screens a
            // scale of 1 would make the text unreadably large for its boxes and the touch
            // targets much too small, so the density is applied as a base scale. The
            // available display size still caps the result below.
            var density = ORTS.Common.Platform.PlatformServices.Current.ScreenMetrics.Density;
            if (density > 1f)
                requestedScale *= density;
#endif
            var referenceWidth = Mode == PanelMode.Full ? FullWidth : BasicWidth;
            var availableScale = Math.Min((displaySize.X - 16f) / referenceWidth, (displaySize.Y - 40f) / ReferenceHeight);
            var scale = Math.Min(requestedScale, Math.Max(availableScale, 0.45f));

            int S(float value) => (int)Math.Round(value * scale);

            var width = S(referenceWidth);
            var height = S(ReferenceHeight);
            Bounds = new Rectangle((displaySize.X - width) / 2, displaySize.Y - height - S(12), width, height);

            int X(float value) => Bounds.X + S(value);
            int Y(float value) => Bounds.Y + S(value);

            SpeedStrip = new Rectangle(X(10), Y(10), S(referenceWidth - 20), S(30));
            HideButton = new Rectangle(SpeedStrip.Right - S(30), Y(14), S(22), S(22));
            ModeButton = new Rectangle(SpeedStrip.Right - S(104), Y(14), S(66), S(22));
            ShowTabButton = new Rectangle(Bounds.Right - S(94), Bounds.Bottom - S(36), S(82), S(26));

            var textRight = ModeButton.X - S(8);
            var speedLeft = SpeedStrip.X + S(10);
            var stripMiddle = SpeedStrip.X + SpeedStrip.Width / 2;
            SpeedTextBounds = new Rectangle(speedLeft, SpeedStrip.Y, Math.Max(1, stripMiddle - speedLeft - S(6)), SpeedStrip.Height);
            LimitTextBounds = new Rectangle(stripMiddle, SpeedStrip.Y, Math.Max(1, textRight - stripMiddle), SpeedStrip.Height);

            var leverTop = Y(48);
            var trackTop = Y(66);
            var trackWidth = S(26);
            var trackHeight = S(70);

            LeverCount = 0;
            void AddLever(HitTarget target, int x)
            {
                LeverTargets[LeverCount] = target;
                LeverTracks[LeverCount] = new Rectangle(x, trackTop, trackWidth, trackHeight);
                LeverLabels[LeverCount] = new Rectangle(x - S(40), leverTop, trackWidth + S(80), S(16));
                LeverCount++;
            }

            if (IsSteam)
            {
                if (Mode == PanelMode.Full)
                {
                    AddLever(HitTarget.LeverThrottle, X(70));
                    AddLever(HitTarget.LeverCutoff, X(414));
                    AddLever(HitTarget.LeverTrainBrake, X(758));
                    AddLever(HitTarget.LeverIndependentBrake, X(1102));
                }
                else
                {
                    AddLever(HitTarget.LeverThrottle, X(70));
                    AddLever(HitTarget.LeverCutoff, X(288));
                    AddLever(HitTarget.LeverTrainBrake, X(506));
                    AddLever(HitTarget.LeverIndependentBrake, X(724));
                }
            }
            else
            {
                if (Mode == PanelMode.Full)
                {
                    AddLever(HitTarget.LeverThrottle, X(70));
                    AddLever(HitTarget.LeverTrainBrake, X(398));
                    AddLever(HitTarget.LeverIndependentBrake, X(739));
                    AddLever(HitTarget.LeverDynamicBrake, X(1091));
                }
                else
                {
                    AddLever(HitTarget.LeverThrottle, X(70));
                    AddLever(HitTarget.LeverTrainBrake, X(397));
                    AddLever(HitTarget.LeverIndependentBrake, X(724));
                }
            }

            if (!IsSteam)
            {
                var reverserX = Mode == PanelMode.Full ? X(226) : X(240);
                var reverserTop = leverTop + (S(104) - (S(26) * 3 + S(4) * 2)) / 2;
                ReverserButtons[0] = new Rectangle(reverserX, reverserTop, S(30), S(26));
                ReverserButtons[1] = new Rectangle(reverserX, reverserTop + S(30), S(30), S(26));
                ReverserButtons[2] = new Rectangle(reverserX, reverserTop + S(60), S(30), S(26));
            }
            else
            {
                ReverserButtons[0] = Rectangle.Empty;
                ReverserButtons[1] = Rectangle.Empty;
                ReverserButtons[2] = Rectangle.Empty;
            }

            ButtonCount = 0;
            AddButton(HitTarget.Horn);
            AddButton(HitTarget.Bell);
            AddButton(HitTarget.Sander);
            if (Mode == PanelMode.Full)
            {
                AddButton(HitTarget.Headlight);
                AddButton(HitTarget.Wiper);
                if (IsSteam)
                {
                    AddButton(HitTarget.Injector1);
                    AddButton(HitTarget.Injector2);
                    AddButton(HitTarget.CylinderCocks);
                }
                else
                {
                    AddButton(HitTarget.Pantograph);
                    AddButton(HitTarget.BailOff);
                }
            }

            var buttonWidth = S(ButtonCount >= 8 ? 100 : 108);
            var buttonGap = S(ButtonCount >= 8 ? 8 : 10);
            var rowWidth = buttonWidth * ButtonCount + buttonGap * (ButtonCount - 1);
            var rowX = Bounds.X + (Bounds.Width - rowWidth) / 2;
            var rowY = Y(170);
            for (var i = 0; i < ButtonCount; i++)
                ButtonBounds[i] = new Rectangle(rowX + (buttonWidth + buttonGap) * i, rowY, buttonWidth, S(30));
        }

        void AddButton(HitTarget target)
        {
            ButtonTargets[ButtonCount] = target;
            ButtonCount++;
        }

        /// <summary>
        /// Draws the panel. Called by the window manager after all popup windows.
        /// </summary>
        public void Draw(SpriteBatch spriteBatch)
        {
            if (!Visible)
                return;

            Layout(Viewer.DisplaySize);

            var texture = WindowManager.WhiteTexture;
            if (texture == null)
                return;

            if (Minimized)
            {
                DrawButton(spriteBatch, texture, ShowTabButton, "CONTROLS", false);
                return;
            }

            spriteBatch.Draw(texture, Bounds, PanelBackground);
            spriteBatch.Draw(texture, new Rectangle(Bounds.X, Bounds.Y, Bounds.Width, Math.Max(1, Bounds.Height / 100)), new Color(70, 150, 215, 255));

            DrawSpeedStrip(spriteBatch, texture);

            for (var i = 0; i < LeverCount; i++)
                DrawLeverAt(spriteBatch, texture, i);

            if (!IsSteam)
                DrawReverser(spriteBatch, texture);

            for (var i = 0; i < ButtonCount; i++)
                DrawControlButton(spriteBatch, texture, ButtonTargets[i], ButtonBounds[i]);

            Owner.TextFontSmall.Draw(spriteBatch, HideButton, Point.Zero, "X", LabelAlignment.Center, DimTextColor);
            DrawButton(spriteBatch, texture, ModeButton, Mode == PanelMode.Full ? "BASIC" : "FULL", false);
        }

        void DrawSpeedStrip(SpriteBatch spriteBatch, Texture2D texture)
        {
            spriteBatch.Draw(texture, SpeedStrip, StripBackground);

            var speedMpS = DisplaySpeedMpS;
            var limitMpS = DisplayLimitMpS;
            var metric = DisplayMetric;

            var speedText = FormatStrings.FormatSpeedDisplay(speedMpS, metric);
            var limitText = FormatStrings.FormatSpeedLimit(limitMpS, metric);
            var overSpeed = limitMpS > 0 && speedMpS > limitMpS + 0.5f;

            Owner.TextFontMonoSpacedBold.Draw(spriteBatch, SpeedTextBounds, Point.Zero, speedText, LabelAlignment.Left, overSpeed ? OverSpeedColor : TextColor);
            Owner.TextFontMonoSpacedBold.Draw(spriteBatch, LimitTextBounds, Point.Zero, "LIMIT " + limitText, LabelAlignment.Right, DimTextColor);
        }

        void DrawLeverAt(SpriteBatch spriteBatch, Texture2D texture, int index)
        {
            var track = LeverTracks[index];
            var label = LeverLabels[index];
            switch (LeverTargets[index])
            {
                case HitTarget.LeverThrottle:
                    DrawLever(spriteBatch, texture, track, label, "THROTTLE", ThrottleValue, true, ThrottleColor, true, 0f, 1f, null);
                    break;
                case HitTarget.LeverTrainBrake:
                    DrawLever(spriteBatch, texture, track, label, "TRAIN BRAKE", TrainBrakeValue, false, BrakeColor, true, 0f, 1f, null);
                    break;
                case HitTarget.LeverIndependentBrake:
                    DrawLever(spriteBatch, texture, track, label, "IND BRAKE", IndependentBrakeValue, false, IndependentColor, true, 0f, 1f, null);
                    break;
                case HitTarget.LeverDynamicBrake:
                    DrawLever(spriteBatch, texture, track, label, "DYNAMIC", DynamicBrakeValue, false, DynamicColor, DynamicBrakeEnabled, 0f, 1f, null);
                    break;
                case HitTarget.LeverCutoff:
                    DrawLever(spriteBatch, texture, track, label, "CUTOFF", CutoffValue, true, CutoffColor, true, -0.9f, 0.9f, FormatCutoff());
                    break;
            }
        }

        string FormatCutoff()
        {
            var percent = (int)Math.Round(CutoffValue * 100);
            if (percent > 0)
                return "F " + percent + "%";
            if (percent < 0)
                return "R " + (-percent) + "%";
            return "0%";
        }

        void DrawLever(SpriteBatch spriteBatch, Texture2D texture, Rectangle track, Rectangle label, string text, float value, bool valueAtTop, Color color, bool enabled, float minimum, float maximum, string valueText)
        {
            var leverColor = enabled ? color : DisabledColor;
            spriteBatch.Draw(texture, track, TrackColor);

            for (var i = 0; i <= 10; i++)
            {
                var ty = track.Y + track.Height * i / 10;
                spriteBatch.Draw(texture, new Rectangle(track.X, ty, i % 5 == 0 ? track.Width / 2 : track.Width / 4, 1), TickColor);
            }

            if (minimum < 0)
                spriteBatch.Draw(texture, new Rectangle(track.X, track.Y + track.Height / 2, track.Width, 2), TickColor);

            var span = maximum - minimum;
            var normalized = span > 0f ? MathHelper.Clamp((value - minimum) / span, 0f, 1f) : 0f;
            var handleY = valueAtTop
                ? track.Bottom - (int)(track.Height * normalized)
                : track.Top + (int)(track.Height * normalized);

            var fill = valueAtTop
                ? new Rectangle(track.X, handleY, track.Width, track.Bottom - handleY)
                : new Rectangle(track.X, track.Top, track.Width, handleY - track.Top);
            if (fill.Height > 0)
                spriteBatch.Draw(texture, fill, leverColor);

            var handle = new Rectangle(track.X - (int)(track.Width * 0.45f), handleY - 7, (int)(track.Width * 1.9f), 14);
            spriteBatch.Draw(texture, handle, leverColor);
            spriteBatch.Draw(texture, new Rectangle(handle.X, handle.Y, handle.Width, 2), Color.White);

            var percentText = enabled ? valueText ?? ((int)Math.Round(normalized * 100)).ToString() + "%" : "--";
            Owner.TextFontSmall.Draw(spriteBatch, label, Point.Zero, text, LabelAlignment.Center, DimTextColor);
            Owner.TextFontMonoSpacedBold.Draw(spriteBatch, new Rectangle(track.X - 30, track.Bottom + 2, track.Width + 60, 16), Point.Zero, percentText, LabelAlignment.Center, enabled ? TextColor : DimTextColor);
        }

        void DrawReverser(SpriteBatch spriteBatch, Texture2D texture)
        {
            DrawButton(spriteBatch, texture, ReverserButtons[0], "F", ReverserValue == Direction.Forward);
            DrawButton(spriteBatch, texture, ReverserButtons[1], "N", ReverserValue == Direction.N);
            DrawButton(spriteBatch, texture, ReverserButtons[2], "R", ReverserValue == Direction.Reverse);
            Owner.TextFontSmall.Draw(spriteBatch, new Rectangle(ReverserButtons[0].X - 40, ReverserButtons[0].Y - 16, ReverserButtons[0].Width + 80, 14), Point.Zero, "REVERSER", LabelAlignment.Center, DimTextColor);
        }

        void DrawControlButton(SpriteBatch spriteBatch, Texture2D texture, HitTarget target, Rectangle bounds)
        {
            string text;
            bool active;
            Color? activeColor = null;
            switch (target)
            {
                case HitTarget.Horn:
                    text = IsSteam ? "WHISTLE" : "HORN";
                    active = State.Horn.IsDown;
                    break;
                case HitTarget.Bell:
                    text = "BELL";
                    active = BellOn;
                    break;
                case HitTarget.Sander:
                    text = "SANDER";
                    active = State.Sander.IsDown;
                    break;
                case HitTarget.Headlight:
                    text = "LIGHTS";
                    active = HeadlightState > 0;
                    activeColor = HeadlightState >= 2 ? LightFullColor : LightDimColor;
                    break;
                case HitTarget.Wiper:
                    text = "WIPER";
                    active = WiperOn;
                    break;
                case HitTarget.Pantograph:
                    text = "PANTO";
                    active = PantographUp;
                    break;
                case HitTarget.BailOff:
                    text = "BAIL OFF";
                    active = BailOffActive;
                    break;
                case HitTarget.Injector1:
                    text = "INJ 1";
                    active = Injector1On;
                    break;
                case HitTarget.Injector2:
                    text = "INJ 2";
                    active = Injector2On;
                    break;
                case HitTarget.CylinderCocks:
                    text = "CYL COCKS";
                    active = CylinderCocksOpen;
                    break;
                default:
                    return;
            }
            DrawButton(spriteBatch, texture, bounds, text, active, activeColor);
        }

        void DrawButton(SpriteBatch spriteBatch, Texture2D texture, Rectangle bounds, string text, bool active, Color? activeColor = null)
        {
            spriteBatch.Draw(texture, bounds, active ? activeColor ?? ButtonActiveColor : ButtonColor);
            spriteBatch.Draw(texture, new Rectangle(bounds.X, bounds.Bottom - 2, bounds.Width, 2), active ? Color.White : new Color(90, 96, 102, 255));
            var textTop = bounds.Y + Math.Max(0, (bounds.Height - Owner.TextFontSmall.Height) / 2);
            Owner.TextFontSmall.Draw(spriteBatch, new Rectangle(bounds.X, textTop, bounds.Width, Owner.TextFontSmall.Height), Point.Zero, text, LabelAlignment.Center, TextColor);
        }
    }
}
