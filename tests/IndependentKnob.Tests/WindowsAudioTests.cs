using System.Runtime.InteropServices;
using IndependentKnob.Windows;
using NAudio.CoreAudioApi;

namespace IndependentKnob.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class WindowsAudioTests
{
    [Fact]
    public void Lists_the_outputs_and_marks_the_one_windows_plays_through()
    {
        string? current = CurrentOutput();

        var outputs = new WindowsAudio().Outputs();

        Assert.Equal(current, outputs.SingleOrDefault(o => o.IsDefault)?.Id);
        Assert.All(outputs, o => Assert.NotEmpty(o.Name));
    }

    // Null on machines without sound, such as build servers.
    static string? CurrentOutput()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            return enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device) ? device.ID : null;
        }
        catch (COMException)
        {
            return null;
        }
    }

    [Fact]
    public void Output_that_does_not_exist_is_refused()
    {
        Assert.False(new WindowsAudio().TrySetOutput("not-a-device"));
    }
}
