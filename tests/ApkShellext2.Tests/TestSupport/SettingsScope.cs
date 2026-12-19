using System;
using System.Collections.Generic;
using Microsoft.Win32;

namespace ApkShellext2.Tests
{
    /// <summary>
    /// Saves the HKCU\Software\ApkShellext2 values a test touches and puts them back on Dispose,
    /// so a run never leaves the machine's language or store preferences changed.
    /// </summary>
    internal sealed class SettingsScope : IDisposable
    {
        private const string KeyPath = @"Software\ApkShellext2";

        private readonly List<string> names = new List<string>();
        private readonly List<object> values = new List<object>();
        private readonly List<RegistryValueKind> kinds = new List<RegistryValueKind>();

        public SettingsScope Set(string name, string value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                if (!names.Contains(name))
                {
                    names.Add(name);
                    values.Add(key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
                    kinds.Add(key.GetValue(name, null) == null
                        ? RegistryValueKind.Unknown
                        : key.GetValueKind(name));
                }

                key.SetValue(name, value, RegistryValueKind.String);
            }

            return this;
        }

        public SettingsScope SetDword(string name, int value)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                if (!names.Contains(name))
                {
                    names.Add(name);
                    values.Add(key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames));
                    kinds.Add(key.GetValue(name, null) == null
                        ? RegistryValueKind.Unknown
                        : key.GetValueKind(name));
                }

                key.SetValue(name, value, RegistryValueKind.DWord);
            }

            return this;
        }

        public void Dispose()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
            {
                for (int i = 0; i < names.Count; i++)
                {
                    if (values[i] == null)
                    {
                        key.DeleteValue(names[i], false);
                    }
                    else
                    {
                        key.SetValue(names[i], values[i], kinds[i] == RegistryValueKind.Unknown
                            ? RegistryValueKind.String
                            : kinds[i]);
                    }
                }
            }
        }
    }
}
