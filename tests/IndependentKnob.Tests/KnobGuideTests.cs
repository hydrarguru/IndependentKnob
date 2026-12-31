using Xunit;

namespace IndependentKnob.Tests;

public class KnobGuideTests
{
    static Settings With(TargetMode mode) => new() { Mode = mode, Apps = [new("Spotify", "Spotify"), new("Discord", "Discord", Modifier.Ctrl)] };

    [Fact]
    public void No_apps_means_plain_windows_volume_in_every_mode()
    {
        foreach (var mode in Enum.GetValues<TargetMode>())
            Assert.Equal([new("Turn", "Windows volume"), new("Press", "Windows mute")], KnobGuide.For(new Settings { Mode = mode }));
    }

    [Theory]
    [InlineData(MuteTrigger.DoublePress, "Double-press")]
    [InlineData(MuteTrigger.LongPress, "Press and hold")]
    [InlineData(MuteTrigger.ModifierPress, "Shift + press")]
    public void Selected_app_mode_names_the_chosen_mute_gesture(MuteTrigger trigger, string gesture)
    {
        var s = With(TargetMode.Cycle);
        s.MuteTrigger = trigger;
        s.MuteModifier = Modifier.Shift;
        Assert.Equal([new("Turn", "Selected app"), new("Press", "Next app"), new(gesture, "Mute")], KnobGuide.For(s));
    }

    [Fact]
    public void Hold_key_is_part_of_every_gesture_and_the_plain_turn_is_windows_volume()
    {
        var s = With(TargetMode.Cycle);
        s.ActivationModifier = Modifier.Alt;
        s.MuteTrigger = MuteTrigger.ModifierPress;
        Assert.Equal([new("Alt + turn", "Selected app"), new("Alt + press", "Next app"), new("Alt + Ctrl + press", "Mute"),
            new("Without Alt", "Windows volume")], KnobGuide.For(s));
    }

    [Fact]
    public void Mute_is_left_out_when_its_key_is_the_hold_key()
    {
        var s = With(TargetMode.Cycle);
        s.ActivationModifier = s.MuteModifier = Modifier.Ctrl;
        s.MuteTrigger = MuteTrigger.ModifierPress;
        Assert.Equal([new("Ctrl + turn", "Selected app"), new("Ctrl + press", "Next app"), new("Without Ctrl", "Windows volume")], KnobGuide.For(s));
    }

    [Theory]
    [InlineData(null, "Windows volume")]
    [InlineData("discord", "Discord")]
    public void App_in_use_mode_says_what_happens_to_an_unlisted_app(string? fallback, string result)
    {
        var s = With(TargetMode.Focused);
        s.DefaultApp = fallback;
        Assert.Equal([new("Turn", "App you're using"), new("Press", "Mute"), new("If it isn't listed", result)], KnobGuide.For(s));
    }

    [Fact]
    public void Key_mode_lists_the_first_app_on_each_key_like_the_router()
    {
        var s = With(TargetMode.Modifiers);
        s.Apps.Add(new("vlc", "VLC", Modifier.Ctrl));
        s.ActivationModifier = Modifier.Shift; // only used by the other modes
        Assert.Equal([new("Turn", "Spotify"), new("Ctrl + turn", "Discord"), new("Press", "Mute the same one")], KnobGuide.For(s));
    }

    [Fact]
    public void Key_mode_without_a_keyless_app_leaves_the_plain_turn_to_windows()
    {
        var s = With(TargetMode.Modifiers);
        s.Apps.RemoveAt(0);
        Assert.Equal([new("Turn", "Windows volume"), new("Ctrl + turn", "Discord"), new("Press", "Mute the same one")], KnobGuide.For(s));
    }

    [Fact]
    public void Output_shortcut_is_listed_even_without_apps()
    {
        Assert.Equal(new KnobHint("Alt + press", "Next sound output"), KnobGuide.For(new Settings { OutputModifier = Modifier.Alt })[^1]);
    }

    [Theory]
    [InlineData(MuteTrigger.DoublePress)]
    [InlineData(MuteTrigger.LongPress)]
    public void Output_shortcut_on_the_hold_key_takes_over_every_press(MuteTrigger trigger)
    {
        var s = With(TargetMode.Cycle);
        s.MuteTrigger = trigger;
        s.ActivationModifier = s.OutputModifier = Modifier.Ctrl;
        Assert.Equal([new("Ctrl + turn", "Selected app"), new("Without Ctrl", "Windows volume"),
            new("Ctrl + press", "Next sound output")], KnobGuide.For(s));
    }
}
