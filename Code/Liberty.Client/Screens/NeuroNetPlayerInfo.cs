using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class NeuroNetPlayerInfo : WindowControl
{
    internal List<PlayerInfoFaction> _factions = [];
    public int FactionCount;
    public int FirstShownFaction;
    public float StatisticsRequestTimer;

    public NeuroNetPlayerInfo()
    {
        FirstShownFaction = 0;
        ReputationGroupId libertyPolice = Reputation.GetId("li_p_grp");
        Player.SetVisitedState(libertyPolice.Value, VisitState.Seen | VisitState.Faction, true);
        s_openWindow = this;
    }

    protected override void Destruct()
    {
        s_openWindow = null;
        base.Destruct();
    }

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The player information window has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);
        Controls = new ControlSet(this);
        FactionCount = 0;
        Controls.ScrollBar.SetScrollRange(0, -1);
        SetOffset(new Vector(0.0f, 0.0f, 0.0f));
        MoveTo(Transform.Translation);
        StatisticsRequestTimer = 1.0f;
        return base.Setup(parent, setup);
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Hide)
        {
            WindowManager.SetParent(this, null);
            WindowManager.Destroy(this);
            return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == Controls.ScrollBar)
                {
                    FirstShownFaction = value;
                    return true;
                }
                break;

            case ControlNotification.Clicked:
                if (sender == Controls.CloseButton)
                {
                    NeuroNet.CloseWindow();
                    return true;
                }
                if (sender == Controls.CloseInfocardButton)
                {
                    Controls.Infocard.Visible = false;
                    Controls.CloseInfocardButton.Hide();
                    Controls.CloseInfocardText.Hide();
                    for (int lineIndex = 0; lineIndex < StatisticLines; lineIndex++)
                    {
                        if (GameMode.IsSinglePlayer() || (lineIndex != StatisticWorth && lineIndex != StatisticMoneyToNextRank))
                        {
                            Controls.StatisticValues[lineIndex].Show();
                            Controls.StatisticHeadings[lineIndex].Show();
                        }
                    }
                    Controls.Title.ReplaceTextIds(IdsStatisticsTitle);
                    return true;
                }
                for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
                {
                    if (sender == Controls.Frames[rowIndex])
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

        ReputationGroupId affiliation = GetAffiliation();
        for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
        {
            if (FirstShownFaction + rowIndex >= FactionCount)
            {
                Controls.Names[rowIndex].Hide();
                Controls.Frames[rowIndex].Hide();
                Controls.UnfriendlyBars[rowIndex].Hide();
                Controls.FriendlyBars[rowIndex].Hide();
                continue;
            }

            Controls.Names[rowIndex].Show();
            Controls.Frames[rowIndex].Show();
            Controls.UnfriendlyBars[rowIndex].Show();
            Controls.FriendlyBars[rowIndex].Show();
            PlayerInfoFaction faction = _factions[FirstShownFaction + rowIndex];
            Controls.Names[rowIndex].ReplaceTextIds(Reputation.GetName(faction.Faction));
            Rgba color = NeuroNet.GetReputationColor(faction.Reputation);
            if (affiliation == faction.Faction)
            {
                color = InterfaceColors.Blink(color);
            }
            Controls.Names[rowIndex].SetCustomColor(color, true);

            ReputationLevel level = NeuroNet.GetReputationLevel(faction.Reputation);
            StringId toolTipId = IdsNeutral;
            if (level == ReputationLevel.Ally)
            {
                toolTipId = IdsFriendly;
            }
            else if (level == ReputationLevel.Hostile)
            {
                toolTipId = IdsHostile;
            }
            Controls.Frames[rowIndex].SetToolTip(toolTipId);
        }

        WireControls.ShareSides(Controls.Frames, FactionRows);
        base.Draw();

        for (int rowIndex = 0; rowIndex < FactionRows && FirstShownFaction + rowIndex < FactionCount; rowIndex++)
        {
            PlayerInfoFaction faction = _factions[FirstShownFaction + rowIndex];
            if (faction.Reputation < 0.0f)
            {
                StaticControl bar = Controls.UnfriendlyBars[rowIndex];
                float edge = bar.Size.X - (bar.Size.X + bar.Size.X) * -faction.Reputation;
                DimBar(bar, edge, -bar.Size.X);
            }
            else
            {
                StaticControl bar = Controls.FriendlyBars[rowIndex];
                float edge = bar.Size.X - (bar.Size.X + bar.Size.X) * faction.Reputation;
                DimBar(bar, -edge, bar.Size.X);
            }
        }

        StatisticsRequestTimer += (float)FrameTiming.GetDelta();
        if (StatisticsRequestTimer > 1.0f)
        {
            StatisticsRequestTimer -= 1.0f;
            ClientMain.Server.RequestPlayerStats(Player.ClientId);
        }
    }

    public void SortFactions()
    {
        ReputationGroupId affiliation = GetAffiliation();
        _factions = [.. _factions.OrderBy(faction => faction.Faction == affiliation ? faction.Reputation + 10.0f : faction.Reputation)];
    }

    public void SetStatistics(PlayerStats statistics)
    {
        SetNumber(Controls.StatisticValues[StatisticSystemsVisited], statistics.SystemsVisited);
        SetNumber(Controls.StatisticValues[StatisticBasesVisited], statistics.BasesVisited);
        SetNumber(Controls.StatisticValues[StatisticHolesVisited], statistics.HolesVisited);
        int secondsPlayed = FloatToInt(statistics.TimePlayed);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize,
            $"{(secondsPlayed / 60 / 60):D2}:{(secondsPlayed / 60 % 60):D2}:{(secondsPlayed % 60):D2}");
        Controls.StatisticValues[StatisticTime].ReplaceText(NeuroNet.Text());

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
            if (ship.Type == ObjectType.Freighter)
            {
                freighters += kill.Count;
            }
            else if (ship.Type == ObjectType.Transport)
            {
                transports += kill.Count;
            }
            else if (ship.Type is ObjectType.Cruiser or ObjectType.Capital)
            {
                capitals += kill.Count;
            }
            else
            {
                others += kill.Count;
            }
        }
        SetNumber(Controls.StatisticValues[StatisticKilledOthers], others);
        SetNumber(Controls.StatisticValues[StatisticKilledFreighters], freighters);
        SetNumber(Controls.StatisticValues[StatisticKilledTransports], transports);
        SetNumber(Controls.StatisticValues[StatisticKilledCapitals], capitals);
        SetNumber(Controls.StatisticValues[StatisticKills], capitals + transports + freighters + others);
        SetNumber(Controls.StatisticValues[StatisticMissionsCompleted], statistics.MissionsCompleted);
        SetNumber(Controls.StatisticValues[StatisticRank], statistics.Rank);
        string text = NeuroNet.Text();
        NeuroNetInventory.FormatNumber(ref text, statistics.Worth, NeuroNetInventory.IdsCurrencySymbol);
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, text);
        Controls.StatisticValues[StatisticWorth].ReplaceText(NeuroNet.Text());
        if (statistics.MoneyToNextRank == int.MaxValue)
        {
            ResourceStrings.Load(IdsUnlimited, ref text, NeuroNet.BufferSize);
        }
        else if (statistics.MoneyToNextRank > 0)
        {
            NeuroNetInventory.FormatNumber(ref text, statistics.MoneyToNextRank, NeuroNetInventory.IdsCurrencySymbol);
        }
        else
        {
            ResourceStrings.Load(IdsNone, ref text, NeuroNet.BufferSize);
        }
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, text);
        Controls.StatisticValues[StatisticMoneyToNextRank].ReplaceText(NeuroNet.Text());

        _factions.Clear();
        FactionCount = 0;
        foreach (ReputationRelation feeling in statistics.Feelings)
        {
            VisitState state = default;
            if (Player.GetVisitedState(feeling.Group.Value, ref state) && state.HasFlag(VisitState.Seen) &&
                !Reputation.IsStoryFaction(feeling.Group))
            {
                _factions.Add(new PlayerInfoFaction { Faction = feeling.Group, Reputation = feeling.Feeling });
                FactionCount++;
            }
        }
        SortFactions();
        Controls.ScrollBar.SetScrollRange(0, FactionCount - 1);
    }

    public void ShowInfocard(int index)
    {
        if (_factions.Count == 0)
        {
            return;
        }
        PlayerInfoFaction faction = _factions[index];
        StringId infocardId = Reputation.GetInfoCard(faction.Faction);
        if (infocardId == StringId.None)
        {
            return;
        }

        Controls.Title.ReplaceTextIds(Reputation.GetName(faction.Faction));
        for (int lineIndex = 0; lineIndex < StatisticLines; lineIndex++)
        {
            Controls.StatisticValues[lineIndex].Hide();
            Controls.StatisticHeadings[lineIndex].Hide();
        }
        Controls.Infocard.Visible = true;
        Controls.CloseInfocardButton.Show();
        Controls.CloseInfocardText.Show();

        RenderDisplayList list = new RenderDisplayList();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.ReadInfocard(infocardId, list);
        Controls.Infocard.Clear();
        Controls.Infocard.Append(list);
        Controls.Infocard.SetScroll(0, 0);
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
    internal const StringId IdsPlayerInfoTitle = (StringId)0x3A3;
    internal const StringId IdsFactionsTitle = (StringId)0x632;
    internal const StringId IdsStatisticsTitle = (StringId)0x640;
    internal const StringId IdsCloseInfocardToolTip = (StringId)0x32B;
    internal const StringId IdsFriendly = (StringId)0x634;
    internal const StringId IdsNeutral = (StringId)0x635;
    internal const StringId IdsHostile = (StringId)0x636;
    internal const StringId IdsUnlimited = (StringId)0x3E4;
    internal const StringId IdsNone = (StringId)0x620;
    internal const StringId HeadingGap = FormattedStringIds.IdsSpace;
    internal static readonly StringId[] s_statisticHeadingIds =
    {
        (StringId)0x61D, (StringId)0x61E, (StringId)0x61F, HeadingGap, (StringId)0x64B, (StringId)0x641, (StringId)0x646, (StringId)0x647, (StringId)0x648, (StringId)0x649, HeadingGap, (StringId)0x64A, (StringId)0x64C, (StringId)0x64D, (StringId)0x64E
    };

    public class PlayerInfoFaction
    {
        public ReputationGroupId Faction;
        public float Reputation;
    }

    internal static ReputationGroupId GetAffiliation()
    {
        ReputationGroupId affiliation = ReputationGroupId.None;
        if (!GameMode.IsSinglePlayer())
        {
            int reputationId = Player.GetReputation();
            Reputation.Vibe.GetAffiliation(reputationId, ref affiliation, false);
        }
        return affiliation;
    }

    internal static void DimBar(StaticControl bar, float edge, float end)
    {
        Vector size = bar.Size;
        RenderHost.Pipeline.SetZEnable(true);
        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.Always);
        RenderHost.Pipeline.SetZWriteEnable(true);

        Liberty.Engine.Mathematics.Transform world = new Liberty.Engine.Mathematics.Transform(bar.Transform.Orientation, bar.Transform.Translation + bar.Offset);
        OpenGl.WorldTransform(null, world);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Enable(GlCapability.Blend);
        OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.One, global::Liberty.Graphics.BlendFactor.InverseSourceColor);
        OpenGl.Color4ub(0, 0, 0, 10);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(edge, size.Y, 0.001f);
        OpenGl.Vertex3f(edge, -size.Y, 0.001f);
        OpenGl.Vertex3f(end, -size.Y, 0.001f);
        OpenGl.Vertex3f(end, size.Y, 0.001f);
        OpenGl.End();

        RenderHost.Pipeline.SetZFunction(global::Liberty.Graphics.CompareFunction.LessEqual);
        RenderHost.Renderer.RenderInstance(WindowManager.Camera, bar.Object.GetInstance(), 1.0f, default, null, null);
    }

    internal static void SetNumber(TextControl control, int value)
    {
        NeuroNet.Write(NeuroNet.TextCharacters, 0, NeuroNet.BufferSize, $"{value}");
        control.ReplaceText(NeuroNet.Text());
    }

    private sealed class ControlSet
    {
        public readonly ButtonControl CloseButton;
        public readonly TextControl Title;
        public readonly WireButtonControl[] Frames = new WireButtonControl[FactionRows];
        public readonly TextControl[] Names = new TextControl[FactionRows];
        public readonly StaticControl[] UnfriendlyBars = new StaticControl[FactionRows];
        public readonly StaticControl[] FriendlyBars = new StaticControl[FactionRows];
        public readonly UIScroll ScrollBar;
        public readonly TextControl[] StatisticValues = new TextControl[StatisticLines];
        public readonly TextControl[] StatisticHeadings = new TextControl[StatisticLines];
        public readonly RichTextWindow Infocard;
        public readonly WireButtonControl CloseInfocardButton;
        public readonly TextControl CloseInfocardText;

        public ControlSet(NeuroNetPlayerInfo window)
        {
            string name;
            CloseButton = window.CreateButtonControl("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.405f, 0.239f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            window.CreateText("PlayerInfoMainTitle", "PageHeader", new Vector(-0.418f, 0.257f, 0.0f), null, 0.839f, 0.03f, IdsPlayerInfoTitle, TextAlignment.Center, StringId.None, true);
            window.CreateText("PlayerInfoTitle", "SubHeader", new Vector(-0.405f, 0.21f, 0.0f), null, 0.35f, 0.03f, IdsFactionsTitle, TextAlignment.Center, StringId.None, true);
            Title = window.CreateText("PlayerStatsTitle", "SubHeader", new Vector(0.009f, 0.21f, 0.0f), null, 0.355f, 0.03f, IdsStatisticsTitle, TextAlignment.Center, StringId.None, true);
            Infocard = window.CreateRichText("FactionInfoCard", 0.384f, 0.34f, new Vector(0.01f, 0.172f, 0.0f), true);
            Infocard.Visible = false;
            CloseInfocardButton = window.CreateButton("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.2f, -0.21f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsCloseInfocardToolTip, UserCommand.None);
            CloseInfocardText = window.CreateText("NavMapCloseInfocardText", "ButtonText", new Vector(0.07f, -0.19f, 0.0f), null,
                0.262f, 0.03f, ResourceStrings.IdsCloseButton, TextAlignment.Center, StringId.None, true);
            CloseInfocardButton.Hide();
            CloseInfocardText.Hide();

            Rgba barColor = InterfaceColors.LightBlueAlpha;
            barColor.A = (byte)(barColor.A / 3);
            for (int rowIndex = 0; rowIndex < FactionRows; rowIndex++)
            {
                float rowOffset = -0.01f - rowIndex * 0.068f;
                name = $"PlayerInfoFactionFrame{rowIndex}";
                Frames[rowIndex] = window.CreateButton(name, "ui_item_select", new Vector(-0.231f, 0.149f + rowOffset, 0.0f),
                    new Vector(0.173f, 0.034f, 0.0f), false, StringId.None, UserCommand.None);
                name = $"PlayerInfoFactionName{rowIndex}";
                Names[rowIndex] = window.CreateText(name, "ItemName", new Vector(-0.22500001f, 0.16f + rowOffset, 0.0f), null, 0.358f, 0.04f, StringId.None, TextAlignment.Center, StringId.None, false);

                float barY = 0.134f + rowOffset;
                name = $"PlayerInfoUnfriendlyBar{rowIndex}";
                UnfriendlyBars[rowIndex] = window.CreateStatic(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandienthate.3db",
                    new Vector(-0.292f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false, false,
                    0);
                UnfriendlyBars[rowIndex].SetColors(barColor, barColor);
                name = $"PlayerInfofriendlyBar{rowIndex}";
                FriendlyBars[rowIndex] = window.CreateStatic(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandientlove.3db",
                    new Vector(-0.17040001f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false,
                    false, 0);
                FriendlyBars[rowIndex].SetColors(barColor, barColor);
            }

            ScrollBar = window.CreateScroll("PlayerInfoScroll", new Vector(-0.045f, 0.176f, 0.0f), 0.019f, 0.412f, 0, 5, 6, false);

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
                TextControl heading = window.CreateText(name, "ItemName", new Vector(0.19f, top, 0.0f), null, 0.358f, 0.04f, s_statisticHeadingIds[headingIndex], TextAlignment.Near, StringId.None, false);
                StatisticHeadings[line] = heading;
                name = $"PlayerInfoStat{line}";
                StatisticValues[line] = window.CreateText(name, "ItemName", new Vector(0.38f, top, 0.0f), null, 0.188f, 0.04f, StringId.None,
                    TextAlignment.Near, StringId.None, false);
                if (!GameMode.IsSinglePlayer() && (line == StatisticWorth || line == StatisticMoneyToNextRank))
                {
                    heading.Hide();
                    StatisticValues[line].Hide();
                }
                else
                {
                    usedHeight += 0.03f;
                }
                line++;
            }
        }
    }
}
