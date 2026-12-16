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

namespace ORTS.Common
{
    /// <summary>
    /// Helpers for building file system paths. MSTS content stores many path fragments with
    /// Windows directory separators, so these helpers normalize them for the current platform
    /// before combining. On Windows the values are passed through unchanged.
    /// </summary>
    public static class OrtsPath
    {
        /// <summary>
        /// Converts Windows directory separators in a path or path fragment to the separator of
        /// the current platform. Empty or null values are returned as <see cref="string.Empty"/>.
        /// </summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path))
                return string.Empty;
#if WINDOWS
            return path;
#else
            return path.Replace('\\', Path.DirectorySeparatorChar);
#endif
        }

        /// <summary>
        /// Combines path fragments after normalizing Windows separators inside each fragment.
        /// </summary>
        public static string Combine(params string[] parts)
        {
            if (parts == null || parts.Length == 0)
                return string.Empty;

            var normalized = new string[parts.Length];
            for (var i = 0; i < parts.Length; i++)
                normalized[i] = Normalize(parts[i]);
            return Path.Combine(normalized);
        }
    }
}
