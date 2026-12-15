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

#if WINDOWS
using System.Windows.Forms;
using ORTS.Common.Platform;

namespace Orts.Platform
{
    /// <summary>
    /// Windows implementation of the platform services. It keeps the historic desktop
    /// behaviour: mutating global settings still lives elsewhere, but messages are shown as
    /// modal Windows Forms dialogs and the screen metrics come from the primary display.
    /// </summary>
    public sealed class WindowsPlatformServices : DefaultPlatformServices
    {
        public override ScreenMetrics ScreenMetrics
        {
            get
            {
                var screen = Screen.PrimaryScreen;
                if (screen == null)
                    return base.ScreenMetrics;

                using (var graphics = System.Drawing.Graphics.FromHwnd(System.IntPtr.Zero))
                {
                    return new ScreenMetrics(screen.Bounds.Width, screen.Bounds.Height, graphics.DpiX / 96f);
                }
            }
        }

        public override void ShowMessage(string message, string caption, MessageKind kind)
        {
            MessageBox.Show(message, caption, MessageBoxButtons.OK, IconFor(kind));
        }

        public override bool Confirm(string message, string caption)
        {
            return MessageBox.Show(message, caption, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;
        }

        static MessageBoxIcon IconFor(MessageKind kind)
        {
            switch (kind)
            {
                case MessageKind.Warning: return MessageBoxIcon.Warning;
                case MessageKind.Error: return MessageBoxIcon.Error;
                case MessageKind.Question: return MessageBoxIcon.Question;
                default: return MessageBoxIcon.Information;
            }
        }
    }
}
#endif
