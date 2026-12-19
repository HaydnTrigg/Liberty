using System;
using Liberty.Client.Interface;

namespace Liberty.Client.Test;

public static class MultiplayerNewCharacterRoute
{
    public static readonly TestRoute Route = new() { Name = "mp-newchar", Start = Start, Update = Update };

    internal const string ShipPagePath = "Interface\\intro\\PAGE_ShipCreate.page";

    internal const ulong ShipPageTime = 250;

    internal const string NewCharacterName = "TestPilotNEWCHAR";

    internal enum Step
    {
        Find,

        List,

        ShipPage,

        ListAgain,

        PilotPage,

        Named,

        ListLast,
    }

    internal static Step s_step;

    internal static ulong s_shipPageOpened;

    internal static void Start()
    {
    }

    internal static void Update()
    {
        switch (s_step)
        {
            case Step.Find:
                if (TestDriver.FindServer())
                {
                    if (!TestDriver.LoginServer())
                    {
                        return;
                    }
                    Intro.ShowCharacters();
                    s_step = Step.List;
                }
                break;

            case Step.List:
                if (Intro.IsCharacterSelectIdle())
                {
                    TestDriver.Report("character list shown");
                    if (Intro.OpenPage(ShipPagePath) is not { } page)
                    {
                        TestDriver.Finish(false, "the ship creation page did not load");
                        return;
                    }
                    if (page.Find("Ship") is not UIShipViewControl || page.Find("CyclePackage") is not UICycle ||
                        page.Find("PackageDesc") is not UIRichTextWindow || page.Find("OK") is not UITextMessageButton)
                    {
                        TestDriver.Finish(false, "the ship creation page's windows were not made");
                        return;
                    }
                    TestDriver.Report("ship creation page shown");
                    s_shipPageOpened = Autopilot.GameNow;
                    s_step = Step.ShipPage;
                }
                break;

            case Step.ShipPage:
                if (Autopilot.GameNow - s_shipPageOpened >= ShipPageTime)
                {
                    Intro.ClosePage();
                    s_step = Step.ListAgain;
                }
                break;

            case Step.ListAgain:
                if (Intro.IsCharacterSelectIdle())
                {
                    Intro.ClickCharacterSelect(CharacterPageButton.New);
                    s_step = Step.PilotPage;
                }
                break;

            case Step.PilotPage:
                if (Intro.GetPilotSelect() is PagePilotSelect pilot)
                {
                    if (!pilot.Controls.CharacterName.Visible || pilot.Controls.SelectShip.Active)
                    {
                        TestDriver.Finish(false, "the new character's page is not waiting for a name");
                        return;
                    }
                    TestDriver.Report("new character page shown");
                    pilot.Controls.CharacterName.ResetText(NewCharacterName);
                    s_step = Step.Named;
                }
                break;

            case Step.Named:
                if (Intro.GetPilotSelect() is PagePilotSelect named && named.Controls.SelectShip.Active)
                {
                    TestDriver.Report("named");
                    Intro.ClickPilotSelect(PilotPageButton.Back);
                    s_step = Step.ListLast;
                }
                break;

            case Step.ListLast:
                if (Intro.IsCharacterSelectIdle())
                {
                    if (LoginManager.Instance.FindCharacter(NewCharacterName) != null)
                    {
                        TestDriver.Finish(false, "Back made a character");
                        return;
                    }
                    TestDriver.Finish(true, null);
                }
                break;
        }
    }
}
