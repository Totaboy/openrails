// COPYRIGHT 2009 - 2024 by the Open Rails project.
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
using System.Diagnostics;
using System.IO;

namespace ORTS.Common
{
    public static class ApplicationInfo
    {
        public static string ProcessFile
        {
            get
            {
                try
                {
                    return Process.GetCurrentProcess().MainModule?.FileName ?? AppContext.BaseDirectory;
                }
                catch
                {
                    // Android (and some sandboxes) do not expose a main module path.
                    return AppContext.BaseDirectory;
                }
            }
        }

        public static string ProcessDirectory => Path.GetDirectoryName(ProcessFile) ?? AppContext.BaseDirectory;

        static FileVersionInfo VersionInfo
        {
            get
            {
                try
                {
                    return FileVersionInfo.GetVersionInfo(ProcessFile);
                }
                catch
                {
                    return null;
                }
            }
        }

        public static string ProductName => VersionInfo?.ProductName ?? "Open Rails";
        public static string ApplicationName => VersionInfo?.FileDescription ?? ProductName;
    }
}
