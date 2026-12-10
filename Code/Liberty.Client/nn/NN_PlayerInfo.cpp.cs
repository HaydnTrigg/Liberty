
namespace Liberty.Client;
using static Liberty.Client.NN_PlayerInfo_cpp;

public partial class NN_PlayerInfo : WinControl
{
    public ButtonControl? closeButton;
    public TextControl? title;
    public WireButtonControl?[] frames = new WireButtonControl?[6];
    public TextControl?[] names = new TextControl?[6];
    public StaticControl?[] unfriendlyBars = new StaticControl?[6];
    public StaticControl?[] friendlyBars = new StaticControl?[6];
    public UIScroll? scrollBar;
    public TextControl?[] values = new TextControl?[13];
    public TextControl?[] headings = new TextControl?[13];
    public RichTextWin? infocard;
    public WireButtonControl? closeInfocardButton;
    public TextControl? closeInfocardText;
    internal StdVector<PlayerInfoFaction> factions = new(() => new PlayerInfoFaction());
    public int count;
    public int first;
    public float timer;
}

public partial class NN_PlayerInfo
{
    public NN_PlayerInfo()
    {
        first = 0;
        uint police = Reputation.get_id("li_p_grp");
        Player_SetVisitedState(police, (byte)(VISITED_SEEN | VISITED_FACTION), true);
        playerInfo = this;
    }

