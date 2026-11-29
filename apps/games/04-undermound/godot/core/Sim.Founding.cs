using System;

namespace Undermound.Core;

/// <summary>
/// Founding a colony, as real black garden ants do: after her wedding flight a young queen lands,
/// breaks off her wings, digs a small chamber, seals herself in and raises her first workers on
/// the reserves in her own body. When the first worker hatches the colony is born and she settles
/// as the colony's queen. Every new colony (and every daughter the player follows) starts this way.
/// </summary>
public sealed partial class Sim
{
    public FoundingStage Founding;
    /// <summary>The founding queen while she is still an ant that walks and digs (-1 otherwise).</summary>
    public int FounderId = -1;

    public bool IsFounder(Ant a) => a.Id == FounderId && Founding != FoundingStage.None;

    /// <summary>A new colony that begins with the founding queen landing in an untouched garden.</summary>
    public static Sim CreateFounding(int seed, float seasonLength = SimConfig.SeasonSeconds)
    {
        var w = new World(SimConfig.Width, SimConfig.Height);
        w.Generate(seed);
        int ex = SimConfig.Width / 2;
        // No rock where she lands: she could not dig through it.
        for (int y = 1; y <= 13; y++)
        for (int x = ex - 4; x <= ex + 3; x++)
        {
            int i = w.Index(x, y);
            if (w.Cells[i] == CellType.Rock) w.Cells[i] = w.Base[i] = y < 9 ? CellType.Topsoil : CellType.Clay;
        }
        w.MarkAllChanged();
        var sim = new Sim(w, seed) { Food = SimConfig.FoundingReserve, SeasonLength = seasonLength };
        AddStartingFood(sim);
        Plans.FoundingChamber(sim);
        var q = sim.SpawnAnt(w.Index(ex + 2, 0), Caste.Alate);
        q.Job = AntJob.Landing;
        q.Flight = SimConfig.LandingSeconds;
        q.Side = -1;
        sim.FounderId = q.Id;
        sim.Founding = FoundingStage.Landing;
        sim.QueenCell = q.Cell;
        sim.NextRainIn = SimConfig.FoundingRainDelay;
        sim._spiderTimer = SimConfig.FoundingSpiderDelay;
        sim.RefreshFields();
        sim.PeakColony = 1;
        return sim;
    }

    private static void AddStartingFood(Sim sim)
    {
        int ex = SimConfig.Width / 2;
        sim.World.Food.Add(new FoodSource { X = ex - 17, Amount = 45, Max = 45, Kind = FoodKind.Berry });
        sim.World.Food.Add(new FoodSource { X = ex + 22, Amount = 35, Max = 35, Kind = FoodKind.Crumb });
        sim.World.Food.Add(new FoodSource { X = ex - 55, Amount = 35, Max = 35, Kind = FoodKind.Seeds });
    }

    private void UpdateFounding()
    {
        if (Founding == FoundingStage.None) return;
        var f = FindAnt(FounderId);
        if (f == null || f.Dead)
        {
            QueenAlive = false;
            Founding = FoundingStage.None;
            Say("The founding queen died before her colony was born.");
            return;
        }
        QueenCell = f.Cell;
        if (Founding == FoundingStage.Digging)
        {
            bool ready = World.CountRoomCells(Room.Nursery) >= SimConfig.FoundingChamberCells;
            // If the player changed the plan and left her no chamber, she makes one at the bottom of
            // what she has dug.
            if (!ready && ToDig.SourceCount == 0 && CellsDug >= 6 && f.Carrying == Carry.None)
            {
                int deepest = DeepestDry(null);
                if (deepest >= 0 && World.Y(deepest) >= 3) MarkChamberAround(deepest);
                ready = World.CountRoomCells(Room.Nursery) > 0;
            }
            if (ready)
            {
                Founding = FoundingStage.Sealed;
                Say("She seals herself into her chamber and lays her first eggs.");
            }
        }
        else if (Founding == FoundingStage.Sealed && Hatched > 0)
        {
            Founding = FoundingStage.None;
            FounderId = -1;
            QueenCell = f.Cell;
            f.Dead = true;   // she is the colony's queen now, drawn and simulated as the queen
            Say("Your first workers have hatched. The colony is born!");
        }
    }

    private void Land(Ant a)
    {
        a.Flight = 0;
        a.Caste = Caste.Worker;
        a.Job = AntJob.Idle;
        Founding = FoundingStage.Digging;
        Say("She lands and breaks off her wings. Now she must dig her chamber alone.");
    }

    private void ChooseFounderJob(Ant a)
    {
        if (Founding == FoundingStage.Digging && ToDig.SourceCount > 0 && ToDig.Reachable(a.Cell))
        {
            a.Job = AntJob.ToDig;
            return;
        }
        a.Job = AntJob.Resting;
        a.Timer = 2f;
    }

    private void MarkChamberAround(int cell)
    {
        int cx = World.X(cell), cy = World.Y(cell);
        for (int dy = -2; dy <= 2; dy++)
        for (int dx = -3; dx <= 3; dx++)
        {
            int x = cx + dx, y = cy + dy;
            if (y < 2 || !World.InBounds(x, y)) continue;
            int i = World.Index(x, y);
            if (World.Cells[i] == CellType.Tunnel) World.SetRoom(i, Room.Nursery);
        }
    }
}
