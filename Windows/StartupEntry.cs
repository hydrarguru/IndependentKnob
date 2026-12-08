using System;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace IndependentKnob.Windows;

// "Start with Windows" lives in the per-user Run key (no admin needed); the installer writes the same value.
[SupportedOSPlatform("windows")]
public class StartupEntry(string subKey = StartupEntry.RunKey)
{
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "IndependentKnob";

    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(subKey);
            return key?.GetValue(ValueName) != null;
        }
    }

    public void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(subKey);
        if (enabled) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
