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

namespace Orts.Platform
{
    /// <summary>
    /// The pointer shape requested by the game. On Windows this wraps the Windows Forms
    /// cursor so that it can be assigned to the game window directly; on platforms without
    /// a system pointer (Android) it only records the requested shape.
    /// </summary>
    public sealed class PointerShape
    {
        /// <summary>Standard arrow pointer.</summary>
        public static readonly PointerShape Default;

        /// <summary>Pointer shown while hovering something clickable.</summary>
        public static readonly PointerShape Hand;

#if WINDOWS
        readonly System.Windows.Forms.Cursor cursor;

        PointerShape(System.Windows.Forms.Cursor cursor)
        {
            this.cursor = cursor;
        }

        static PointerShape()
        {
            Default = new PointerShape(System.Windows.Forms.Cursors.Default);
            Hand = new PointerShape(System.Windows.Forms.Cursors.Hand);
        }

        /// <summary>Allows the cursor to be assigned to Windows Forms controls directly.</summary>
        public static implicit operator System.Windows.Forms.Cursor(PointerShape pointerShape)
        {
            return pointerShape?.cursor;
        }
#else
        PointerShape()
        {
        }

        static PointerShape()
        {
            Default = new PointerShape();
            Hand = new PointerShape();
        }
#endif
    }
}
