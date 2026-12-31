using System;
using System.Collections.Generic;
using System.Linq;

namespace IndependentKnob;

public enum ActionKind { PassThrough, VolumeUp, VolumeDown, ToggleMute, CycleNext, NextOutput }

public record KnobAction(ActionKind Kind, string? App = null);

// Selected = index into Settings.Apps of the app Cycle mode is controlling.
public record RouterState(int Selected = 0);

// Decides what a knob event does. No OS calls, so every mode is unit-testable.
public static class Router
{
    static readonly KnobAction Pass = new(ActionKind.PassThrough);

    // False when an activation modifier is set (Cycle/Focused) and not held: the key is plain Windows volume.
    public static bool Active(Settings s, KnobEvent e) =>
        s.Mode == TargetMode.Modifiers || (e.Modifier & s.ActivationModifier) == s.ActivationModifier;

    public static bool SwitchesOutput(Settings s, KnobEvent e) =>
        e.Kind == KnobKind.Press && s.OutputModifier != Modifier.None && e.Modifier == s.OutputModifier;

    // True when the output shortcut takes over a press that would do something else.
    public static bool OutputShortcutClashes(Settings s) => s.OutputModifier != Modifier.None && (s.Mode == TargetMode.Modifiers
        ? s.Apps.Exists(a => a.Modifier == s.OutputModifier)
        : s.ActivationModifier == s.OutputModifier
            || (s.Mode == TargetMode.Cycle && s.MuteTrigger == MuteTrigger.ModifierPress
                && s.ActivationModifier == Modifier.None && s.MuteModifier == s.OutputModifier));

    // The output after the current one, starting over at the end; null when there is nothing to switch to.
    public static AudioOutput? NextOutput(IReadOnlyList<AudioOutput> outputs)
    {
        int current = outputs.ToList().FindIndex(o => o.IsDefault); // none: -1, so the first one is next
        var next = outputs.Count == 0 ? null : outputs[(current + 1) % outputs.Count];
        return next is { IsDefault: true } ? null : next;
    }

    // timedMute: Cycle + DoublePress/LongPress only. The caller times the press and calls Route once:
    // true for a double press or a press held long enough, false for a plain single press.
    public static (KnobAction Action, RouterState State) Route(
        Settings s, RouterState st, KnobEvent e, Func<string, bool> hasSession,
        string? foreground, bool timedMute = false)
    {
        if (SwitchesOutput(s, e)) return (new KnobAction(ActionKind.NextOutput), st);
        if (e.Kind == KnobKind.Release || !Active(s, e)) return (Pass, st);
        // The activation key is consumed; what's left is what Modifier + press mute compares against.
        if (s.Mode != TargetMode.Modifiers) e = e with { Modifier = e.Modifier & ~s.ActivationModifier };

        if (s.Mode == TargetMode.Cycle && e.Kind == KnobKind.Press)
        {
            bool mute = s.MuteTrigger == MuteTrigger.ModifierPress
                ? e.Modifier == s.MuteModifier
                : timedMute;
            if (mute) return (Act(ActionKind.ToggleMute, Selected(s, st), hasSession), st);

            // Skip apps that aren't playing; wraps back to the current app if it's the only one.
            for (int i = 1; i <= s.Apps.Count; i++)
            {
                int next = (st.Selected + i) % s.Apps.Count;
                if (hasSession(s.Apps[next].ProcessName))
                    return (new KnobAction(ActionKind.CycleNext, s.Apps[next].ProcessName), new RouterState(next));
            }
            return (Pass, st);
        }

        string? app = s.Mode switch
        {
            TargetMode.Cycle => Selected(s, st),
            TargetMode.Focused => s.Apps.FirstOrDefault(a => Settings.Same(a.ProcessName, foreground))?.ProcessName ?? s.DefaultApp,
            _ => s.Apps.FirstOrDefault(a => a.Modifier == e.Modifier)?.ProcessName,
        };
        var kind = e.Kind switch
        {
            KnobKind.Up => ActionKind.VolumeUp,
            KnobKind.Down => ActionKind.VolumeDown,
            _ => ActionKind.ToggleMute,
        };
        return (Act(kind, app, hasSession), st);
    }

    // Cycle mode's current app (process name); also shown in the tray tooltip.
    public static string? Selected(Settings s, RouterState st) =>
        s.Apps.Count == 0 ? null : s.Apps[st.Selected % s.Apps.Count].ProcessName;

    static KnobAction Act(ActionKind kind, string? app, Func<string, bool> hasSession) =>
        app != null && hasSession(app) ? new KnobAction(kind, app) : Pass;
}
