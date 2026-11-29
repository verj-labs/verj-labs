using System;
using System.IO;
using System.Text;

namespace Undermound.Core;

/// <summary>
/// Saving and loading a game: every value that changes as the colony plays, written in a small
/// versioned binary format. A loaded game carries on exactly as the saved one would have.
/// </summary>
public sealed partial class Sim
{
    private const uint SaveMagic = 0x444E4D55;   // "UMND"
    public const int SaveVersion = 2;

    public void Save(Stream stream)
    {
        using var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        w.Write(SaveMagic);
        w.Write(SaveVersion);
        w.Write(World.Width);
        w.Write(World.Height);
        w.Write(Seed);

        // The colony
        w.Write(Time); w.Write(Food); w.Write(QueenCell); w.Write(QueenAlive);
        w.Write(GameOver ?? ""); w.Write(SeasonLength); w.Write(AutoWeather);
        w.Write(Generation); w.Write(ColonyName); w.Write((uint)Traits); w.Write(LineageId); w.Write(TutorialStep);
        w.Write(Priorities.Dig); w.Write(Priorities.Forage); w.Write(Priorities.Nurse); w.Write(Priorities.Soldiers);
        foreach (int v in new[] { Hatched, WorkersDied, BroodDrowned, CellsDug, FoodGathered, QueensFlown, PeakColony, SpidersDrivenOff, Starved })
            w.Write(v);
        WriteReport(w, _yearStart);
        w.Write(Report != null);
        if (Report != null) WriteReport(w, Report);

        // Hidden state: the random generator and every timer
        w.Write(_rng.State); w.Write(_nextAntId); w.Write((byte)_lastSeason); w.Write(_lastYear);
        foreach (float v in new[] { _eggTimer, _starveTimer, _queenWet, _queenCold, _queenTimer, _rescueTimer, _foodSpawnTimer, _spiderTimer })
            w.Write(v);
        w.Write(_sweepLeft); w.Write(_rainWarned); w.Write(FlightUnderway);
        // Whether the nest changed since the flow fields were last built (they rebuild next tick).
        w.Write(_fieldLayout != World.LayoutVersion || _fieldOrders != World.OrdersVersion);
        w.Write(Raining); w.Write(RainLeft); w.Write(NextRainIn); w.Write(Snow); w.Write(MeltLeft);

        // The world
        var World_ = World;
        WriteBytes(w, World_.Cells, c => (byte)c);
        WriteBytes(w, World_.Base, c => (byte)c);
        WriteBytes(w, World_.Rooms, r => (byte)r);
        WriteBytes(w, World_.DigOrder, b => b ? (byte)1 : (byte)0);
        WriteBytes(w, World_.Avoid, b => b ? (byte)1 : (byte)0);
        WriteFloats(w, World_.DigProgress);
        WriteFloats(w, World_.Water);
        WriteFloats(w, World_.Scent);
        WriteFloats(w, World_.Guide);
        WriteFloats(w, World_.Alarm);
        foreach (int m in World_.Mound) w.Write(m);
        w.Write(World_.Food.Count);
        foreach (var f in World_.Food) { w.Write(f.X); w.Write(f.Amount); w.Write(f.Max); w.Write((byte)f.Kind); }

        // Ants, brood and spiders
        w.Write(Ants.Count);
        foreach (var a in Ants)
        {
            w.Write(a.Id); w.Write((byte)a.Caste); w.Write(a.Cell); w.Write(a.Next); w.Write(a.T);
            w.Write((byte)a.Job); w.Write((byte)a.Carrying); w.Write(a.Dir); w.Write(a.Travelled); w.Write(a.TargetX);
            w.Write(a.Timer); w.Write(a.Submerged); w.Write(a.Waited); w.Write(a.Chill); w.Write(a.Hp); w.Write(a.Flight);
            w.Write(a.Grabbed); w.Write(a.FacingX); w.Write(a.FacingY); w.Write(a.Side);
        }
        w.Write(Brood.Count);
        foreach (var b in Brood)
        {
            w.Write(b.Cell); w.Write((byte)b.Stage); w.Write((byte)b.Caste); w.Write(b.Age); w.Write(b.Wet); w.Write(b.Jitter);
        }
        w.Write(Spiders.Count);
        foreach (var s in Spiders)
        {
            w.Write(s.X); w.Write(s.Dir); w.Write(s.Hp); w.Write((byte)s.State); w.Write(s.Timer); w.Write(s.Age);
            w.Write(s.Kills); w.Write(s.PreyId); w.Write(s.Fighting);
        }

        // The message log
        w.Write(Log.Count);
        foreach (var (t, text) in Log) { w.Write(t); w.Write(text); }

        // Version 2: founding, the journal and the year's events
        w.Write((byte)Founding); w.Write(FounderId); w.Write(Milestones); w.Write(RainsWeathered);
        w.Write(_stormAt); w.Write(_windfallAt); w.Write(_stormWarned); w.Write(RainIntensity);
        w.Write(WindfallX); w.Write(WindfallUntil); w.Write(_journalTick);
    }

