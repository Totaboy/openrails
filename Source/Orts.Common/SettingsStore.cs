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

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using ORTS.Common.Platform;
#if WINDOWS
using Microsoft.Win32;
#endif

namespace ORTS.Common
{
	/// <summary>
	/// Base class for all means of persisting settings from the user/game.
	/// </summary>
	public abstract class SettingsStore
	{
        /// <summary>Name of a 'section', to distinguish various part within a underlying store</summary>
        protected string Section { get; private set; }

        /// <summary>
        /// Constructor
        /// </summary>
        /// <param name="section">Name of the 'section', to distinguish various part within a underlying store</param>
		protected SettingsStore(string section)
		{
			Section = section;
		}

        /// <summary>
        /// Assert that the type expected from the settings store is an allowed type.
        /// </summary>
        /// <param name="expectedType">Type that is expected</param>
        protected static void AssertGetUserValueType(Type expectedType)
        {
            Debug.Assert(new[] {
                typeof(bool),
                typeof(int),
                typeof(long),
                typeof(DateTime),
                typeof(TimeSpan),
                typeof(string),
                typeof(int[]),
                typeof(string[]),
                typeof(byte),
            }.Contains(expectedType), String.Format("GetUserValue called with unexpected type {0}.", expectedType.FullName));
        }

        /// <summary>
        /// Return an array of all setting-names that are in the store
        /// </summary>
        public abstract string[] GetUserNames();

        /// <summary>
        /// Get the value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="expectedType">Type that is expected</param>
        /// <returns>the value from the store, as a general object</returns>
        public abstract object GetUserValue(string name, Type expectedType);

        /// <summary>
        /// Set a boolean user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, bool value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, int value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, long value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, DateTime value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, TimeSpan value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, string value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, int[] value);

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public abstract void SetUserValue(string name, string[] value);

        /// <summary>
        /// Remove a user setting from the store
        /// </summary>
        /// <param name="name">name of the setting</param>
		public abstract void DeleteUserValue(string name);

        /// <summary>
        /// Discard the settings store.
        /// Performs actions (if any) to close the settings store so that a new one can be used.
        /// </summary>
        public virtual void Discard()
        {
            // default action is to do nothing. Concrete classes may override.
        }

        /// <summary>
        /// Get the name of the settings store.
        /// </summary>
        public abstract String GetStoreName();


        /// <summary>
        /// Factory method to create a setting store (sub-class of SettingsStore)
        /// </summary>
        /// <param name="filePath">File patht o a .init file, if you want to use a .ini file</param>
        /// <param name="registryKey">key to the 'windows' register, if you want to use a registry-based store</param>
        /// <param name="section">Name to distinguish between various 'section's used in underlying store.</param>
        /// <returns>The created SettingsStore</returns>
		public static SettingsStore GetSettingStore(string filePath, string registryKey, string section)
		{
			if (!String.IsNullOrEmpty(filePath))
			{
#if WINDOWS
				// On Windows a missing INI file keeps the historic behaviour of falling back
				// to the registry below.
				if (OrtsPath.FileExists(filePath))
					return new SettingsStoreLocalIni(filePath, section);
#else
				// Other platforms use the file store even when the file does not exist yet;
				// it is created on the first write.
				return new SettingsStoreLocalIni(filePath, section);
#endif
			}
			if (!String.IsNullOrEmpty(registryKey))
			{
#if WINDOWS
				return new SettingsStoreRegistry(registryKey, section);
#else
				// No registry on this platform: transparently map the key to a per-user file.
				return PlatformServices.Current.CreateSettingsStore(null, registryKey, section);
#endif
			}
			throw new ArgumentException("Neither 'filePath' nor 'registryKey' arguments are valid.");
		}
	}

#if WINDOWS
	/// <summary>
    /// Registry implementation of <see cref="SettingsStore"/>.
	/// </summary>
	public sealed class SettingsStoreRegistry : SettingsStore
	{
		readonly string RegistryKey;
		readonly RegistryKey Key;

