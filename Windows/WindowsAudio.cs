using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace IndependentKnob.Windows;

// Per-app volume through the Core Audio session API on the default output device.
// The device is looked up on every call, so switching speakers/headphones just works.
[SupportedOSPlatform("windows")]
public sealed class WindowsAudio : IAudio
{
    public IReadOnlyList<(string ProcessName, string DisplayName)> Sessions() =>
        With(null, all => all
            .Select(x => (x.Name, string.IsNullOrEmpty(x.Session.DisplayName) ? x.Name : x.Session.DisplayName))
            .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList());

    public AudioState? TryGet(string app) => With(app, s =>
        s.Count == 0 ? null : new AudioState(s[0].Session.SimpleAudioVolume.Volume, s[0].Session.SimpleAudioVolume.Mute));

    public AudioState? TryAdjust(string app, float step) => SetVolume(app, current => current + step);

    public AudioState? TrySet(string app, float volume) => SetVolume(app, _ => volume);

    // Like the Windows volume keys, changing the volume also unmutes.
    static AudioState? SetVolume(string app, Func<float, float> target) => With(app, s =>
    {
        if (s.Count == 0) return null;
        float volume = Math.Clamp(target(s[0].Session.SimpleAudioVolume.Volume), 0f, 1f);
        foreach (var (session, _) in s)
        {
            session.SimpleAudioVolume.Volume = volume;
            session.SimpleAudioVolume.Mute = false;
        }
        return new AudioState(volume, false);
    });

    public AudioState? TryToggleMute(string app) => With(app, s =>
    {
        if (s.Count == 0) return null;
        bool mute = !s[0].Session.SimpleAudioVolume.Mute;
        foreach (var (session, _) in s) session.SimpleAudioVolume.Mute = mute;
        return new AudioState(s[0].Session.SimpleAudioVolume.Volume, mute);
    });

    public IReadOnlyList<AudioOutput> Outputs()
    {
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            string? current = null;
            if (enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var playing))
                using (playing) current = playing.ID;

            var outputs = new List<AudioOutput>();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
                using (device) outputs.Add(new AudioOutput(device.ID, device.FriendlyName, device.ID == current));
            return outputs;
        }
        catch (COMException)
        {
            return []; // a device went away while listing, as in With
        }
    }

    // Windows keeps a default per role; all three move, so calls and games follow the music.
    public bool TrySetOutput(string id) =>
        Native.CoCreateInstance(Native.PolicyConfigClient, 0, Native.CLSCTX_ALL, typeof(IPolicyConfig).GUID, out var config) == 0
        && new[] { Role.Console, Role.Multimedia, Role.Communications }.All(role => config!.SetDefaultEndpoint(id, (int)role) == 0);

    // Runs f over the live sessions of the default output device, filtered to one process name when app is set.
    static T With<T>(string? app, Func<List<(AudioSessionControl Session, string Name)>, T> f)
    {
        var list = new List<(AudioSessionControl Session, string Name)>();
        try
        {
            using var enumerator = new MMDeviceEnumerator();
            if (!enumerator.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var device)) return f(list);
            using (device)
            {
                var manager = device.AudioSessionManager;
                manager.RefreshSessions();
                var sessions = manager.Sessions;
                for (int i = 0; i < sessions.Count; i++)
                {
                    var session = sessions[i];
                    string? name = session.IsSystemSoundsSession || session.State == AudioSessionState.AudioSessionStateExpired
                        ? null
                        : ProcessName(session.GetProcessID);
                    if (name != null && (app == null || Settings.Same(name, app)))
                        list.Add((session, name));
                    else
                        session.Dispose();
                }
                return f(list);
            }
        }
        catch (COMException)
        {
            // The output device went away mid-call (unplugged, switched, audio service restarting):
            // treat it as nothing playing this time instead of crashing.
            return f([]);
        }
        finally
        {
            foreach (var (session, _) in list) session.Dispose();
        }
    }

    internal static string? ProcessName(uint pid)
    {
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return process.ProcessName;
        }
        // ArgumentException: already gone. InvalidOperationException: exited between the lookup and reading its name.
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