    /// <summary>Read a game written by Save. Throws InvalidDataException for anything else.</summary>
    public static Sim Load(Stream stream)
    {
        using var r = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        if (r.ReadUInt32() != SaveMagic) throw new InvalidDataException("Not an Undermound save.");
        int version = r.ReadInt32();
        if (version < 1 || version > SaveVersion) throw new InvalidDataException($"Save version {version} is not supported.");
        int width = r.ReadInt32(), height = r.ReadInt32(), seed = r.ReadInt32();
        if (width <= 0 || height <= 0 || width * height > 1 << 22) throw new InvalidDataException("Bad world size.");

        var world = new World(width, height);
        var sim = new Sim(world, seed);
        sim.Time = r.ReadSingle(); sim.Food = r.ReadSingle(); sim.QueenCell = r.ReadInt32(); sim.QueenAlive = r.ReadBoolean();
        string over = r.ReadString();
        sim.GameOver = over.Length == 0 ? null : over;
        sim.SeasonLength = r.ReadSingle(); sim.AutoWeather = r.ReadBoolean();
        sim.Generation = r.ReadInt32(); sim.ColonyName = r.ReadString(); sim.Traits = (Trait)r.ReadUInt32(); sim.LineageId = r.ReadInt32(); sim.TutorialStep = r.ReadInt32();
        sim.Priorities.Dig = r.ReadSingle(); sim.Priorities.Forage = r.ReadSingle();
        sim.Priorities.Nurse = r.ReadSingle(); sim.Priorities.Soldiers = r.ReadSingle();
        sim.Hatched = r.ReadInt32(); sim.WorkersDied = r.ReadInt32(); sim.BroodDrowned = r.ReadInt32();
        sim.CellsDug = r.ReadInt32(); sim.FoodGathered = r.ReadInt32(); sim.QueensFlown = r.ReadInt32();
        sim.PeakColony = r.ReadInt32(); sim.SpidersDrivenOff = r.ReadInt32(); sim.Starved = r.ReadInt32();
        sim._yearStart = ReadReport(r);
        sim.Report = r.ReadBoolean() ? ReadReport(r) : null;

        sim._rng.State = r.ReadUInt64(); sim._nextAntId = r.ReadInt32();
        sim._lastSeason = (Season)r.ReadByte(); sim._lastYear = r.ReadInt32();
        sim._eggTimer = r.ReadSingle(); sim._starveTimer = r.ReadSingle(); sim._queenWet = r.ReadSingle();
        sim._queenCold = r.ReadSingle(); sim._queenTimer = r.ReadSingle(); sim._rescueTimer = r.ReadSingle();
        sim._foodSpawnTimer = r.ReadSingle(); sim._spiderTimer = r.ReadSingle();
        sim._sweepLeft = r.ReadBoolean(); sim._rainWarned = r.ReadBoolean(); sim.FlightUnderway = r.ReadBoolean();
        bool fieldsStale = r.ReadBoolean();
        sim.Raining = r.ReadBoolean(); sim.RainLeft = r.ReadSingle(); sim.NextRainIn = r.ReadSingle();
        sim.Snow = r.ReadSingle(); sim.MeltLeft = r.ReadSingle();

        ReadBytes(r, world.Cells, b => (CellType)b);
        ReadBytes(r, world.Base, b => (CellType)b);
        ReadBytes(r, world.Rooms, b => (Room)b);
        ReadBytes(r, world.DigOrder, b => b != 0);
        ReadBytes(r, world.Avoid, b => b != 0);
        ReadFloats(r, world.DigProgress);
        ReadFloats(r, world.Water);
        ReadFloats(r, world.Scent);
        ReadFloats(r, world.Guide);
        ReadFloats(r, world.Alarm);
        for (int x = 0; x < width; x++) world.Mound[x] = r.ReadInt32();
        int foods = Count(r, 1000);
        for (int k = 0; k < foods; k++)
            world.Food.Add(new FoodSource { X = r.ReadSingle(), Amount = r.ReadInt32(), Max = r.ReadInt32(), Kind = (FoodKind)r.ReadByte() });
        world.MarkAllChanged();

        int ants = Count(r, 1 << 20);
        for (int k = 0; k < ants; k++)
        {
            var a = new Ant(r.ReadInt32(), 0, (Caste)r.ReadByte())
            {
                Cell = r.ReadInt32(), Next = r.ReadInt32(), T = r.ReadSingle(),
                Job = (AntJob)r.ReadByte(), Carrying = (Carry)r.ReadByte(), Dir = r.ReadInt32(),
                Travelled = r.ReadInt32(), TargetX = r.ReadInt32(), Timer = r.ReadSingle(),
                Submerged = r.ReadSingle(), Waited = r.ReadSingle(), Chill = r.ReadSingle(), Hp = r.ReadSingle(),
                Flight = r.ReadSingle(), Grabbed = r.ReadBoolean(), FacingX = r.ReadSingle(), FacingY = r.ReadSingle(),
                Side = r.ReadInt32(),
            };
            if (a.Cell < 0 || a.Cell >= world.Cells.Length || a.Next >= world.Cells.Length)
                throw new InvalidDataException("An ant is outside the world.");
            sim.Ants.Add(a);
        }
        int brood = Count(r, 1 << 20);
        for (int k = 0; k < brood; k++)
            sim.Brood.Add(new Brood
            {
                Cell = r.ReadInt32(), Stage = (BroodStage)r.ReadByte(), Caste = (Caste)r.ReadByte(),
                Age = r.ReadSingle(), Wet = r.ReadSingle(), Jitter = r.ReadSingle(),
            });
        int spiders = Count(r, 100);
        for (int k = 0; k < spiders; k++)
            sim.Spiders.Add(new Spider
            {
                X = r.ReadSingle(), Dir = r.ReadInt32(), Hp = r.ReadSingle(), State = (SpiderState)r.ReadByte(),
                Timer = r.ReadSingle(), Age = r.ReadSingle(), Kills = r.ReadInt32(), PreyId = r.ReadInt32(),
                Fighting = r.ReadBoolean(),
            });
        int logs = Count(r, 1000);
        for (int k = 0; k < logs; k++) sim.Log.Add((r.ReadSingle(), r.ReadString()));
        if (version >= 2)
        {
            sim.Founding = (FoundingStage)r.ReadByte(); sim.FounderId = r.ReadInt32(); sim.Milestones = r.ReadUInt64();
            sim.RainsWeathered = r.ReadInt32();
            sim._stormAt = r.ReadSingle(); sim._windfallAt = r.ReadSingle(); sim._stormWarned = r.ReadBoolean();
            sim.RainIntensity = r.ReadSingle(); sim.WindfallX = r.ReadSingle(); sim.WindfallUntil = r.ReadSingle();
            sim._journalTick = r.ReadInt32();
        }

        // Build the flow fields from the loaded nest. Building them also re-places the queen, so keep
        // her where she was; if the saved game was due a rebuild, the next tick does it as it would have.
        int queen = sim.QueenCell;
        sim.RefreshFields();
        sim.QueenCell = queen;
        if (fieldsStale) sim._fieldOrders = -1;
        return sim;
    }