		internal SettingsStoreRegistry(string registryKey, string section)
			: base(section)
		{
			RegistryKey = String.IsNullOrEmpty(section) ? registryKey : registryKey + @"\" + section;
			Key = Registry.CurrentUser.CreateSubKey(RegistryKey);
		}

        /// <summary>
        /// Return an array of all setting-names that are in the store
        /// </summary>
        public override string[] GetUserNames()
        {
            return Key.GetValueNames();
        }

        /// <summary>
        /// Get the value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="expectedType">Type that is expected</param>
        /// <returns>the value from the store, as a general object</returns>
        public override object GetUserValue(string name, Type expectedType)
        {
            AssertGetUserValueType(expectedType);

            var userValue = Key.GetValue(name);
            if (userValue == null)
                return userValue;

            try
            {
                // Expected bool-stored-as-int conversion.
                if (expectedType == typeof(bool) && (userValue is int))
                    return (int)userValue == 1;

                // Expected DateTime-stored-as-long conversion.
                if (expectedType == typeof(DateTime) && (userValue is long))
                    return DateTime.FromBinary((long)userValue);

                // Expected TimeSpan-stored-as-long conversion.
                if (expectedType == typeof(TimeSpan) && (userValue is long))
                    return TimeSpan.FromTicks((long)userValue);

                // Expected int[]-stored-as-string conversion.
                if (expectedType == typeof(int[]) && (userValue is string))
                    return ((string)userValue).Split(',').Select(s => int.Parse(s)).ToArray();

                // Convert whatever we're left with into the expected type.
                return Convert.ChangeType(userValue, expectedType);
            }
            catch
            {
                Trace.TraceWarning("Setting {0} contains invalid value {1}.", name, userValue);
                return null;
            }
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, bool value)
        {
            Key.SetValue(name, value ? 1 : 0, RegistryValueKind.DWord);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, int value)
        {
            Key.SetValue(name, value, RegistryValueKind.DWord);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, long value)
        {
            Key.SetValue(name, value, RegistryValueKind.QWord);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, DateTime value)
        {
            Key.SetValue(name, value.ToBinary(), RegistryValueKind.QWord);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, TimeSpan value)
        {
            Key.SetValue(name, value.Ticks, RegistryValueKind.QWord);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, string value)
        {
            Key.SetValue(name, value, RegistryValueKind.String);
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, int[] value)
		{
			Key.SetValue(name, String.Join(",", ((int[])value).Select(v => v.ToString()).ToArray()), RegistryValueKind.String);
		}

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, string[] value)
        {
            Key.SetValue(name, value, RegistryValueKind.MultiString);
        }

        /// <summary>
        /// Remove a user setting from the store
        /// </summary>
        /// <param name="name">name of the setting</param>
        public override void DeleteUserValue(string name)
		{
			Key.DeleteValue(name, false);
		}

        /// <summary>
        /// Discard the settings store.
        /// Close the registry key.
        /// </summary>
        public override void Discard()
        {
            if (Key != null)
            {
                Key.Close();
                // cannot set to null, as Key (and string version) are readonly
            }
        }

        /// <summary>
        /// Get the name of the settings store, in this case the registry key.
        /// </summary>
        public override String GetStoreName()
        {
            string name = "None (registry)";
            if (Key != null) { name = Key.Name; }
            return name;
        }
	}

