using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Content;
using Liberty.Game.Server;

namespace Liberty.Client.Test;

public static class SinglePlayerSessionsRoute
{
    public static readonly TestRoute Route = new() { Name = "sp-sessions", Start = Start, Update = Update };

    public enum Step
    {
        StepFirstBase,

        StepSecondMenu,

        StepNewGame,

        StepThirdMenu,

        StepFly,
    }

    internal static readonly string[] s_uncompared = ["game.time = ", ".placements = "];

    internal static string Compared(string line)
    {
        foreach (string key in s_uncompared)
        {
            int keyIndex = line.IndexOf(key, StringComparison.Ordinal);
            if (keyIndex >= 0)
            {
                return line[..(keyIndex + key.Length)];
            }
        }
        return line;
    }

    internal static Step s_step;

    internal static int s_sessionNumber;

    internal static void HoldModulesWeakly()
    {
        SessionLeaks.Hold(nameof(ServerModule), ServerModule.Current);
        SessionLeaks.Hold(nameof(ContentModule), ContentModule.Current);
        SessionLeaks.Hold(nameof(RpcLocal.RpcLocalModule), RpcLocal.RpcLocalModule.Current);
    }

    internal static bool CheckLeaks()
    {
        List<string> alive = SessionLeaks.Check(out int count);
        if (alive.Count != 0)
        {
            string shown = string.Join(", ", alive.GetRange(0, Math.Min(alive.Count, 20)));
            TestDriver.Finish(false, $"session {s_sessionNumber}: {alive.Count} objects alive from the session before: {shown}");
            return false;
        }
        TestDriver.Report($"session {s_sessionNumber}: the {count} objects of the session before were collected");
        return true;
    }

    internal static bool CensusSession()
    {
        s_sessionNumber++;
        string? folder = Environment.GetEnvironmentVariable("LIBERTY_USER_DATA");
        if (string.IsNullOrEmpty(folder))
        {
            TestDriver.Finish(false, "LIBERTY_USER_DATA is not set");
            return false;
        }
        string path = CensusPath(folder, s_sessionNumber);
        if (!ServerCensus.WriteCensus(path, withCommon: false))
        {
            TestDriver.Finish(false, $"the census of session {s_sessionNumber} was not written");
            return false;
        }
        if (s_sessionNumber == 1)
        {
            TestDriver.Report("session 1: census written");
            return true;
        }
        if (!CheckLeaks())
        {
            return false;
        }

        string[] first = File.ReadAllLines(CensusPath(folder, 1));
        string[] lines = File.ReadAllLines(path);
        for (int lineIndex = 0; lineIndex < first.Length || lineIndex < lines.Length; lineIndex++)
        {
            string expected = lineIndex < first.Length ? first[lineIndex] : "(end)";
            string actual = lineIndex < lines.Length ? lines[lineIndex] : "(end)";
            if (Compared(expected) != Compared(actual))
            {
                TestDriver.Finish(false, $"the census of session {s_sessionNumber} differs from session 1's at line {lineIndex + 1}: '{actual}', was '{expected}'");
                return false;
            }
        }
        TestDriver.Report($"session {s_sessionNumber}: census as session 1's ({lines.Length} lines)");
        return true;
    }

    internal static string CensusPath(string folder, int number) => Path.Combine(folder, $"session-{number}.census.txt");

    internal static void QuitToMenu(Step next)
    {
        TestDriver.Report($"session {s_sessionNumber}: quit to the main menu");
        HoldModulesWeakly();
        KeyMap.SendEvent(UserCommand.ExitGame, false);
        s_step = next;
    }

    internal static void Start()
    {
        if (CensusSession() && TestDriver.LoadSave())
        {
            TestDriver.Report("session 1: save loaded");
        }
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepFirstBase:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Report("session 1: in the base");
                    QuitToMenu(Step.StepSecondMenu);
                }
                break;
            case Step.StepSecondMenu:
                if (TestDriver.ReachIdleMenu() && CensusSession())
                {
                    Intro.ChooseMenuButton(IntroState.NewGame);
                    TestDriver.Report("session 2: new game");
                    s_step = Step.StepNewGame;
                }
                break;
            case Step.StepNewGame:
                if (ClientMain.CurrentEnvironment == Space.GetEnvironment() && !Space.IsLoading() && Space.GetPlayer() != null)
                {
                    TestDriver.Report("session 2: in space");
                    QuitToMenu(Step.StepThirdMenu);
                }
                break;
            case Step.StepThirdMenu:
                if (TestDriver.ReachIdleMenu() && CensusSession() && TestDriver.LoadSave())
                {
                    TestDriver.Report("session 3: save loaded");
                    s_step = Step.StepFly;
                }
                break;
            case Step.StepFly:
                if (TestDriver.LaunchAndFly())
                {
                    TestDriver.Finish(true, null);
                }
                break;
        }
    }
}
