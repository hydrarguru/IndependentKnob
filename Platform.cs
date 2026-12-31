using System;
using System.Collections.Generic;
using Avalonia.Media;

namespace IndependentKnob;

// Flags: a KnobEvent carries every modifier held, so e.g. hold-Ctrl plus Shift+press can be told apart.
[Flags]
public enum Modifier { None = 0, Ctrl = 1, Shift = 2, Alt = 4 }

// Release: the knob button was let go (for press-and-hold); it never reaches the Router.
public enum KnobKind { Up, Down, Press, Release }

public record KnobEvent(KnobKind Kind, Modifier Modifier = Modifier.None);

public record AudioState(float Volume, bool Muted);

// Id is the OS's own name for the device; Name is what the user sees, e.g. "Headphones (USB Audio)".
public record AudioOutput(string Id, string Name, bool IsDefault);

// Apps are identified by process name; one name may own several sessions, all adjusted together.
// A null result means the app has no audio session, so the caller lets the key through.
public interface IAudio
{
    IReadOnlyList<(string ProcessName, string DisplayName)> Sessions();
    AudioState? TryGet(string app);
    AudioState? TryAdjust(string app, float step);
    AudioState? TrySet(string app, float volume);
    AudioState? TryToggleMute(string app);
    IReadOnlyList<AudioOutput> Outputs();
    // Makes the device the one Windows plays through; false if it's gone or Windows refuses.
    bool TrySetOutput(string id);
}

// The app's own logo for the overlay; null when none can be found.
public interface IAppIcons
{
    IImage? TryGet(string app);
    // Null when the file is missing or isn't something with a picture in it.
    IImage? FromFile(string path);
}

public interface IForeground
{
    string? ProcessName();
}

// Disposing stops listening (and gives the keys back to the OS).
public interface IKnobInput : IDisposable
{
    // Return true to swallow the key, false to pass it on to Windows.
    event Func<KnobEvent, bool>? Knob;
}
