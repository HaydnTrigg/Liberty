using System;
using System.Collections.Generic;
using Liberty.Client.Screens;

namespace Liberty.Client.Test;

public static class MultiplayerRelogRoute
{
    public static readonly TestRoute Route = new() { Name = "mp-relog", Start = Start, Update = Update };

    internal const ulong SettleTime = 2000;

    internal const ulong AnswerTime = 10000;

    public enum Step
    {
        StepJoin,

        StepToBase,

        StepSettle,

        StepBought,

        StepRelogged,
    }

    internal static Step s_step;

    internal static bool s_joining;

    internal static ulong s_stepStart;

    internal static readonly MarketTestPurchase s_purchase = new();

    internal static int s_hadCash;

    internal static BaseId s_hadBase;

    internal static int s_hadCargo;

    internal static void Next(Step next)
    {
        s_step = next;
        s_stepStart = (ulong)Environment.TickCount64;
    }

    internal static int CargoOf(EquipmentItemList equipment, ArchetypeId archetypeId)
    {
        EquipmentItem? cargo = equipment.FindMatchingCargo(archetypeId, 0, 1.0f);
        return cargo != null ? (int)cargo.Count : 0;
    }

    internal static void Relog()
    {
        s_hadCash = Player.Cash;
        s_hadBase = Player.GetBase();
        s_hadCargo = MarketTest.CargoCount(s_purchase.ArchetypeId);

        SessionLeaks.Hold(nameof(RemoteServer.RemoteServerModule), RemoteServer.RemoteServerModule.Current);
        ListServer.Disconnect();
        TestDriver.Report("logged out");
        if (!ListServer.Connect(ClientConfig.Current.IniFile))
        {
            TestDriver.Finish(false, "RemoteServer.dll did not start again");
            return;
        }
        if (LoginManager.Instance.JoinServer(true) != WaitResult.Received)
        {
            TestDriver.Finish(false, "the server was not joined again");
            return;
        }
        TestDriver.Report("joined again");
        LoginManager.Instance.NewPlayer = false;
        if (LoginManager.Instance.Login() != WaitResult.Received)
        {
            TestDriver.Finish(false, "the second login was refused");
            return;
        }
        Next(Step.StepRelogged);
    }

    internal static void CheckListed()
    {
        if (LoginManager.Instance.RequestCharacters() != WaitResult.Received)
        {
            TestDriver.Finish(false, "no character list after the second login");
            return;
        }
        string name = TestDriver.CharacterName(TestDriver.Role);
        if (LoginManager.Instance.FindCharacter(name) is not { } character)
        {
            TestDriver.Finish(false, "the character is not in the list after the second login");
            return;
        }
        if (character.InUse)
        {
            if ((ulong)Environment.TickCount64 - s_stepStart > AnswerTime)
            {
                TestDriver.Finish(false, "the character is still in use after the second login");
            }
            return;
        }
        int listedCash = (int)character.Money;
        int listedCargo = CargoOf(character.Equipment, s_purchase.ArchetypeId);
        TestDriver.Report($"listed again: cash {listedCash}, base 0x{character.Base:x8}, cargo {listedCargo}");
        if (listedCash != s_hadCash || character.Base != s_hadBase || listedCargo != s_hadCargo)
        {
            string why = $"the character did not keep its state: cash {listedCash} (had {s_hadCash}), base 0x{character.Base:x8} (0x{s_hadBase:x8}), cargo {listedCargo} ({s_hadCargo})";
            TestDriver.Finish(false, why);
            return;
        }
        List<string> alive = SessionLeaks.Check(out int count);
        if (alive.Count != 0)
        {
            string shown = string.Join(", ", alive.GetRange(0, Math.Min(alive.Count, 20)));
            TestDriver.Finish(false, $"{alive.Count} objects of the first transport are alive: {shown}");
            return;
        }
        TestDriver.Report($"the {count} objects of the first transport were collected");
        TestDriver.Finish(true, null);
    }

    internal static void Start()
    {
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.StepJoin:
                if (!s_joining && TestDriver.FindServer())
                {
                    s_joining = true;
                    if (TestDriver.JoinServer())
                    {
                        TestDriver.Report("character started");
                        Next(Step.StepToBase);
                    }
                }
                break;
            case Step.StepToBase:
                if (TestDriver.IdleInBase())
                {
                    TestDriver.Report("in the base");
                    Next(Step.StepSettle);
                }
                break;
            case Step.StepSettle:
                if ((ulong)Environment.TickCount64 - s_stepStart > SettleTime && MarketTest.Buy(s_purchase))
                {
                    Next(Step.StepBought);
                }
                break;
            case Step.StepBought:
                if (Player.Cash == s_purchase.CashBefore - s_purchase.Price &&
                    MarketTest.CargoCount(s_purchase.ArchetypeId) == s_purchase.CargoBefore + 1)
                {
                    TestDriver.Report("the server reports the purchase");
                    Relog();
                }
                else if ((ulong)Environment.TickCount64 - s_stepStart > AnswerTime)
                {
                    TestDriver.Finish(false, "the purchase was not reported");
                }
                break;
            case Step.StepRelogged:
                CheckListed();
                break;
        }
    }
}