    protected override void Destruct()
    {
        playerInfo = null;
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        string name;

        set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        size.set(@object);
        closeButton = create_button_control("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, new Vector(0.405f, 0.239f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false, false,
            false, false, (int)IDS_CLOSE, 0, 0);
        create_text("PlayerInfoMainTitle", "PageHeader", new Vector(-0.418f, 0.257f, 0.0f), null, 0.839f, 0.03f, 1.65f,
            (int)IDS_PLAYER_INFO_TITLE, TextBox.ALIGN_CENTER, 0, true);
        create_text("PlayerInfoTitle", "SubHeader", new Vector(-0.405f, 0.21f, 0.0f), null, 0.35f, 0.03f, 1.65f,
            (int)IDS_FACTIONS_TITLE, TextBox.ALIGN_CENTER, 0, true);
        title = create_text("PlayerStatsTitle", "SubHeader", new Vector(0.009f, 0.21f, 0.0f), null, 0.355f, 0.03f, 1.65f,
            (int)IDS_STATS_TITLE, TextBox.ALIGN_CENTER, 0, true);
        infocard = create_rich_text("FactionInfoCard", 0.384f, 0.34f, new Vector(0.01f, 0.172f, 0.0f), true);
        infocard!.visible = false;
        closeInfocardButton = create_button("NavMapCloseInfocardButton", "ui_select_item", new Vector(0.2f, -0.21f, 0.0f),
            new Vector(0.133f, 0.026f, 0.0f), false, false, (int)IDS_CLOSE_INFOCARD_TOOLTIP, 0, 0);
        closeInfocardText = create_text("NavMapCloseInfocardText", "ButtonText", new Vector(0.07f, -0.19f, 0.0f), null,
            0.262f, 0.03f, 1.9f, (int)IDS_CLOSE_INFOCARD, TextBox.ALIGN_CENTER, 0, true);
        closeInfocardButton!.hide();
        closeInfocardText!.hide();

        RGBA barColor = colorLightBlueAlpha;
        barColor.a = (byte)(barColor.a / 3);
        for (int i = 0; i < FACTION_ROWS; i++)
        {
            float row = -0.01f - i * 0.068f;
            name = CFormat.Sprintf("PlayerInfoFactionFrame%d", i);
            frames[i] = create_button(name, "ui_item_select", new Vector(-0.231f, 0.149f + row, 0.0f),
                new Vector(0.173f, 0.034f, 0.0f), false, false, 0, 0, 0);
            name = CFormat.Sprintf("PlayerInfoFactionName%d", i);
            names[i] = create_text(name, "ItemName", new Vector(-0.22500001f, 0.16f + row, 0.0f), null, 0.358f, 0.04f, 1.5f,
                0, TextBox.ALIGN_CENTER, 0, false);

            float barY = 0.134f + row;
            name = CFormat.Sprintf("PlayerInfoUnfriendlyBar%d", i);
            unfriendlyBars[i] = create_static(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandienthate.3db",
                new Vector(-0.292f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false, false,
                true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
            unfriendlyBars[i]!.handle_message(STATIC_SET_COLORS, MsgArg.Of(barColor), MsgArg.Of(barColor));
            name = CFormat.Sprintf("PlayerInfofriendlyBar%d", i);
            friendlyBars[i] = create_static(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandientlove.3db",
                new Vector(-0.17040001f, barY, 0.0f), null, new Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false,
                false, true, 0, 0, false, new Vector(0.0f, 0.0f, 0.0f));
            friendlyBars[i]!.handle_message(STATIC_SET_COLORS, MsgArg.Of(barColor), MsgArg.Of(barColor));
        }

        scrollBar = create_scroll("PlayerInfoScroll", new Vector(-0.045f, 0.176f, 0.0f), 0.019f, 0.412f, 0, 5, 6, false);

        int line = 0;
        float y = 0.0f;
        for (int j = 0; j < STAT_HEADINGS.Length; j++)
        {
            if (STAT_HEADINGS[j] == GAP)
            {
                y += 0.015f;
                continue;
            }

            float top = 0.19f - y - 0.03f;
            name = CFormat.Sprintf("PlayerInfoHeading%d", line);
            TextControl? heading = create_text(name, "ItemName", new Vector(0.19f, top, 0.0f), null, 0.358f, 0.04f, 1.5f,
                (int)STAT_HEADINGS[j], TextBox.ALIGN_NEAR, 0, false);
            headings[line] = heading;
            name = CFormat.Sprintf("PlayerInfoStat%d", line);
            values[line] = create_text(name, "ItemName", new Vector(0.38f, top, 0.0f), null, 0.188f, 0.04f, 1.5f, 0,
                TextBox.ALIGN_NEAR, 0, false);
            if (!global::Liberty.Game.Common.Globals.SinglePlayer() && (line == STAT_1 || line == STAT_2))
            {
                heading!.hide();
                values[line]!.hide();
            }
            else
            {
                y += 0.03f;
            }
            line++;
        }

        count = 0;
        scrollBar!.handle_message(SCROLL_SET_RANGE, 0, unchecked((uint)-1));
        set_offset(new Vector(0.0f, 0.0f, 0.0f));
        move_to(transform.Translation);
        timer = 1.0f;
        return base.setup(parent, param);
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_HIDE)
        {
            Win3D_SetParent(this, null);
            Win3D_Destroy(this);
            return true;
        }
        return base.handle_command(command, arg1, arg2);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case SCROLL_CHANGED:
                if (arg1 == MsgArg.Of(scrollBar))
                {
                    first = arg2.AsInt();
                    return 1;
                }
                break;

            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(closeButton))
                {
                    NeuroNet_CloseWindow();
                    return 1;
                }
                if (arg1 == MsgArg.Of(closeInfocardButton))
                {
                    infocard!.visible = false;
                    closeInfocardButton!.hide();
                    closeInfocardText!.hide();
                    for (int i = 0; i < STAT_LINES; i++)
                    {
                        if (global::Liberty.Game.Common.Globals.SinglePlayer() || (i != STAT_1 && i != STAT_2))
                        {
                            values[i]!.show();
                            headings[i]!.show();
                        }
                    }
                    title!.set_text_resource(IDS_STATS_TITLE);
                    return 1;
                }
                for (int i = 0; i < FACTION_ROWS; i++)
                {
                    if (arg1 == MsgArg.Of(frames[i]))
                    {
                        show_infocard(first + i);
                        return 1;
                    }
                }
                break;
        }
        return 0;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_HUD) == 0)
        {
            return;
        }

        uint affiliation = GetAffiliation();
        for (int i = 0; i < FACTION_ROWS; i++)
        {
            if (first + i >= count)
            {
                names[i]!.hide();
                frames[i]!.hide();
                unfriendlyBars[i]!.hide();
                friendlyBars[i]!.hide();
                continue;
            }

            names[i]!.show();
            frames[i]!.show();
            unfriendlyBars[i]!.show();
            friendlyBars[i]!.show();
            PlayerInfoFaction faction = factions[first + i];
            names[i]!.set_text_resource(Reputation.get_name(faction.faction));
            RGBA color = NeuroNet_GetReputationColor(faction.reputation);
            if (affiliation == faction.faction)
            {
                color = BlinkColor(color);
            }
            names[i]!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);

            int level = NeuroNet_GetReputationLevel(faction.reputation);
            uint ids = IDS_NEUTRAL;
            if (level == 4)
            {
                ids = IDS_FRIENDLY;
            }
            else if (level == 0)
            {
                ids = IDS_HOSTILE;
            }
            frames[i]!.handle_message(WIN_SET_TOOLTIP, ids, 0);
        }

        WireControls_ShareSides(frames, FACTION_ROWS);
        base.draw();

        for (int i = 0; i < FACTION_ROWS && first + i < count; i++)
        {
            PlayerInfoFaction faction = factions[first + i];
            if (faction.reputation < 0.0f)
            {
                StaticControl bar = unfriendlyBars[i]!;
                float x = bar.size.x - (bar.size.x + bar.size.x) * -faction.reputation;
                DimBar(bar, x, -bar.size.x);
            }
            else
            {
                StaticControl bar = friendlyBars[i]!;
                float x = bar.size.x - (bar.size.x + bar.size.x) * faction.reputation;
                DimBar(bar, -x, bar.size.x);
            }
        }

        timer += (float)Timing_GetDelta();
        if (timer > 1.0f)
        {
            timer -= 1.0f;
            Globals.g_pServer!.RequestPlayerStats(clientID);
        }
    }

    public void sort()
    {
        uint affiliation = GetAffiliation();
        global::System.Func<PlayerInfoFaction, float> key = (PlayerInfoFaction faction) =>
        {
            return faction.faction == affiliation ? faction.reputation + 10.0f : faction.reputation;
        };
        Std.stable_sort(factions.begin(), factions.end(),
            (PlayerInfoFaction a, PlayerInfoFaction b) => key(a) < key(b));
    }

    public void set_stats(PlayerStats stats)
    {
        SetNumber(values[STAT_6], stats.systemsVisited);
        SetNumber(values[STAT_7], stats.basesVisited);
        SetNumber(values[STAT_8], stats.holesVisited);
        int time = FloatToInt(stats.timePlayed);
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize,
            CFormat.Swprintf("%.02d:%.02d:%.02d", time / 60 / 60, time / 60 % 60, time % 60));
        values[STAT_TIME]!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);

        int others = 0;
        int freighters = 0;
        int transports = 0;
        int capitals = 0;
        foreach (ref ShipTypeKills kill in stats.kills)
        {
            Archetype.Ship? ship = Archetype.GetShip(kill.type);
            if (ship == null)
            {
                continue;
            }
            if ((ship.type & OBJ_FREIGHTER) != 0)
            {
                freighters += kill.count;
            }
            else if ((ship.type & OBJ_TRANSPORT) != 0)
            {
                transports += kill.count;
            }
            else if ((ship.type & (OBJ_CRUISER | OBJ_CAPITAL)) != 0)
            {
                capitals += kill.count;
            }
            else
            {
                others += kill.count;
            }
        }
        SetNumber(values[STAT_KILLED_OTHERS], others);
        SetNumber(values[STAT_KILLED_FREIGHTERS], freighters);
        SetNumber(values[STAT_KILLED_TRANSPORTS], transports);
        SetNumber(values[STAT_KILLED_CAPITALS], capitals);
        SetNumber(values[STAT_KILLS], capitals + transports + freighters + others);
        SetNumber(values[STAT_3], stats.missionsCompleted);
        SetNumber(values[STAT_0], stats.rank);
        string text = NeuroNet_Text() ?? "";
        FormatNumber(ref text, stats.worth, -1);
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, text);
        values[STAT_1]!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);
        if (stats.moneyToNextRank == 0x7FFFFFFF)
        {
            LoadResourceString(IDS_UNLIMITED, ref text, neuroNetBufferSize);
        }
        else if (stats.moneyToNextRank > 0)
        {
            FormatNumber(ref text, stats.moneyToNextRank, -1);
        }
        else
        {
            LoadResourceString(IDS_NONE, ref text, neuroNetBufferSize);
        }
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, text);
        values[STAT_2]!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);

        factions.clear();
        count = 0;
        foreach (ref FLPACKET_REPRELATION feeling in stats.feelings)
        {
            byte state = 0;
            if (Player_GetVisitedState(feeling.group, ref state) && (state & VISITED_SEEN) != 0 &&
                !Reputation.IsStoryFaction(feeling.group))
            {
                factions.push_back(new PlayerInfoFaction { faction = feeling.group, reputation = feeling.feeling });
                count++;
            }
        }
        sort();
        scrollBar!.handle_message(SCROLL_SET_RANGE, 0, count - 1);
    }

    public void show_infocard(int index)
    {
        if (factions.empty())
        {
            return;
        }
        PlayerInfoFaction faction = factions[index];
        uint ids = Reputation.get_info_card(faction.faction);
        if (ids == 0)
        {
            return;
        }

        title!.set_text_resource(Reputation.get_name(faction.faction));
        for (int i = 0; i < STAT_LINES; i++)
        {
            values[i]!.hide();
            headings[i]!.hide();
        }
        infocard!.visible = true;
        closeInfocardButton!.show();
        closeInfocardText!.show();

        RenderDisplayList list = new RenderDisplayList();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        RichText_ReadInfocard(ids, list);
        infocard.clear();
        infocard.append(list);
        infocard.set_scroll(0, 0);
        list.Delete();
    }
}

