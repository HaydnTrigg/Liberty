using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetPlayerInfo : WindowControl
{
    public ButtonControl? CloseButton;
    public TextControl? Title;
    public WireButtonControl?[] Frames = new WireButtonControl?[6];
    public TextControl?[] Names = new TextControl?[6];
    public StaticControl?[] UnfriendlyBars = new StaticControl?[6];
    public StaticControl?[] FriendlyBars = new StaticControl?[6];
    public UIScroll? ScrollBar;
    public TextControl?[] StatisticValues = new TextControl?[13];
    public TextControl?[] StatisticHeadings = new TextControl?[13];
    public RichTextWindow? Infocard;
    public WireButtonControl? CloseInfocardButton;
    public TextControl? CloseInfocardText;
    internal List<PlayerInfoFaction> _factions = [];
    public int FactionCount;
    public int FirstShownFaction;
    public float StatisticsRequestTimer;

    public NeuroNetPlayerInfo()
    {
        FirstShownFaction = 0;
        uint libertyPolice = Reputation.GetId("li_p_grp");
        Player.SetVisitedState(libertyPolice, VisitFlags.Seen | VisitFlags.Faction, true);
        s_openWindow = this;
    }

    protected override void Destruct()
    {
        s_openWindow = null;
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        string name;

        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);
        CloseButton = CreateButtonControl("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.405f, 0.239f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);
        CreateText("PlayerInfoMainTitle", "PageHeader", new Vector(-0.418f, 0.257f, 0.0f), null, 0.839f, 0.03f, (int)IdsPlayerInfoTitle, TextBox.AlignCenter, 0, true);
        CreateText("PlayerInfoTitle", "SubHeader", new Vector(-0.405f, 0.21f, 0.0f), null, 0.35f, 0.03f, (int)IdsFactionsTitle, TextBox.AlignCenter, 0, true);
        Title = CreateText("PlayerStatsTitle", "SubHeader", new Vector(0.009f, 0.21f, 0.0f), null, 0.355f, 0.03f, (int)IdsStatisticsTitle, TextBox.AlignCenter, 0, true);
        Infocard = CreateRichText("FactionInfoCard", 0.384f, 0.34f, new Vector(0.01f, 0.172f, 0.0f), true);
        Infocard!.Visible = false;
        CloseInfocardButton = CreateButton("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.2f, -0.21f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, (int)IdsCloseInfocardToolTip, 0, 0);
        CloseInfocardText = CreateText("NavMapCloseInfocardText", "ButtonText", new Vector(0.07f, -0.19f, 0.0f), null,
            0.262f, 0.03f, (int)IdsCloseInfocard, TextBox.AlignCenter, 0, true);
        CloseInfocardButton!.Hide();
        CloseInfocardText!.Hide();

        Rgba barColor = InterfaceColors.LightBlueAlpha;
        barColor.A = (byte)(barColor.A / 3);
        for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
        {
            float rowOffset = -0.01f - rowIndex * 0.068f;
            name = $"PlayerInfoFactionFrame{rowIndex}";
            Frames[rowIndex] = CreateButton(name, "ui_item_select", new Vector(-0.231f, 0.149f + rowOffset, 0.0f),
                new Vector(0.173f, 0.034f, 0.0f), false, 0, 0, 0);
            name = $"PlayerInfoFactionName{rowIndex}";
            Names[rowIndex] = CreateText(name, "ItemName", new Vector(-0.22500001f, 0.16f + rowOffset, 0.0f), null, 0.358f, 0.04f, 0, TextBox.AlignCenter, 0, false);

            float barY = 0.134f + rowOffset;
            name = $"PlayerInfoUnfriendlyBar{rowIndex}";
            UnfriendlyBars[rowIndex] = CreateStatic(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandienthate.3db",
                new Vector(-0.292f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false, false,
                0);
            UnfriendlyBars[rowIndex]!.SetColors(barColor, barColor);
            name = $"PlayerInfofriendlyBar{rowIndex}";
            FriendlyBars[rowIndex] = CreateStatic(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandientlove.3db",
                new Vector(-0.17040001f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false,
                false, 0);
            FriendlyBars[rowIndex]!.SetColors(barColor, barColor);
        }

        ScrollBar = CreateScroll("PlayerInfoScroll", new Vector(-0.045f, 0.176f, 0.0f), 0.019f, 0.412f, 0, 5, 6, false);

        int line = 0;
        float usedHeight = 0.0f;
        for (int headingIndex = 0; headingIndex < s_statisticHeadingIds.Length; headingIndex++)
        {
            if (s_statisticHeadingIds[headingIndex] == HeadingGap)
            {
                usedHeight += 0.015f;
                continue;
            }

            float top = 0.19f - usedHeight - 0.03f;
            name = $"PlayerInfoHeading{line}";
            TextControl? heading = CreateText(name, "ItemName", new Vector(0.19f, top, 0.0f), null, 0.358f, 0.04f, (int)s_statisticHeadingIds[headingIndex], TextBox.AlignNear, 0, false);
            StatisticHeadings[line] = heading;
            name = $"PlayerInfoStat{line}";
            StatisticValues[line] = CreateText(name, "ItemName", new Vector(0.38f, top, 0.0f), null, 0.188f, 0.04f, 0,
                TextBox.AlignNear, 0, false);
            if (!GameMode.IsSinglePlayer() && (line == StatisticWorth || line == StatisticMoneyToNextRank))
            {
                heading!.Hide();
                StatisticValues[line]!.Hide();
            }
            else
            {
                usedHeight += 0.03f;
            }
            line++;
        }

        FactionCount = 0;
        ScrollBar!.SetScrollRange(0, -1);
        SetOffset(new Vector(0.0f, 0.0f, 0.0f));
        MoveTo(Transform.Translation);
        StatisticsRequestTimer = 1.0f;
        return base.Setup(parent, argument);
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            WindowManager.SetParent(this, null);
            WindowManager.Destroy(this);
            return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == ScrollBar)
                {
                    FirstShownFaction = value;
                    return true;
                }
                break;

            case ControlNotification.Clicked:
                if (sender == CloseButton)
                {
                    NeuroNet.CloseWindow();
                    return true;
                }
                if (sender == CloseInfocardButton)
                {
                    Infocard!.Visible = false;
                    CloseInfocardButton!.Hide();
                    CloseInfocardText!.Hide();
                    for (int lineIndex = 0; lineIndex < StatisticLines; lineIndex++)
                    {
                        if (GameMode.IsSinglePlayer() || (lineIndex != StatisticWorth && lineIndex != StatisticMoneyToNextRank))
                        {
                            StatisticValues[lineIndex]!.Show();
                            StatisticHeadings[lineIndex]!.Show();
                        }
                    }
                    Title!.ReplaceTextIds(IdsStatisticsTitle);
                    return true;
                }
                for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
                {
                    if (sender == Frames[rowIndex])
                    {
                        ShowInfocard(FirstShownFaction + rowIndex);
                        return true;
                    }
                }
                break;
        }
        return false;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Hud))
        {
            return;
        }

        uint affiliation = GetAffiliation();
        for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
        {
            if (FirstShownFaction + rowIndex >= FactionCount)
            {
                Names[rowIndex]!.Hide();
                Frames[rowIndex]!.Hide();
                UnfriendlyBars[rowIndex]!.Hide();
                FriendlyBars[rowIndex]!.Hide();
                continue;
            }

            Names[rowIndex]!.Show();
            Frames[rowIndex]!.Show();
            UnfriendlyBars[rowIndex]!.Show();
            FriendlyBars[rowIndex]!.Show();
            PlayerInfoFaction faction = _factions[FirstShownFaction + rowIndex];
            Names[rowIndex]!.ReplaceTextIds(Reputation.GetName(faction.Faction));
            Rgba color = NeuroNet.GetReputationColor(faction.Reputation);
            if (affiliation == faction.Faction)
            {
                color = InterfaceColors.Blink(color);
            }
            Names[rowIndex]!.SetCustomColor(color, true);

            int level = NeuroNet.GetReputationLevel(faction.Reputation);
            uint toolTipId = IdsNeutral;
            if (level == 4)
            {
                toolTipId = IdsFriendly;
            }
            else if (level == 0)
            {
                toolTipId = IdsHostile;
            }
            Frames[rowIndex]!.SetToolTip((int)toolTipId);
        }

        WireControls.ShareSides(Frames, FactionRows);
        base.Draw();

        for (int rowIndex = 0; rowIndex < FactionRows && FirstShownFaction + rowIndex < FactionCount; rowIndex++)
        {
            PlayerInfoFaction faction = _factions[FirstShownFaction + rowIndex];
            if (faction.Reputation < 0.0f)
            {
                StaticControl bar = UnfriendlyBars[rowIndex]!;
                float edge = bar.Size.X - (bar.Size.X + bar.Size.X) * -faction.Reputation;
                DimBar(bar, edge, -bar.Size.X);
            }
            else
            {
                StaticControl bar = FriendlyBars[rowIndex]!;
                float edge = bar.Size.X - (bar.Size.X + bar.Size.X) * faction.Reputation;
                DimBar(bar, -edge, bar.Size.X);
            }
        }

        StatisticsRequestTimer += (float)FrameTiming.GetDelta();
        if (StatisticsRequestTimer > 1.0f)
        {
            StatisticsRequestTimer -= 1.0f;
            ClientMain.Server!.RequestPlayerStats(Player.ClientId);
        }
    }

    public void SortFactions()
    {
        uint affiliation = GetAffiliation();
        _factions = [.. _factions.OrderBy(faction => faction.Faction == affiliation ? faction.Reputation + 10.0f : faction.Reputation)];
    }

    public void SetStatistics(PlayerStats statistics)
    {
        SetNumber(StatisticValues[StatisticSystemsVisited], statistics.SystemsVisited);
        SetNumber(StatisticValues[StatisticBasesVisited], statistics.BasesVisited);
        SetNumber(StatisticValues[StatisticHolesVisited], statistics.HolesVisited);
        int secondsPlayed = FloatToInt(statistics.TimePlayed);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize,
            $"{(secondsPlayed / 60 / 60):D2}:{(secondsPlayed / 60 % 60):D2}:{(secondsPlayed % 60):D2}");
        StatisticValues[StatisticTime]!.ReplaceText(NeuroNet.Text());

        int others = 0;
        int freighters = 0;
        int transports = 0;
        int capitals = 0;
        foreach (ShipTypeKills kill in statistics.Kills)
        {
            Archetype.Ship? ship = Archetype.GetShip(kill.ShipArchetype);
            if (ship == null)
            {
                continue;
            }
            if ((ship.Type & ObjectType.Freighter) != 0)
            {
                freighters += kill.Count;
            }
            else if ((ship.Type & ObjectType.Transport) != 0)
            {
                transports += kill.Count;
            }
            else if ((ship.Type & (ObjectType.Cruiser | ObjectType.Capital)) != 0)
            {
                capitals += kill.Count;
            }
            else
            {
                others += kill.Count;
            }
        }
        SetNumber(StatisticValues[StatisticKilledOthers], others);
        SetNumber(StatisticValues[StatisticKilledFreighters], freighters);
        SetNumber(StatisticValues[StatisticKilledTransports], transports);
        SetNumber(StatisticValues[StatisticKilledCapitals], capitals);
        SetNumber(StatisticValues[StatisticKills], capitals + transports + freighters + others);
        SetNumber(StatisticValues[StatisticMissionsCompleted], statistics.MissionsCompleted);
        SetNumber(StatisticValues[StatisticRank], statistics.Rank);
        string text = NeuroNet.Text() ?? "";
        NeuroNetInventory.FormatNumber(ref text, statistics.Worth, -1);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, text);
        StatisticValues[StatisticWorth]!.ReplaceText(NeuroNet.Text());
        if (statistics.MoneyToNextRank == 0x7FFFFFFF)
        {
            ResourceStrings.Load(IdsUnlimited, ref text, NeuroNet.BufferSize);
        }
        else if (statistics.MoneyToNextRank > 0)
        {
            NeuroNetInventory.FormatNumber(ref text, statistics.MoneyToNextRank, -1);
        }
        else
        {
            ResourceStrings.Load(IdsNone, ref text, NeuroNet.BufferSize);
        }
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, text);
        StatisticValues[StatisticMoneyToNextRank]!.ReplaceText(NeuroNet.Text());

        _factions.Clear();
        FactionCount = 0;
        foreach (ReputationRelation feeling in statistics.Feelings)
        {
            VisitFlags state = VisitFlags.None;
            if (Player.GetVisitedState(feeling.Group, ref state) && (state & VisitFlags.Seen) != 0 &&
                !Reputation.IsStoryFaction(feeling.Group))
            {
                _factions.Add(new PlayerInfoFaction { Faction = feeling.Group, Reputation = feeling.Feeling });
                FactionCount++;
            }
        }
        SortFactions();
        ScrollBar!.SetScrollRange(0, FactionCount - 1);
    }

    public void ShowInfocard(int index)
    {
        if (_factions.Count == 0)
        {
            return;
        }
        PlayerInfoFaction faction = _factions[index];
        uint infocardId = Reputation.GetInfoCard(faction.Faction);
        if (infocardId == 0)
        {
            return;
        }

        Title!.ReplaceTextIds(Reputation.GetName(faction.Faction));
        for (int lineIndex = 0; lineIndex < StatisticLines; lineIndex++)
        {
            StatisticValues[lineIndex]!.Hide();
            StatisticHeadings[lineIndex]!.Hide();
        }
        Infocard!.Visible = true;
        CloseInfocardButton!.Show();
        CloseInfocardText!.Show();

        RenderDisplayList list = new RenderDisplayList();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.ReadInfocard(infocardId, list);
        Infocard.Clear();
        Infocard.Append(list);
        Infocard.SetScroll(0, 0);
        list.Delete();
    }

    public static void ReceiveStatistics(PlayerStats statistics)
    {
        if (s_openWindow != null)
        {
            s_openWindow.SetStatistics(statistics);
        }
        else
        {
            NeuroNetInventory.SetDealerReputation(statistics.Feelings);
        }
    }

    public const int StatisticRank = 0;
    public const int StatisticWorth = 1;
    public const int StatisticMoneyToNextRank = 2;
    public const int StatisticMissionsCompleted = 3;
    public const int StatisticSystemsVisited = 6;
    public const int StatisticBasesVisited = 7;
    public const int StatisticHolesVisited = 8;
    public const int StatisticKills = 4;
    public const int StatisticTime = 5;
    public const int StatisticKilledOthers = 9;
    public const int StatisticKilledFreighters = 10;
    public const int StatisticKilledTransports = 11;
    public const int StatisticKilledCapitals = 12;
    internal static NeuroNetPlayerInfo? s_openWindow;
    internal const int FactionRows = 6;
    internal const int StatisticLines = 13;
    internal const uint IdsPlayerInfoTitle = 0x3A3;
    internal const uint IdsFactionsTitle = 0x632;
    internal const uint IdsStatisticsTitle = 0x640;
    internal const uint IdsCloseInfocardToolTip = 0x32B;
    internal const uint IdsCloseInfocard = 0x3A1;
    internal const uint IdsFriendly = 0x634;
    internal const uint IdsNeutral = 0x635;
    internal const uint IdsHostile = 0x636;
    internal const uint IdsUnlimited = 0x3E4;
    internal const uint IdsNone = 0x620;
    internal const uint HeadingGap = 1;
    internal static readonly uint[] s_statisticHeadingIds =
    {
        0x61D, 0x61E, 0x61F, HeadingGap, 0x64B, 0x641, 0x646, 0x647, 0x648, 0x649, HeadingGap, 0x64A, 0x64C, 0x64D, 0x64E
    };

    public class PlayerInfoFaction
    {
        public uint Faction;
        public float Reputation;
    }

    internal static uint GetAffiliation()
    {
        uint affiliation = ~0u;
        if (!GameMode.IsSinglePlayer())
        {
            int reputationId = Player.GetReputation();
            Reputation.Vibe.GetAffiliation(reputationId, ref affiliation, false);
        }
        return affiliation;
    }

    internal static void DimBar(StaticControl? bar, float edge, float end)
    {
        Vector size = bar!.Size;
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);

        Liberty.Engine.Mathematics.Transform world = new Liberty.Engine.Mathematics.Transform(bar.Transform.Orientation, bar.Transform.Translation + bar.Offset);
        OpenGl.WorldTransform(null, world);
        OpenGl.Disable(OpenGl.Texture2D);
        OpenGl.Enable(OpenGl.Blend);
        OpenGl.BlendFunction(OpenGl.One, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        OpenGl.Color4ub(0, 0, 0, 10);
        OpenGl.Begin(OpenGl.Quads);
        OpenGl.Vertex3f(edge, size.Y, 0.001f);
        OpenGl.Vertex3f(edge, -size.Y, 0.001f);
        OpenGl.Vertex3f(end, -size.Y, 0.001f);
        OpenGl.Vertex3f(end, size.Y, 0.001f);
        OpenGl.End();

        RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        RenderHost.Renderer.RenderInstance(WindowManager.Camera, bar.Object.GetInstance(), 1.0f, 0, null, null);
    }

    internal static void SetNumber(TextControl? control, int value)
    {
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, $"{value}");
        control!.ReplaceText(NeuroNet.Text());
    }
}
