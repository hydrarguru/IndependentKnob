using System.Collections.Generic;
using System.Linq;

namespace IndependentKnob;

public record KnobHint(string Gesture, string Result);

public static class KnobGuide
{
    const string WindowsVolume = "Windows volume";

    public static IReadOnlyList<KnobHint> For(Settings s)
    {
        var hints = ForApps(s);
        if (s.OutputModifier == Modifier.None) return hints;
        string gesture = With(s.OutputModifier, "Press");
        return [.. hints.Where(h => h.Gesture != gesture), new(gesture, "Next sound output")];
    }

    static IReadOnlyList<KnobHint> ForApps(Settings s)
    {
        if (s.Apps.Count == 0) return [new("Turn", WindowsVolume), new("Press", "Windows mute")];
        if (s.Mode == TargetMode.Modifiers) return ForKeys(s);

        var hints = new List<KnobHint>();
        if (s.Mode == TargetMode.Cycle)
        {
            hints.Add(new(Held(s, "Turn"), "Selected app"));
            hints.Add(new(Held(s, "Press"), "Next app"));
            if (MuteGesture(s) is { } mute) hints.Add(new(Held(s, mute), "Mute"));
        }
        else
        {
            hints.Add(new(Held(s, "Turn"), "App you're using"));
            hints.Add(new(Held(s, "Press"), "Mute"));
            hints.Add(new("If it isn't listed", s.DefaultApp is { } app ? DisplayName(s, app) : WindowsVolume));
        }
        if (s.ActivationModifier != Modifier.None) hints.Add(new($"Without {s.ActivationModifier}", WindowsVolume));
        return hints;
    }

    // Router gives each key to the first app that has it, so later apps on the same key aren't named.
    static List<KnobHint> ForKeys(Settings s)
    {
        var hints = s.Apps.DistinctBy(a => a.Modifier).OrderBy(a => a.Modifier)
            .Select(a => new KnobHint(With(a.Modifier, "Turn"), a.DisplayName)).ToList();
        if (s.Apps.TrueForAll(a => a.Modifier != Modifier.None)) hints.Insert(0, new("Turn", WindowsVolume));
        hints.Add(new("Press", "Mute the same one"));
        return hints;
    }

    // Null when the gesture can't mute: the output shortcut takes every press made with just the hold key,
    // and a mute key that is also the hold key is used up as the hold key by Router.
    static string? MuteGesture(Settings s) => s.MuteTrigger switch
    {
        MuteTrigger.DoublePress or MuteTrigger.LongPress when TakenByOutputShortcut(s) => null,
        MuteTrigger.DoublePress => "Double-press",
        MuteTrigger.LongPress => "Press and hold",
        _ => s.MuteModifier == s.ActivationModifier ? null : With(s.MuteModifier, "Press"),
    };

    static bool TakenByOutputShortcut(Settings s) => s.OutputModifier != Modifier.None && s.OutputModifier == s.ActivationModifier;

    static string Held(Settings s, string gesture) => With(s.ActivationModifier, gesture);

    static string With(Modifier key, string gesture) =>
        key == Modifier.None ? gesture : $"{key} + {(gesture.Contains('+') ? gesture : gesture.ToLowerInvariant())}";

    static string DisplayName(Settings s, string app) => s.Apps.Find(a => Settings.Same(a.ProcessName, app))?.DisplayName ?? app;
}
