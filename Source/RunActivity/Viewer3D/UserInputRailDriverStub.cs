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

#if !WINDOWS
using Orts.Viewer3D.Processes;

namespace Orts.Viewer3D
{
    /// <summary>
    /// Placeholder for the RailDriver hardware interface on platforms without the RailDriver
    /// library. The real implementation lives in <c>UserInputRailDriver.cs</c> and is only
    /// compiled on Windows. Touch and keyboard input are handled by <see cref="UserInput"/>
    /// and the on-screen control panel, so this stub has nothing to update.
    /// </summary>
    public class RailDriverState : ExternalDeviceState
    {
        public RailDriverState(Game game)
        {
        }

        /// <summary>Called once per frame by <see cref="UserInput"/>; nothing to do without hardware.</summary>
        public void Update()
        {
        }

        /// <summary>Opens the RailDriver panel on the hardware display; no hardware, no panel.</summary>
        public void Activate()
        {
        }

        /// <summary>Sends the current speed to the RailDriver display; no hardware, no display.</summary>
        public void ShowSpeed(float speed)
        {
        }
    }
}
#endif
