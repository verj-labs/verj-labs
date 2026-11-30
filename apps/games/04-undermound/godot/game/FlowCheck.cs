using System;
using System.Linq;
using Godot;
using Undermound.Core;

namespace Undermound.Game;

/// <summary>
/// Clicks through the real game, across scene reloads, and checks each step: a new colony and its
/// founding queen, the field journal, pause and resume, save, quit to title, continue, the end of a
/// year, following a daughter (who founds her own colony), the tutorial and quick save and load. Uses its own save files. Run with: -- --flow-check
/// Prints FLOW OK and exits 0, or FLOW FAIL with the reason and exits 1.
/// </summary>
public partial class FlowCheck : Node
{
    private static int _stage;
    public static int Stage => _stage;
    private static float _savedTime;
    private static int _savedAnts;

    private readonly Main _main;
    private int _frames;

    public FlowCheck(Main main) => _main = main;

    private Sim Sim => _main.Sim;

    private void Check(bool ok, string what)
    {
        if (ok) return;
        GD.PrintErr($"FLOW FAIL at stage {_stage}: {what}");
        GetTree().Quit(1);
        throw new InvalidOperationException(what);
    }

    private static int _afterQuit = -1;

    public override void _Process(double delta)
    {
        // After the last check, let the scene settle for a moment before quitting: quitting a few
        // frames after a scene change can leave Godot waiting on background work at shutdown.
        if (_afterQuit >= 0)
        {
            if (++_afterQuit == 60) GetTree().Quit(0);
            return;
        }
        // Give each scene a few frames to settle (menus build, views draw).
        if (++_frames != 5) return;
        try { RunStage(); }
        catch (InvalidOperationException) { }
    }

    private void RunStage()
    {
        GD.Print($"flow check: stage {_stage}");
        switch (_stage)
        {
            case 0:
                Check(_main.Hud.ModalOpen && !_main.Started, "the title screen shows first");
                _stage = 1;
                _main.StartNewColony();
                break;
            case 1:
                Check(_main.Started && Sim.Founding == FoundingStage.Landing, $"a new colony starts with the queen landing ({Sim.Founding})");
                Check(_main.Inspector.Picked, "the camera follows the founding queen");
                Check(_main.Lineage.Colonies.Count == 1 && Sim.LineageId == 1, "the colony joins the lineage");
                Check(SaveSlot.Exists, "starting saves the colony");
                _main.FastForward(1);
                // Let her found the colony, then lay out a decent nest as a player would.
                while (Sim.Founding != FoundingStage.None && Sim.Time < 600) Sim.Step();
                Check(Sim.Founding == FoundingStage.None && Sim.QueenAlive, $"the colony is born ({Sim.Time:0}s)");
                Plans.AfterFounding(Sim);
                _main.FastForward(240);
                Check(Journal.Count(Sim) >= 2, $"journal milestones are reached ({Journal.Count(Sim)})");
                _main.OpenJournal();
                Check(_main.Hud.ModalOpen, "J opens the field journal");
                _main.Hud.ModalBack!.Invoke();
                _main.OpenMenu();
                Check(_main.Hud.ModalOpen && _main.Hud.ModalBack != null, "Esc opens the pause menu");
                _main.Hud.ModalBack!.Invoke();
                Check(!_main.Hud.ModalOpen, "Esc again resumes");
                _main.SaveNow();
                _savedTime = Sim.Time;
                _savedAnts = Sim.Ants.Count;
                _stage = 2;
                _main.QuitToTitle();
                break;
            case 2:
                Check(_main.Hud.ModalOpen && !_main.Started, "quitting returns to the title");
                Check(SaveSlot.Exists && SaveSlot.Describe() != null, "the title sees the saved colony");
                _stage = 3;
                _main.ContinueSaved();
                break;
            case 3:
                Check(_main.Started && !_main.Hud.ModalOpen, "Continue goes straight into the game");
                // The game has run a few frames since loading, so allow a moment's difference.
                Check(Sim.Time >= _savedTime && Sim.Time - _savedTime < 2f && Math.Abs(Sim.Ants.Count - _savedAnts) <= 2,
                    $"the loaded colony is the saved one (time {Sim.Time} vs {_savedTime}, ants {Sim.Ants.Count} vs {_savedAnts})");
                Check(Sim.LineageId == 1, "the loaded colony keeps its lineage record");
                _main.FastForward(Sim.YearLength + 5 - Sim.Time);
                Check(Sim.Report != null && Sim.Report.QueensFlown > 0, $"a year passes and queens fly ({Sim.Report?.QueensFlown})");
                _stage = 4;
                _frames = 0;
                break;
            case 4:
                Check(_main.Hud.ModalOpen, "the year report shows");
                var daughters = _main.Lineage.Daughters(Sim.LineageId, Sim.Report!, 1);
                Check(daughters.Count >= 1, "there are daughters to follow");
                _stage = 5;
                _main.FollowDaughter(daughters[0]);
                break;
            case 5:
                Check(_main.Started && Sim.Generation == 2 && Sim.LineageId == 2, $"the daughter's colony starts (generation {Sim.Generation})");
                Check(Sim.Founding == FoundingStage.Landing && Sim.Ants.Count == 1, "the daughter lands and founds her colony");
                Check(_main.Lineage.Colonies.Count == 2 && _main.Lineage.Find(1)!.Fate.Contains("daughter"), "the lineage records both");
                _stage = 6;
                _main.StartTutorial();
                break;
            case 6:
                Check(_main.Tutorial != null && _main.Tutorial.Active && Sim.TutorialStep == 0, "the tutorial starts at step 1");
                Check(Sim.Founding == FoundingStage.Landing, "the tutorial starts with the queen landing");
                Check(_main.Hud.GuideVisible, "the tutorial guide shows");
                _main.Tutorial!.Advance();
                Check(Sim.TutorialStep == 1, "Next moves the tutorial on");
                _main.SaveNow();
                _stage = 7;
                _main.ContinueSaved();
                break;
            case 7:
                Check(Sim.TutorialStep == 1 && _main.Tutorial != null && _main.Tutorial.Active, "a loaded tutorial resumes at the same step");
                Check(Sim.NextRainIn > 10_000, "the tutorial still holds the rain back after loading");
                _main.Tutorial!.Finish();
                Check(Sim.TutorialStep == -1, "skipping ends the tutorial");
                SaveSlot.Delete();
                LineageStore.Delete();
                GD.Print("FLOW OK");
                _afterQuit = 0;
                break;
        }
    }
}
