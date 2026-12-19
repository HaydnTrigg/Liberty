using System;
using System.Collections.Generic;
using Liberty.Client.Screens;
using static Liberty.Client.Test.Autopilot;
using static Liberty.Client.Test.RouteSteps;

namespace Liberty.Client.Test;

public static class SinglePlayerSaveRoute
{
    public static readonly TestRoute Route = Route("sp-save", Run);

    internal const ulong SettleTime = 500;

    internal const ulong AnswerTime = 10000;

    internal const string SaveDescription = "LibertyRouteSave";

    internal static CharacterId SaveGame()
    {
        CharacterId id = new();
        id.Invalidate();
        ClientMain.Server.SaveGame(id, SaveDescription, Player.ClientId);
        if (LoginManager.Instance.RequestCharacters() != WaitResult.Received)
        {
            TestDriver.Finish(false, "no save list after saving");
            return id;
        }
        for (int characterIndex = 0; characterIndex < LoginManager.Instance.GetCharacterCount(); characterIndex++)
        {
            CharacterSet.CharacterInfo character = Require(LoginManager.Instance.GetCharacter(characterIndex));
            if (character.Description == SaveDescription)
            {
                return character.Id;
            }
        }
        TestDriver.Finish(false, "the new save game is not in the save list");
        return id;
    }

    private static IEnumerable<Func<bool>> Run()
    {
        if (!TestDriver.LoadSave())
        {
            yield break;
        }
        TestDriver.Report("save loaded");
        yield return TestDriver.IdleInBase;
        TestDriver.Report("in the base");
        MarketTestPurchase purchase = new();
        Func<bool> settled = Wait(SettleTime);
        yield return () => settled() && MarketTest.Buy(purchase);
        yield return Until(() => MultiplayerTradeRoute.Holds(purchase, purchase.CashBefore - purchase.Price, purchase.CargoBefore + 1), AnswerTime,
            "the purchase was not reported");
        int savedCash = Player.Cash;
        int savedCargo = MarketTest.CargoCount(purchase.ArchetypeId);
        BaseId savedBase = Player.GetBase();
        CharacterId savedGame = SaveGame();
        if (!savedGame.IsValid())
        {
            yield break;
        }
        TestDriver.Report($"saved: cash {savedCash}, cargo {savedCargo}");
        yield return () => MarketTest.Sell(purchase);
        yield return Until(() => MultiplayerTradeRoute.Holds(purchase, purchase.CashBefore, purchase.CargoBefore), AnswerTime, "the sale was not reported");
        TestDriver.Report($"sold: cash {Player.Cash}; loading the save");
        ClientMain.SetCharacter(savedGame, false);
        yield return Until(() => TestDriver.IdleInBase() && MultiplayerTradeRoute.Holds(purchase, savedCash, savedCargo) && Player.GetBase() == savedBase, AnswerTime,
            () => $"the save game did not load its state: cash {Player.Cash} (saved {savedCash}), cargo {MarketTest.CargoCount(purchase.ArchetypeId)} ({savedCargo}), base 0x{Player.GetBase():x8} (0x{savedBase:x8})");
        TestDriver.Report($"loaded: cash {savedCash}, cargo {savedCargo}, base 0x{savedBase:x8}");
        yield return TestDriver.LaunchAndFly;
        TestDriver.Finish(true, null);
    }
}
