// COPYRIGHT 2009, 2010, 2013 by the Open Rails project.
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

using ORTS.Common;
using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
#if WINDOWS
using Microsoft.Win32;
#endif
using System.IO;
using ORTS.Common.Platform;

namespace MSTS
{
    // TODO: Replace this with a full-on ORTS.Content.ContentManager.
    /// <summary>
    /// Utility functions to access the various directories in an MSTS install.
    /// </summary>
    public class MSTSPath
    {

        //TODO - make all msts classes use this.
        public static string DefaultLocation;   // MSTS default path.

        /// <summary>
        /// Returns the base path of the MSTS installation
        /// </summary>
        /// <returns>no trailing \</returns>
        public static string Base()
        /* Throws
         *		System.Exception( "Can't find MSTS" );
         */
        {

			if (DefaultLocation == null)
			{
#if WINDOWS
				DefaultLocation = "c:\\program files\\microsoft games\\train simulator";

				using (var rk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Microsoft Games\Train Simulator\1.0")
					?? Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Wow6432Node\Microsoft\Microsoft Games\Train Simulator\1.0"))
				{
					if (rk != null)
						DefaultLocation = (string)rk.GetValue("Path", DefaultLocation);
				}

				// Verify installation at this location
				if (!OrtsPath.DirectoryExists(DefaultLocation))
					throw new FileNotFoundException("MSTS directory '" + DefaultLocation + "' does not exist.", DefaultLocation);
#else
				// No registry on this platform: the content root must be configured by the host.
				DefaultLocation = PlatformServices.Current.ContentRoot;
				if (String.IsNullOrEmpty(DefaultLocation))
					throw new DirectoryNotFoundException("MSTS/Open Rails content root is not configured. Set the ORTS_CONTENT_ROOT environment variable or PlatformServices.Current.ContentRoot.");
				if (!OrtsPath.DirectoryExists(DefaultLocation))
					throw new FileNotFoundException("MSTS directory '" + DefaultLocation + "' does not exist.", DefaultLocation);
#endif
			}

            return DefaultLocation;
        }  //


        /// <summary>
        /// Returns the route folder with out trailing \
        /// </summary>
        /// <param name="route"></param>
        /// <returns></returns>
        public static string RouteFolder(string route)
        {
            return Path.Combine(Base(), "ROUTES", route);
        }

        public static string ConsistFolder()
        {
            return Path.Combine(Base(), "TRAINS", "CONSISTS");
        }

        public static string TrainsetFolder()
        {
            return Path.Combine(Base(), "TRAINS", "TRAINSET");
        }

        public static string GlobalSoundFolder()
        {
            return Path.Combine(Base(), "SOUND");
        }

        public static string GetActivityFolder(string routeFolderName)
        {
            return Path.Combine(RouteFolder(routeFolderName), "ACTIVITIES");
        }

        public static string GetTRKFileName(string routeFolderPath)
        {
            if (!OrtsPath.DirectoryExists(routeFolderPath))
                throw new DirectoryNotFoundException(routeFolderPath);
            var trkFileNames = OrtsPath.GetFiles(routeFolderPath, "*.trk");
            if (trkFileNames.Length == 0)
                throw new FileNotFoundException("TRK file not found in '" + routeFolderPath + "'.", Path.Combine(routeFolderPath, Path.GetFileName(routeFolderPath)));
            return trkFileNames[0];
        }

        /// <summary>
        /// Given a soundfile reference in a wag or eng file, return the path the sound file
        /// </summary>
        /// <param name="wagfilename"></param>
        /// <param name="soundfile"></param>
        /// <returns></returns>
        public static string TrainSoundPath(string wagfilename, string soundfile)
        {
            string trainsetSoundPath = OrtsPath.Combine(Path.GetDirectoryName(wagfilename), "SOUND", soundfile);
            string globalSoundPath = OrtsPath.Combine(GlobalSoundFolder(), soundfile);

            return OrtsPath.FileExists(trainsetSoundPath) ? trainsetSoundPath : globalSoundPath;
        }


        /// <summary>
        /// Given a soundfile reference in a cvf file, return the path to the sound file
        /// </summary>
        /// <param name="smsfilename"></param>
        /// <param name="soundfile"></param>
        /// <returns></returns>
        public static string SMSSoundPath(string smsfilename, string soundfile)
        {
            string smsSoundPath = OrtsPath.Combine(Path.GetDirectoryName(smsfilename), soundfile);
            string globalSoundPath = OrtsPath.Combine(GlobalSoundFolder(), soundfile);

            return OrtsPath.FileExists(smsSoundPath) ? smsSoundPath : globalSoundPath;
        }

        public static string TITFilePath(string route)
        {
            return Path.Combine(RouteFolder(route), route + ".TIT");
        }

        public static string GetConPath(string conName)
        {
            return Path.Combine(ConsistFolder(), conName + ".con");
        }

        public static string GetSrvPath(string srvName, string routeFolderPath)
        {
            return Path.Combine(routeFolderPath, "SERVICES", srvName + ".srv");
        }

        public static string GetTrfPath(string trfName, string routeFolderPath)
        {
            return Path.Combine(routeFolderPath, "TRAFFIC", trfName + ".trf");
        }

        public static string GetPatPath(string patName, string routeFolderPath)
        {
            return Path.Combine(routeFolderPath, "PATHS", patName + ".pat");
        }

        public static string GetWagPath(string name, string folder)
        {
            return OrtsPath.Combine(TrainsetFolder(), folder, name + ".wag");
        }

        public static string GetEngPath(string name, string folder)
        {
            return OrtsPath.Combine(TrainsetFolder(), folder, name + ".eng");
        }

    } // class MSTSPath
}