public static partial class Globals
{
    public static void PlayerInfo_SetStats(PlayerStats stats)
    {
        if (playerInfo != null)
        {
            playerInfo.set_stats(stats);
        }
        else
        {
            NN_Inventory_SetDealerReputation(stats.feelings);
        }
    }
}

internal static partial class NN_PlayerInfo_cpp
{
    public const int STAT_0 = 0;
    public const int STAT_1 = 1;
    public const int STAT_2 = 2;
    public const int STAT_3 = 3;
    public const int STAT_KILLS = 4;
    public const int STAT_TIME = 5;
    public const int STAT_6 = 6;
    public const int STAT_7 = 7;
    public const int STAT_8 = 8;
    public const int STAT_KILLED_OTHERS = 9;
    public const int STAT_KILLED_FREIGHTERS = 10;
    public const int STAT_KILLED_TRANSPORTS = 11;
    public const int STAT_KILLED_CAPITALS = 12;
    internal static NN_PlayerInfo? playerInfo;
    internal const int FACTION_ROWS = 6;
    internal const int STAT_LINES = 13;
    internal const uint IDS_PLAYER_INFO_TITLE = 0x3A3;
    internal const uint IDS_FACTIONS_TITLE = 0x632;
    internal const uint IDS_STATS_TITLE = 0x640;
    internal const uint IDS_CLOSE_INFOCARD_TOOLTIP = 0x32B;
    internal const uint IDS_CLOSE_INFOCARD = 0x3A1;
    internal const uint IDS_FRIENDLY = 0x634;
    internal const uint IDS_NEUTRAL = 0x635;
    internal const uint IDS_HOSTILE = 0x636;
    internal const uint IDS_UNLIMITED = 0x3E4;
    internal const uint IDS_NONE = 0x620;
    internal const uint GAP = 1;
    internal static readonly uint[] STAT_HEADINGS =
    {
        0x61D, 0x61E, 0x61F, GAP, 0x64B, 0x641, 0x646, 0x647, 0x648, 0x649, GAP, 0x64A, 0x64C, 0x64D, 0x64E
    };

