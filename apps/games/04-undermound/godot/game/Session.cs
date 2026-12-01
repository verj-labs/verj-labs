using System;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>What the next scene load should play: a fresh colony, a loaded save, a daughter's colony, the tutorial.</summary>
public static class Session
{
    public static Sim? Next;
    public static bool Tutorial;
    /// <summary>Skip the title screen on the next load (the player already chose what to play).</summary>
    public static bool SkipTitle;

    public static int NewSeed() => (int)(Time.GetUnixTimeFromSystem() % 1_000_000) + (int)GD.Randi() % 1000;
}

/// <summary>One save slot. Written to a temporary file first, so a crash while saving cannot ruin it.</summary>
public static class SaveSlot
{
    /// <summary>Put in front of file names; the flow check uses its own files, never the player's.</summary>
    public static string Prefix = "";
    public static string Path => $"user://{Prefix}colony.sav";
    private static string Temp => Path + ".tmp";

    public static bool Exists => FileAccess.FileExists(Path);

    public static string? Write(Sim sim)
    {
        try
        {
            byte[] data = sim.SaveToBytes();
            using (var f = FileAccess.Open(Temp, FileAccess.ModeFlags.Write))
            {
                if (f == null) return $"Could not write the save ({FileAccess.GetOpenError()}).";
                f.StoreBuffer(data);
            }
            var dir = DirAccess.Open("user://");
            if (dir == null) return "Could not open the save folder.";
            var err = dir.Rename(Temp.Replace("user://", ""), Path.Replace("user://", ""));
            return err == Error.Ok ? null : $"Could not finish the save ({err}).";
        }
        catch (Exception e)
        {
            return $"Could not save: {e.Message}";
        }
    }

    /// <summary>The saved colony, or null with a reason.</summary>
    public static Sim? Read(out string? error)
    {
        error = null;
        try
        {
            if (!Exists) { error = "There is no saved colony."; return null; }
            byte[] data = FileAccess.GetFileAsBytes(Path);
            return Sim.LoadFromBytes(data);
        }
        catch (Exception e)
        {
            error = $"The saved colony could not be read: {e.Message}";
            return null;
        }
    }

    public static void Delete()
    {
        if (Exists) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
    }

    /// <summary>A line for the title screen: which colony is saved and when in its year.</summary>
    public static string? Describe()
    {
        var sim = Read(out _);
        if (sim == null) return null;
        return $"{sim.ColonyName}: {sim.Season.ToString().ToLower()}, year {sim.Year}, {sim.Ants.Count} ants";
    }
}

/// <summary>The lineage, kept in user://lineage.json.</summary>
public static class LineageStore
{
    private static string Path => $"user://{SaveSlot.Prefix}lineage.json";

    public static void Delete()
    {
        if (FileAccess.FileExists(Path)) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(Path));
    }

    public static Lineage Load()
    {
        if (!FileAccess.FileExists(Path)) return new Lineage();
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Read);
        return f == null ? new Lineage() : Lineage.FromJson(f.GetAsText());
    }

    public static void Save(Lineage lineage)
    {
        using var f = FileAccess.Open(Path, FileAccess.ModeFlags.Write);
        f?.StoreString(lineage.ToJson());
    }
}

/// <summary>Player settings, kept in user://settings.cfg, and the audio buses they control.</summary>
public static class Settings
{
    private const string Path = "user://settings.cfg";

    public static float Master = 0.8f, Music = 0.6f, Effects = 0.8f;
    public static bool Fullscreen;
    /// <summary>"1920x1080", or empty for the game's default window.</summary>
    public static string Resolution = "";
    public static float UiScale = 1f;
    public static bool Autosave = true;
    public static bool Tips = true;
    /// <summary>New colonies get half-length seasons (a 36-minute year).</summary>
    public static bool ShortYears;

    public static void Load()
    {
        var cfg = new ConfigFile();
        if (cfg.Load(Path) == Error.Ok)
        {
            Master = (float)cfg.GetValue("audio", "master", Master);
            Music = (float)cfg.GetValue("audio", "music", Music);
            Effects = (float)cfg.GetValue("audio", "effects", Effects);
            Fullscreen = (bool)cfg.GetValue("video", "fullscreen", Fullscreen);
            Resolution = (string)cfg.GetValue("video", "resolution", Resolution);
            UiScale = (float)cfg.GetValue("video", "ui_scale", UiScale);
            Autosave = (bool)cfg.GetValue("game", "autosave", Autosave);
            Tips = (bool)cfg.GetValue("game", "tips", Tips);
            ShortYears = (bool)cfg.GetValue("game", "short_years", ShortYears);
        }
        Apply();
    }

    public static void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue("audio", "master", Master);
        cfg.SetValue("audio", "music", Music);
        cfg.SetValue("audio", "effects", Effects);
        cfg.SetValue("video", "fullscreen", Fullscreen);
        cfg.SetValue("video", "resolution", Resolution);
        cfg.SetValue("video", "ui_scale", UiScale);
        cfg.SetValue("game", "autosave", Autosave);
        cfg.SetValue("game", "tips", Tips);
        cfg.SetValue("game", "short_years", ShortYears);
        cfg.Save(Path);
    }

    public static void Apply()
    {
        EnsureBuses();
        SetBus("Master", Master);
        SetBus("Music", Music);
        SetBus("Effects", Effects);
        DisplayPrefs.Apply(Fullscreen, Resolution, UiScale);
    }

    private static void SetBus(string name, float linear)
    {
        int i = AudioServer.GetBusIndex(name);
        if (i < 0) return;
        AudioServer.SetBusVolumeDb(i, linear <= 0.001f ? -80 : Mathf.LinearToDb(linear));
        AudioServer.SetBusMute(i, linear <= 0.001f);
    }

    /// <summary>Music and Effects buses feeding the master, made at start-up.</summary>
    public static void EnsureBuses()
    {
        foreach (string name in new[] { "Music", "Effects" })
        {
            if (AudioServer.GetBusIndex(name) >= 0) continue;
            AudioServer.AddBus();
            int i = AudioServer.BusCount - 1;
            AudioServer.SetBusName(i, name);
            AudioServer.SetBusSend(i, "Master");
        }
    }
}