#endif

	/// <summary>
    /// INI file implementation of <see cref="SettingsStore"/>.
	/// </summary>
	public sealed class SettingsStoreLocalIni : SettingsStore
	{
		const string DefaultSection = "ORTS";

		readonly string FilePath;

		internal SettingsStoreLocalIni(string filePath, string section)
			: base(String.IsNullOrEmpty(section) ? DefaultSection : section)
		{
			FilePath = filePath;
		}

        /// <summary>
        /// Returns an array of all sections within the store, including the one used by this instance.
        /// </summary>
        /// <returns></returns>
        public string[] GetSectionNames()
        {
            var buffer = GetSectionNamesRaw();
            if (buffer.Length == 0)
                return null;

            return buffer.Split('\0');
        }

        /// <summary>
        /// Read all section names from the backing store.
        /// </summary>
        string GetSectionNamesRaw()
        {
#if WINDOWS
            var buffer = new String('\0', 256);
            while (true)
            {
                var length = NativeMethods.GetPrivateProfileString(null, null, null, buffer, buffer.Length, FilePath);
                if (length < buffer.Length - 2)
                    return buffer.Substring(0, length);
                buffer = new String('\0', buffer.Length * 2);
            }
#else
            return String.Join("\0", ManagedIni.ReadSectionNames(FilePath));
#endif
        }

        /// <summary>
        /// Return an array of all setting-names that are in the store
        /// </summary>
        public override string[] GetUserNames()
        {
            var buffer = GetSectionRaw();
            return buffer.Split('\0').Where(s => s.Contains('=')).Select(s => s.Split('=')[0]).ToArray();
        }

        /// <summary>
        /// Read the raw "key=value" entries of the current section.
        /// </summary>
        string GetSectionRaw()
        {
#if WINDOWS
            var buffer = new String('\0', 256);
            while (true)
            {
                var length = NativeMethods.GetPrivateProfileSection(Section, buffer, buffer.Length, FilePath);
                if (length < buffer.Length - 2)
                    return buffer.Substring(0, length);
                buffer = new String('\0', buffer.Length * 2);
            }
#else
            return String.Join("\0", ManagedIni.ReadSection(FilePath, Section).Select(pair => pair.Key + "=" + pair.Value));
#endif
        }

        /// <summary>
        /// Get the value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="expectedType">Type that is expected</param>
        /// <returns>the value from the store, as a general object</returns>
        public override object GetUserValue(string name, Type expectedType)
        {
            AssertGetUserValueType(expectedType);

            var buffer = GetValueRaw(name);
            if (buffer.Length == 0)
                return null;

            var value = buffer.Split(':');
            if (value.Length != 2)
            {
                Trace.TraceWarning("Setting {0} contains invalid value {1}.", name, buffer);
                return null;
            }

            try
            {
                object userValue = null;
                switch (value[0])
                {
                    case "bool":
                        userValue = value[1].Equals("true", StringComparison.InvariantCultureIgnoreCase);
                        break;
                    case "int":
                        userValue = int.Parse(Uri.UnescapeDataString(value[1]), CultureInfo.InvariantCulture);
                        break;
                    case "long":
                        userValue = long.Parse(Uri.UnescapeDataString(value[1]), CultureInfo.InvariantCulture);
                        break;
                    case "DateTime":
                        userValue = DateTime.FromBinary(long.Parse(Uri.UnescapeDataString(value[1]), CultureInfo.InvariantCulture));
                        break;
                    case "TimeSpan":
                        userValue = TimeSpan.FromTicks(long.Parse(Uri.UnescapeDataString(value[1]), CultureInfo.InvariantCulture));
                        break;
                    case "string":
                        userValue = Uri.UnescapeDataString(value[1]);
                        break;
                    case "int[]":
                        userValue = value[1].Split(',').Select(v => int.Parse(Uri.UnescapeDataString(v), CultureInfo.InvariantCulture)).ToArray();
                        break;
                    case "string[]":
                        userValue = value[1].Split(',').Select(v => Uri.UnescapeDataString(v)).ToArray();
                        break;
                    default:
                        Trace.TraceWarning("Setting {0} contains invalid type {1}.", name, value[0]);
                        break;
                }

                // Convert whatever we're left with into the expected type.
                return Convert.ChangeType(userValue, expectedType);
            }
            catch
            {
                Trace.TraceWarning("Setting {0} contains invalid value {1}.", name, value[1]);
                return null;
            }
        }

        /// <summary>
        /// Read the raw string value of a setting from the backing store.
        /// </summary>
        string GetValueRaw(string name)
        {
#if WINDOWS
            var buffer = new String('\0', 256);
            while (true)
            {
                var length = NativeMethods.GetPrivateProfileString(Section, name, null, buffer, buffer.Length, FilePath);
                if (length < buffer.Length - 1)
                    return buffer.Substring(0, length);
                buffer = new String('\0', buffer.Length * 2);
            }
#else
            return ManagedIni.ReadValue(FilePath, Section, name) ?? String.Empty;
#endif
        }

        /// <summary>
        /// Write the raw string value of a setting to the backing store.
        /// </summary>
        void SetValueRaw(string name, string value)
        {
#if WINDOWS
            NativeMethods.WritePrivateProfileString(Section, name, value, FilePath);
#else
            ManagedIni.WriteValue(FilePath, Section, name, value);
#endif
        }

        /// <summary>
        /// Remove a setting from the backing store.
        /// </summary>
        void DeleteValueRaw(string name)
        {
#if WINDOWS
            NativeMethods.WritePrivateProfileString(Section, name, null, FilePath);
#else
            ManagedIni.WriteValue(FilePath, Section, name, null);
#endif
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, bool value)
		{
			SetValueRaw(name, "bool:" + (value ? "true" : "false"));
		}

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, int value)
        {
            SetValueRaw(name, "int:" + Uri.EscapeDataString(value.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, long value)
        {
            SetValueRaw(name, "long:" + Uri.EscapeDataString(value.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, DateTime value)
        {
            SetValueRaw(name, "DateTime:" + Uri.EscapeDataString(value.ToBinary().ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, TimeSpan value)
        {
            SetValueRaw(name, "TimeSpan:" + Uri.EscapeDataString(value.Ticks.ToString(CultureInfo.InvariantCulture)));
        }

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, string value)
		{
			SetValueRaw(name, "string:" + Uri.EscapeDataString(value));
		}

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, int[] value)
		{
			SetValueRaw(name, "int[]:" + String.Join(",", ((int[])value).Select(v => Uri.EscapeDataString(v.ToString(CultureInfo.InvariantCulture))).ToArray()));
		}

        /// <summary>
        /// Set a value of a user setting
        /// </summary>
        /// <param name="name">name of the setting</param>
        /// <param name="value">value of the setting</param>
        public override void SetUserValue(string name, string[] value)
		{
			SetValueRaw(name, "string[]:" + String.Join(",", value.Select(v => Uri.EscapeDataString(v)).ToArray()));
		}

        /// <summary>
        /// Remove a user setting from the store
        /// </summary>
        /// <param name="name">name of the setting</param>
        public override void DeleteUserValue(string name)
		{
			DeleteValueRaw(name);
		}

        /// <summary>
        /// Get the name of the settings store, in this case the INI file path.
        /// </summary>
        public override String GetStoreName()
        {
            string name = "None (file)";
            if (!String.IsNullOrEmpty(FilePath)) { name = FilePath; }
            return name;
        }
    }

    // TODO: This class and its methods should be internal visibility.
    /// <summary>
    /// Native methods for interacting with INI files. On Windows these call the Win32 profile
    /// API; all other platforms use the managed <see cref="ManagedIni"/> implementation so
    /// that simulation scripts can keep reading and writing their INI parameter files.
    /// </summary>
	public static class NativeMethods
	{
#if WINDOWS
        /// <summary>
        /// Retrieves all the keys and values for the specified section of an initialization file.
        /// </summary>
        /// <param name="sectionName">The name of the section in the initialization file.</param>
        /// <param name="value">A pointer to a buffer that receives the key name and value pairs associated with the named section. The buffer is filled with one or more null-terminated strings; the last string is followed by a second null character.</param>
        /// <param name="size">The size of the buffer pointed to by the <paramref name="value"/> parameter, in characters. The maximum profile section size is 32,767 characters.</param>
        /// <param name="fileName">The name of the initialization file. If this parameter does not contain a full path to the file, the system searches for the file in the Windows directory.</param>
        /// <returns>The return value specifies the number of characters copied to the buffer, not including the terminating null character. If the buffer is not large enough to contain all the key name and value pairs associated with the named section, the return value is equal to <paramref name="size"/> minus two.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetPrivateProfileSection(string sectionName, string value, int size, string fileName);

        /// <summary>
        /// Retrieves a string from the specified section in an initialization file.
        /// </summary>
        /// <param name="sectionName">The name of the section containing the key name. If this parameter is <c>null</c>, the <see cref="GetPrivateProfileString"/> function copies all section names in the file to the supplied buffer.</param>
        /// <param name="keyName">The name of the key whose associated string is to be retrieved. If this parameter is <c>null</c>, all key names in the section specified by the <paramref name="sectionName"/> parameter are copied to the buffer specified by the <paramref name="value"/> parameter.</param>
        /// <param name="defaultValue">A default string. If the <paramref name="keyName"/> key cannot be found in the initialization file, <see cref="GetPrivateProfileString"/> copies the default string to the <paramref name="value"/> buffer. If this parameter is <c>null</c>, the default is an empty string, <c>""</c>.
        /// Avoid specifying a default string with trailing blank characters. The function inserts a <c>null</c> character in the <paramref name="value"/> buffer to strip any trailing blanks.</param>
        /// <param name="value">A pointer to the buffer that receives the retrieved string. </param>
        /// <param name="size">The size of the buffer pointed to by the <paramref name="value"/> parameter, in characters.</param>
        /// <param name="fileName">The name of the initialization file. If this parameter does not contain a full path to the file, the system searches for the file in the Windows directory.</param>
        /// <returns>The return value is the number of characters copied to the buffer, not including the terminating <c>null</c> character.
        /// If neither <paramref name="sectionName"/> nor <paramref name="keyName"/> is <c>null</c> and the supplied destination buffer is too small to hold the requested string, the string is truncated and followed by a <c>null</c> character, and the return value is equal to <paramref name="size"/> minus one.
        /// If either <paramref name="sectionName"/> or <paramref name="keyName"/> is <c>null</c> and the supplied destination buffer is too small to hold all the strings, the last string is truncated and followed by two <c>null</c> characters. In this case, the return value is equal to <paramref name="size"/> minus two.
        /// In the event the initialization file specified by <paramref name="fileName"/> is not found, or contains invalid values, this function will set errorno with a value of '0x2' (File Not Found). To retrieve extended error information, call GetLastError.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetPrivateProfileString(string sectionName, string keyName, string defaultValue, string value, int size, string fileName);

        /// <summary>
        /// Retrieves a string from the specified section in an initialization file.
        /// </summary>
        /// <param name="sectionName">The name of the section containing the key name. If this parameter is <c>null</c>, the <see cref="GetPrivateProfileString"/> function copies all section names in the file to the supplied buffer.</param>
        /// <param name="keyName">The name of the key whose associated string is to be retrieved. If this parameter is <c>null</c>, all key names in the section specified by the <paramref name="sectionName"/> parameter are copied to the buffer specified by the <paramref name="value"/> parameter.</param>
        /// <param name="defaultValue">A default string. If the <paramref name="keyName"/> key cannot be found in the initialization file, <see cref="GetPrivateProfileString"/> copies the default string to the <paramref name="value"/> buffer. If this parameter is <c>null</c>, the default is an empty string, <c>""</c>.
        /// Avoid specifying a default string with trailing blank characters. The function inserts a <c>null</c> character in the <paramref name="value"/> buffer to strip any trailing blanks.</param>
        /// <param name="value">A pointer to the buffer that receives the retrieved string. </param>
        /// <param name="size">The size of the buffer pointed to by the <paramref name="value"/> parameter, in characters.</param>
        /// <param name="fileName">The name of the initialization file. If this parameter does not contain a full path to the file, the system searches for the file in the Windows directory.</param>
        /// <returns>The return value is the number of characters copied to the buffer, not including the terminating <c>null</c> character.
        /// If neither <paramref name="sectionName"/> nor <paramref name="keyName"/> is <c>null</c> and the supplied destination buffer is too small to hold the requested string, the string is truncated and followed by a <c>null</c> character, and the return value is equal to <paramref name="size"/> minus one.
        /// If either <paramref name="sectionName"/> or <paramref name="keyName"/> is <c>null</c> and the supplied destination buffer is too small to hold all the strings, the last string is truncated and followed by two <c>null</c> characters. In this case, the return value is equal to <paramref name="size"/> minus two.
        /// In the event the initialization file specified by <paramref name="fileName"/> is not found, or contains invalid values, this function will set errorno with a value of '0x2' (File Not Found). To retrieve extended error information, call GetLastError.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int GetPrivateProfileString(string sectionName, string keyName, string defaultValue, StringBuilder value, int size, string fileName);

        /// <summary>
        /// Copies a string into the specified section of an initialization file.
        /// </summary>
        /// <param name="sectionName">The name of the section to which the string will be copied. If the section does not exist, it is created. The name of the section is case-independent; the string can be any combination of uppercase and lowercase letters.</param>
        /// <param name="keyName">The name of the key to be associated with a string. If the key does not exist in the specified section, it is created. If this parameter is <c>null</c>, the entire section, including all entries within the section, is deleted.</param>
        /// <param name="value">A <c>null</c>-terminated string to be written to the file. If this parameter is <c>null</c>, the key pointed to by the lpKeyName parameter is deleted. </param>
        /// <param name="fileName">The name of the initialization file.
        /// If the file was created using Unicode characters, the function writes Unicode characters to the file. Otherwise, the function writes ANSI characters.</param>
        /// <returns>If the function successfully copies the string to the initialization file, the return value is nonzero.
        /// If the function fails, or if it flushes the cached version of the most recently accessed initialization file, the return value is zero. To get extended error information, call GetLastError.</returns>
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern int WritePrivateProfileString(string sectionName, string keyName, string value, string fileName);
#else
        /// <summary>
        /// Managed equivalent of the Win32 profile API. The <c>string</c> buffer overloads
        /// cannot be filled through managed code and are only kept for source compatibility;
        /// callers should use the <see cref="StringBuilder"/> overload.
        /// </summary>
        public static int GetPrivateProfileSection(string sectionName, string value, int size, string fileName)
        {
            return 0;
        }

        /// <summary>
        /// Managed equivalent of <c>GetPrivateProfileString</c> with the Win32 string buffer
        /// signature. Kept for source compatibility; use the <see cref="StringBuilder"/>
        /// overload to receive data.
        /// </summary>
        public static int GetPrivateProfileString(string sectionName, string keyName, string defaultValue, string value, int size, string fileName)
        {
            return 0;
        }

        /// <summary>
        /// Managed equivalent of <c>GetPrivateProfileString</c> using a mutable
        /// <see cref="StringBuilder"/> buffer.
        /// </summary>
        public static int GetPrivateProfileString(string sectionName, string keyName, string defaultValue, StringBuilder value, int size, string fileName)
        {
            if (value == null)
                return 0;

            string text;
            if (sectionName == null)
                text = String.Join("\0", ManagedIni.ReadSectionNames(fileName));
            else if (keyName == null)
                text = String.Join("\0", ManagedIni.ReadSection(fileName, sectionName).Select(pair => pair.Key));
            else
                text = ManagedIni.ReadValue(fileName, sectionName, keyName) ?? defaultValue ?? String.Empty;

            if (size > 0 && text.Length > size - 1)
                text = text.Substring(0, size - 1);

            value.Clear();
            value.Append(text);
            return text.Length;
        }

        /// <summary>
        /// Managed equivalent of <c>WritePrivateProfileString</c>. A <c>null</c> value deletes
        /// the key, matching the Win32 behaviour.
        /// </summary>
        public static int WritePrivateProfileString(string sectionName, string keyName, string value, string fileName)
        {
            if (String.IsNullOrEmpty(fileName) || String.IsNullOrEmpty(keyName))
                return 0;

            ManagedIni.WriteValue(fileName, sectionName ?? String.Empty, keyName, value);
            return 1;
        }
#endif
    }

    /// <summary>
    /// Minimal managed INI reader/writer used on platforms without the Win32 profile API.
    /// The on-disk format matches <c>GetPrivateProfileString</c>: sections in brackets and
    /// <c>key=value</c> entries.
    /// </summary>
    static class ManagedIni
    {
        sealed class IniSection
        {
            public IniSection(string name)
            {
                Name = name;
            }

            public string Name { get; }

            public List<KeyValuePair<string, string>> Values { get; } = new List<KeyValuePair<string, string>>();
        }

        static readonly object Sync = new object();

        public static string[] ReadSectionNames(string path)
        {
            lock (Sync)
                return Parse(path).Select(section => section.Name).ToArray();
        }

        public static KeyValuePair<string, string>[] ReadSection(string path, string section)
        {
            lock (Sync)
            {
                var match = FindSection(Parse(path), section);
                return match == null ? new KeyValuePair<string, string>[0] : match.Values.ToArray();
            }
        }

        public static string ReadValue(string path, string section, string key)
        {
            lock (Sync)
            {
                var match = FindSection(Parse(path), section);
                if (match == null)
                    return null;

                foreach (var pair in match.Values)
                {
                    if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                        return pair.Value;
                }

                return null;
            }
        }

        public static void WriteValue(string path, string section, string key, string value)
        {
            lock (Sync)
            {
                var sections = Parse(path);
                var match = FindSection(sections, section);
                if (match == null)
                {
                    match = new IniSection(section);
                    sections.Add(match);
                }

                var index = match.Values.FindIndex(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase));
                if (value == null)
                {
                    if (index >= 0)
                        match.Values.RemoveAt(index);
                }
                else if (index >= 0)
                {
                    match.Values[index] = new KeyValuePair<string, string>(match.Values[index].Key, value);
                }
                else
                {
                    match.Values.Add(new KeyValuePair<string, string>(key, value));
                }

                Write(path, sections);
            }
        }

        static IniSection FindSection(List<IniSection> sections, string section)
        {
            foreach (var candidate in sections)
            {
                if (string.Equals(candidate.Name, section, StringComparison.OrdinalIgnoreCase))
                    return candidate;
            }

            return null;
        }

        static List<IniSection> Parse(string path)
        {
            var sections = new List<IniSection>();
            if (string.IsNullOrEmpty(path) || !OrtsPath.FileExists(path))
                return sections;

            IniSection current = null;
            foreach (var rawLine in File.ReadAllLines(OrtsPath.Resolve(path)))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#')
                    continue;

                if (line[0] == '[' && line[line.Length - 1] == ']')
                {
                    current = new IniSection(line.Substring(1, line.Length - 2).Trim());
                    sections.Add(current);
                    continue;
                }

                var equals = line.IndexOf('=');
                if (equals > 0 && current != null)
                {
                    var name = line.Substring(0, equals).Trim();
                    var value = line.Substring(equals + 1).Trim();
                    current.Values.Add(new KeyValuePair<string, string>(name, value));
                }
            }

            return sections;
        }

        static void Write(string path, List<IniSection> sections)
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var lines = new List<string>();
            foreach (var section in sections)
            {
                lines.Add("[" + section.Name + "]");
                foreach (var pair in section.Values)
                    lines.Add(pair.Key + "=" + pair.Value);
                lines.Add(String.Empty);
            }

            // Write to a temporary file first so a crash or full disk cannot truncate the
            // existing settings file.
            var tempPath = path + ".tmp";
            File.WriteAllLines(tempPath, lines, new UTF8Encoding(false));
            File.Move(tempPath, path, true);
        }
    }
}
