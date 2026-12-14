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

using Orts.Formats.Msts;
using ORTS.Common.Input;

namespace Orts.Viewer3D.Controls
{
    /// <summary>
    /// Input state created by the on-screen control panel. It plugs into the same
    /// <see cref="ExternalDeviceState"/> pipeline already used by RailDriver and the
    /// web control interface, so the panel never needs to touch simulation code directly.
    /// </summary>
    public class ControlPanelState : ExternalDeviceState
    {
        public readonly ExternalDeviceButton Horn = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Bell = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Sander = new ExternalDeviceButton();
        public readonly ExternalDeviceButton HeadlightUp = new ExternalDeviceButton();
        public readonly ExternalDeviceButton HeadlightDown = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Wiper = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Pantograph = new ExternalDeviceButton();
        public readonly ExternalDeviceButton BailOff = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Injector1 = new ExternalDeviceButton();
        public readonly ExternalDeviceButton Injector2 = new ExternalDeviceButton();
        public readonly ExternalDeviceButton CylinderCocks = new ExternalDeviceButton();

        public readonly ExternalDeviceCabControl Throttle = new ExternalDeviceCabControl();
        public readonly ExternalDeviceCabControl TrainBrake = new ExternalDeviceCabControl();
        public readonly ExternalDeviceCabControl IndependentBrake = new ExternalDeviceCabControl();
        public readonly ExternalDeviceCabControl DynamicBrake = new ExternalDeviceCabControl();
        public readonly ExternalDeviceCabControl Reverser = new ExternalDeviceCabControl();

        public ControlPanelState()
        {
            RegisterCommand(UserCommand.ControlHorn, Horn);
            RegisterCommand(UserCommand.ControlBellToggle, Bell);
            RegisterCommand(UserCommand.ControlSander, Sander);
            RegisterCommand(UserCommand.ControlHeadlightIncrease, HeadlightUp);
            RegisterCommand(UserCommand.ControlHeadlightDecrease, HeadlightDown);
            RegisterCommand(UserCommand.ControlWiper, Wiper);
            RegisterCommand(UserCommand.ControlPantograph1, Pantograph);
            RegisterCommand(UserCommand.ControlBailOff, BailOff);
            RegisterCommand(UserCommand.ControlInjector1, Injector1);
            RegisterCommand(UserCommand.ControlInjector2, Injector2);
            RegisterCommand(UserCommand.ControlCylinderCocks, CylinderCocks);

            CabControls[(new CabViewControlType(CABViewControlTypes.THROTTLE), 0)] = Throttle;
            CabControls[(new CabViewControlType(CABViewControlTypes.TRAIN_BRAKE), 0)] = TrainBrake;
            CabControls[(new CabViewControlType(CABViewControlTypes.ENGINE_BRAKE), 0)] = IndependentBrake;
            CabControls[(new CabViewControlType(CABViewControlTypes.DYNAMIC_BRAKE), 0)] = DynamicBrake;
            CabControls[(new CabViewControlType(CABViewControlTypes.DIRECTION), 0)] = Reverser;
        }
    }
}