    public byte[] SaveToBytes()
    {
        using var ms = new MemoryStream();
        Save(ms);
        return ms.ToArray();
    }

    public static Sim LoadFromBytes(byte[] data)
    {
        using var ms = new MemoryStream(data);
        return Load(ms);
    }

    private static int Count(BinaryReader r, int max)
    {
        int n = r.ReadInt32();
        if (n < 0 || n > max) throw new InvalidDataException("Bad count in save.");
        return n;
    }

    private static void WriteReport(BinaryWriter w, YearReport y)
    {
        foreach (int v in new[] { y.Year, y.QueensFlown, y.PeakColony, y.CellsDug, y.FoodGathered, y.AntsLost, y.BroodLost, y.SpidersDrivenOff })
            w.Write(v);
    }

    private static YearReport ReadReport(BinaryReader r) => new()
    {
        Year = r.ReadInt32(), QueensFlown = r.ReadInt32(), PeakColony = r.ReadInt32(), CellsDug = r.ReadInt32(),
        FoodGathered = r.ReadInt32(), AntsLost = r.ReadInt32(), BroodLost = r.ReadInt32(), SpidersDrivenOff = r.ReadInt32(),
    };

    private static void WriteBytes<T>(BinaryWriter w, T[] values, Func<T, byte> f)
    {
        foreach (var v in values) w.Write(f(v));
    }

    private static void ReadBytes<T>(BinaryReader r, T[] values, Func<byte, T> f)
    {
        for (int i = 0; i < values.Length; i++) values[i] = f(r.ReadByte());
    }

    private static void WriteFloats(BinaryWriter w, float[] values)
    {
        foreach (float v in values) w.Write(v);
    }

    private static void ReadFloats(BinaryReader r, float[] values)
    {
        for (int i = 0; i < values.Length; i++) values[i] = r.ReadSingle();
    }
}
