using IndependentKnob.Windows;
using Microsoft.Win32;

namespace IndependentKnob.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class StartupEntryTests : IDisposable
{
    readonly string subKey = @"Software\IndependentKnobTests\" + Guid.NewGuid();

    public void Dispose() => Registry.CurrentUser.DeleteSubKeyTree(subKey, throwOnMissingSubKey: false);

    [Fact]
    public void Disabled_by_default()
    {
        Assert.False(new StartupEntry(subKey).IsEnabled);
    }

    [Fact]
    public void Enabling_then_disabling_toggles_it()
    {
        var entry = new StartupEntry(subKey);
        entry.Set(true);
        Assert.True(entry.IsEnabled);
        entry.Set(false);
        Assert.False(entry.IsEnabled);
    }

    [Fact]
    public void Disabling_when_not_enabled_is_harmless()
    {
        new StartupEntry(subKey).Set(false);
    }
}
