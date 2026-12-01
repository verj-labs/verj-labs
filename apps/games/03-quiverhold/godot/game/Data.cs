using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using Quiverhold.Core;

namespace Quiverhold.Game;

/// <summary>Player settings, saved to user://settings.json.</summary>
public sealed class Settings
{
    public string Pack = "medieval";
    public float Master = 0.8f, Music = 0.7f, Effects = 0.8f;
    public bool EdgePan = true;
    public bool Fullscreen;
    /// <summary>"1920x1080", or empty for the game's default window.</summary>
    public string Resolution = "";
    public float UiScale = 1f;
    public bool Shadows = true;
    public bool ShowFps;
    public float CameraSpeed = 1f;
}

/// <summary>
/// The engine side of data: loads the content pack from res://content/&lt;pack&gt;/ through
/// Godot's file access, and keeps the profile, settings and save slots in user://.
/// The core never touches files; it gets text through a delegate.
/// </summary>
public static class Data
{
    private static Content? _content;
    private static Profile? _profile;
    private static Settings? _settings;
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };

    public const int SaveSlots = 3;

    public static Settings Settings => _settings ??= LoadSettings();
    public static Content C => _content ??= LoadPack(Settings.Pack);
    public static Profile Profile => _profile ??= Profile.Load(C, Read($"user://profile_{C.Pack.Id}.json"));

    public static IEnumerable<string> Packs()
    {
        using var dir = DirAccess.Open("res://content");
        if (dir == null) yield break;
        foreach (var d in dir.GetDirectories()) if (FileAccess.FileExists($"res://content/{d}/pack.json")) yield return d;
    }

    public static Content LoadPack(string pack)
    {
        if (!FileAccess.FileExists($"res://content/{pack}/pack.json")) pack = "medieval";
        return Content.Load(f => Read($"res://content/{pack}/{f}"));
    }

    /// <summary>Switch to another theme pack (the next scene reload uses it).</summary>
    public static void UsePack(string pack)
    {
        Settings.Pack = pack;
        SaveSettings();
        _content = null;
        _profile = null;
    }

    /// <summary>Use a pack for this run only (the --pack= command line), without saving it.</summary>
    public static void UsePackForRun(string pack)
    {
        Settings.Pack = pack;
        _content = null;
        _profile = null;
    }

    public static string? Read(string path) => FileAccess.FileExists(path) ? FileAccess.GetFileAsString(path) : null;

    private static void Write(string path, string text)
    {
        using var f = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        f?.StoreString(text);
    }

    public static void SaveProfile() => Write($"user://profile_{C.Pack.Id}.json", Profile.Save());

    private static Settings LoadSettings()
    {
        try { return JsonSerializer.Deserialize<Settings>(Read("user://settings.json") ?? "{}", Json) ?? new Settings(); }
        catch (JsonException) { return new Settings(); }
    }

    public static void SaveSettings()
    {
        Write("user://settings.json", JsonSerializer.Serialize(Settings, Json));
        Apply();
    }

    /// <summary>Apply settings that live in the engine: volume, window, shadows.</summary>
    public static void Apply()
    {
        var s = Settings;
        SetBus("Master", s.Master);
        DisplayPrefs.Apply(s.Fullscreen, s.Resolution ?? "", s.UiScale);
    }

    private static void SetBus(string bus, float v)
    {
        int i = AudioServer.GetBusIndex(bus);
        if (i < 0) return;
        AudioServer.SetBusVolumeDb(i, Mathf.LinearToDb(Mathf.Max(0.0001f, v)));
        AudioServer.SetBusMute(i, v <= 0.001f);
    }

    // ---------- save slots ----------

    private static string SlotPath(int slot) => $"user://save_{C.Pack.Id}_{slot}.json";

    public static void SaveGame(Sim sim, int slot) => Write(SlotPath(slot), sim.Save());

    public static Sim? LoadGame(int slot)
    {
        var text = Read(SlotPath(slot));
        if (text == null) return null;
        try { return Sim.Load(C, text); }
        catch (Exception e) { GD.PrintErr($"Could not load slot {slot}: {e.Message}"); return null; }
    }

    /// <summary>A line describing a slot, or null when it is empty.</summary>
    public static string? SlotInfo(int slot)
    {
        var text = Read(SlotPath(slot));
        if (text == null) return null;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var r = doc.RootElement;
            string map = r.GetProperty("Map").GetString() ?? "?";
            float time = r.GetProperty("Time").GetSingle();
            int day = (int)(time / Config.DayLength) + 1;
            string name = C.HasMap(map) ? C.Map(map).Name : map;
            return $"{name}, day {day}";
        }
        catch (Exception) { return "unreadable"; }
    }
}