    public partial class PlayerInfoFaction
    {
        public uint faction;
        public float reputation;
    }

    internal static uint GetAffiliation()
    {
        uint affiliation = ~0u;
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            int rep = Player_GetReputation();
            Reputation.Vibe.GetAffiliation(rep, ref affiliation, false);
        }
        return affiliation;
    }

    internal static void DimBar(StaticControl? bar, float edge, float end)
    {
        Vector size = bar!.size;
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);

        Transform world = new Transform(bar.transform.Orientation, bar.transform.Translation + bar.offset);
        glWorldTransform(null, world);
        glDisable(GL_TEXTURE_2D);
        glEnable(GL_BLEND);
        glBlendFunc(GL_ONE, global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor);
        glColor4ub(0, 0, 0, 10);
        glBegin(GL_QUADS);
        glVertex3f(edge, size.Y, 0.001f);
        glVertex3f(edge, -size.Y, 0.001f);
        glVertex3f(end, -size.Y, 0.001f);
        glVertex3f(end, size.Y, 0.001f);
        glEnd();

        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        ClientDALib.Renderer!.RenderInstance(interfaceCamera, bar.@object.get_instance(), 1.0f, 0, null, null);
    }

    internal static WINFACTORY<NN_PlayerInfo> factory;

    internal static void SetNumber(TextControl? control, int value)
    {
        NeuroNet_Write(neuroNetText, 0, neuroNetBufferSize, CFormat.Swprintf("%d", value));
        control!.handle_message(TEXT_SET_TEXT, NeuroNet_Text(), 0);
    }
}
