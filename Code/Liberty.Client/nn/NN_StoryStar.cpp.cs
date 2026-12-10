
namespace Liberty.Client;
using static Liberty.Client.NN_StoryStar_cpp;

public partial class NeuroNetStoryStar : WinControl
{
    private WinControl? closeButton;
    private RichTextWin? text;
    private int logCount;
    private WinControl? reloadButton;
    private WinControl? loadButton;
    private WinControl? quitButton;
    private TextControl? reloadText;
    private TextControl? loadText;
    private TextControl? quitText;
    private WinControl? respawnButton;
    private WinControl? newPlayerButton;
    private WinControl? newServerButton;
    private TextControl? respawnText;
    private TextControl? newPlayerText;
    private TextControl? newServerText;
    private WinControl? missionButton;
    private TextControl? missionText;
    private WinControl? logButton;
    private TextControl? logText;
    private bool showingMissions;
    private bool mouseShown;
    private int missionScroll;
    private int logScroll;
    private int scroll;
    private bool suspended;
}

public partial class MissionObjectiveWindow : WinControl
{
    private float time;
    private bool holding;
    private bool fadingIn;
    private float holdTime;
    private bool objectiveKept;
    private TextControl? text;
}

public partial class MissionLogMoveToNNWindow : WinControl, ButtonMover
{
    protected ButtonControl? button;

    public ButtonMover_State ButtonMover_state { get; } = new();
}

public partial class MissionLogMoveFromNNWindow : MissionLogMoveToNNWindow
{
}

public partial class MissionObjectiveWindow
{
    public MissionObjectiveWindow()
    {
        time = 0.0f;
        holding = false;
        fadingIn = true;
        holdTime = 2.5f;
        objectiveKept = false;
        text = null;
        missionObjectiveWindow = this;
    }

    protected override void Destruct()
    {
        missionObjectiveWindow = null;
        if (Objectives().empty() && Win3D_Find("MissionLogMoveToNNWindow") == null)
        {
            Win3D_CreateWindow("MissionLogMoveToNNWindow", "MissionLogMoveToNNWindow", null, 0);
        }
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        text = create_text("MissionObjectiveText", "MissionObjective", new Vector(-0.516f, 0.256f, 0.0f), null, 1.023f,
            0.03f, 2.0f, 0, 1, 0, true);
        text!.block!.set_wrap(true);

        StdList<FmtStr> objectives = Objectives();
        if (objectives.empty() || objectives.front().strid != IDS_LEVEL_UP)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NEW_STORY_STAR);
        }

        if (quietTime > 0.5f && Win3D_Find("MissionLogMoveFromNNWindow") == null)
        {
            Win3D_CreateWindow("MissionLogMoveFromNNWindow", "MissionLogMoveFromNNWindow", null, 0);
        }

        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        return base.setup(parent, param);
    }

    private void close()
    {
        if (!objectiveKept && objectiveShownQueued)
        {
            Objectives().pop_front();
        }
        Win3D_Destroy(this);
    }

    private bool is_hidden()
    {
        return (NeuroNet_IsUnavailable() || Timing_IsGameSuspended()) && Win3D_Find("NeuroNetMissionMessage") == null;
    }

    public override void update()
    {
        if (is_hidden())
        {
            if (!fadingIn)
            {
                close();
            }
            return;
        }

        if (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen() || Win3D_Find("NeuroNetMissionMessage") != null ||
            Win3D_Find("NN_Trade") != null || Win3D_Find("NN_Scanner") != null ||
            Win3D_Find("NN_CommodityByBase") != null)
        {
            if ((holding || fadingIn) && holdTime * 0.5f > time)
            {
                fadingIn = false;
                holding = false;
                time = 0.0f;
                objectiveKept = true;
            }
        }

        float dt = (float)Timing_GetDelta();
        if (dt > 0.05f)
        {
            dt = 0.05f;
        }
        if (fadingIn)
        {
            dt += dt;
        }
        time += dt;
        if (holding)
        {
            if (time < holdTime)
            {
                return;
            }
            holding = false;
            time -= holdTime;
        }

        RGBA color = colorLightBlue;
        if (fadingIn)
        {
            float fade;
            if (time > 1.0f)
            {
                time -= 1.0f;
                fadingIn = false;
                holding = true;
                fade = 1.0f;
            }
            else
            {
                fade = time;
            }
            color.a = (byte)FloatToInt(color.a * fade);
        }
        else
        {
            if (time > 1.0f)
            {
                close();
                return;
            }
            color.a -= (byte)FloatToInt(color.a * time);
        }
        text!.handle_message(WIN_SET_COLOR, MsgArg.Of(color), 1);
    }

    public override void draw()
    {
        if (!is_hidden())
        {
            base.draw();
        }
    }

    public void show_objective()
    {
        StdList<FmtStr> objectives = Objectives();
        objectiveShownQueued = !objectives.empty();
        if (!objectiveShownQueued)
        {
            return;
        }

        FmtStr next = objectives.front();
        if (next.strid != IDS_GAME_SAVED)
        {
            LastObjective().CopyFrom(next);
            lastObjectiveKept = true;
        }

        char[] buffer = new char[neuroNetBufferSize];
        FormatText(next, buffer, 0, neuroNetBufferSize, false);
        string upper = Text.FromWide(buffer).ToUpperInvariant();
        char[] result = new char[neuroNetBufferSize];
        int to = 0;
        for (int from = 0; from < upper.Length; from++)
        {
            if (upper[from] != '\n')
            {
                result[to++] = upper[from];
            }
        }
        result[to] = '\0';
        text!.handle_message(TEXT_SET_TEXT, Text.FromWide(result), 0);
    }
}

public partial class NeuroNetStoryStar
{

    public NeuroNetStoryStar()
    {
        closeButton = null;
        text = null;
        logCount = 0;
        reloadButton = null;
        loadButton = null;
        quitButton = null;
        reloadText = null;
        loadText = null;
        quitText = null;
        respawnButton = null;
        newPlayerButton = null;
        newServerButton = null;
        respawnText = null;
        newPlayerText = null;
        newServerText = null;
        missionButton = null;
        missionText = null;
        logButton = null;
        logText = null;
        showingMissions = true;
        mouseShown = false;
        missionScroll = 0;
        logScroll = 0;
        scroll = -1;
        suspended = false;
        storyStar = this;
    }

    protected override void Destruct()
    {
        storyStar = null;
        interfaceMoving = false;
        if (suspended)
        {
            Pause_Resume(mouseShown);
            suspended = false;
            neuroNetDialogOpen = false;
        }
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        NavBar_ResumePendingEntry(true);
        set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        size.set(@object);
        bool died = openMainButton!.is_story_pending();
        if (!died)
        {
            closeButton = create_button_control("StoryStarCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.405f, 0.239f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false,
                false, false, false, (int)IDS_CLOSE, 0, 0);
        }
        else
        {
            neuroNetDialogOpen = true;
            mouseShown = Pause_Suspend();
            suspended = true;
        }

        create_text("StoryStarTitle", "PageHeader", new Vector(-0.42f, 0.251f, 0.0f), null, 0.851f, 0.03f, 2.0f,
            global::Liberty.Game.Common.Globals.SinglePlayer() ? IDS_TITLE_SINGLE_PLAYER : IDS_TITLE, 1, 0, true);
        float height = died && !global::Liberty.Game.Common.Globals.SinglePlayer() ? 0.309f : 0.368f;
        text = create_rich_text("StoryStarHistoryText", 0.77f, height, new Vector(-0.39f, 0.2f, 0.0f), true);
        missionScroll = 0;
        logScroll = 0;
        scroll = -1;

        if (died)
        {
            interfaceMoving = true;
            Vector buttonSize = new Vector(0.133f, 0.026f, 0.0f);
            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                reloadButton = create_button("LoadAutosaveButton", "ui_select_item", new Vector(-0.278f, -0.21f, 0.0f),
                    buttonSize, false, false, IDS_TIP_LOAD_AUTOSAVE, 0, 0);
                loadButton = create_button("LoadSavegameButton", "ui_select_item", new Vector(0.274f, -0.21f, 0.0f),
                    buttonSize, false, false, IDS_TIP_LOAD_GAME, 0, 0);
            }
            quitButton = create_button("MainMenuButton", "ui_select_item", new Vector(-0.001f, -0.21f, 0.0f), buttonSize,
                false, false, IDS_TIP_MAIN_MENU, 0, 0);
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                respawnButton = create_button("RespawnButtonButton", "ui_select_item", new Vector(-0.278f, -0.148f, 0.0f),
                    buttonSize, false, false, IDS_TIP_RESPAWN, 0, 0);
                newPlayerButton = create_button("NewPlayerButtonButton", "ui_select_item", new Vector(-0.001f, -0.148f, 0.0f),
                    buttonSize, false, false, IDS_TIP_NEW_PLAYER, 0, 0);
                newServerButton = create_button("NewServerButtonButton", "ui_select_item", new Vector(0.274f, -0.148f, 0.0f),
                    buttonSize, false, false, IDS_TIP_NEW_SERVER, 0, 0);
            }

            if (global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                reloadText = create_text("LoadAutosaveText", "ButtonText", new Vector(-0.409f, -0.19f, 0.0f), null, 0.262f,
                    0.03f, 1.9f, IDS_LOAD_AUTOSAVE, 1, 0, true);
                loadText = create_text("LoadSavegameText", "ButtonText", new Vector(0.143f, -0.19f, 0.0f), null, 0.262f,
                    0.03f, 1.9f, IDS_LOAD_GAME, 1, 0, true);
            }
            quitText = create_text("MainMenuText", "ButtonText", new Vector(-0.13f, -0.19f, 0.0f), null, 0.262f, 0.03f,
                1.9f, IDS_MAIN_MENU, 1, 0, true);
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                respawnText = create_text("RespawnTextText", "ButtonText", new Vector(-0.409f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, 1.9f, IDS_RESPAWN, 1, 0, true);
                newPlayerText = create_text("NewPlayerTextText", "ButtonText", new Vector(-0.13f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, 1.9f, IDS_NEW_PLAYER, 1, 0, true);
                newServerText = create_text("NewServerTextText", "ButtonText", new Vector(0.143f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, 1.9f, IDS_NEW_SERVER, 1, 0, true);
            }
        }
        else if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            missionButton = create_button("MissionButton", "ui_select_item", new Vector(-0.203f, -0.21f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, false, IDS_TIP_MISSION, 0, 0);
            missionText = create_text("MissionText", "ButtonText", new Vector(-0.334f, -0.188f, 0.0f), null, 0.266f, 0.03f,
                2.0f, IDS_MISSION, 1, 0, true);
            logButton = create_button("LogButton", "ui_select_item", new Vector(0.201f, -0.21f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, false, IDS_TIP_LOG, 0, 0);
            logText = create_text("LogText", "ButtonText", new Vector(0.068f, -0.188f, 0.0f), null, 0.268f, 0.03f, 2.0f,
                IDS_LOG, 1, 0, true);
        }

        if (missionObjectives.empty() && !openMainButton.is_story_pending() && global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            showingMissions = false;
            select(false);
        }
        else
        {
            select(true);
        }

        set_offset(new Vector(0.0f, 0.0f, 0.0f));
        hide();
        return base.setup(parent, param);
    }

    private void select(bool missions)
    {
        int x = 0;
        int y = 0;
        text!.get_scroll(ref x, ref y);
        if (showingMissions)
        {
            missionScroll = y;
        }
        else
        {
            logScroll = y;
        }
        showingMissions = missions;
        scroll = missions ? missionScroll : logScroll;
        if (missionButton != null && logButton != null)
        {
            missionButton.handle_message(WIN_SET_SELECTED, missions, 0);
            missionText!.handle_message(WIN_SET_SELECTED, missions, 0);
            logButton.handle_message(WIN_SET_SELECTED, !missions, 0);
            logText!.handle_message(WIN_SET_SELECTED, !missions, 0);
        }
        update_log();
    }

    private void update_log()
    {
        text!.clear();
        RenderDisplayList list = new RenderDisplayList();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        StdList<FmtStr> log = MissionLog();
        logCount = log.size();
        if (logCount == 0)
        {
            RichText_ReadInfocard(IDS_NO_MISSION_INFORMATION, list);
        }
        else
        {
            char[] storyText = new char[neuroNetBufferSize];
            char[] storyBuffer = new char[neuroNetBufferSize];
            bool notFirst = false;
            bool matched = false;
            foreach (FmtStr entry in log)
            {
                FormatText(entry, storyText, 0, neuroNetBufferSize, true);
                string fullText = Text.FromWide(storyText);
                string line = fullText;
                if (showingMissions)
                {
                    if (CRuntime.CharAt(line, 0) == '*')
                    {
                        continue;
                    }

                    bool current = false;
                    if (!matched)
                    {
                        int half = neuroNetBufferSize / 2;
                        int count = Player_GetObjectiveCount();
                        for (int i = 0; i < count; i++)
                        {
                            MissionObjective? objective = Player_GetObjective(i);
                            if (objective == null)
                            {
                                continue;
                            }

                            FmtStr objectiveText = objective.text.Clone();
                            ResolveText(objectiveText);
                            FormatText(objectiveText, storyBuffer, 0, half, false);
                            FormatText(entry, storyBuffer, half, half, false);
                            if (string.CompareOrdinal(Text.FromWide(global::System.MemoryExtensions.AsSpan(storyBuffer, half)),
                                Text.FromWide(storyBuffer)) == 0)
                            {
                                matched = true;
                                current = true;
                                break;
                            }
                        }
                    }
                    list.nodes.push_back(new RDLNodePtr(new StyleNode(current ? RICHTEXT_HIGHLIGHT_STYLE : RICHTEXT_TEXT_STYLE)));
                }
                else
                {
                    if (CRuntime.CharAt(line, 0) != '*')
                    {
                        continue;
                    }
                    line = line.Substring(1);
                }

                if (notFirst)
                {
                    RichText_Read("\n\n", 2, list, false);
                }

                bool dead = entry.strid == IDS_YOU_ARE_DEAD;
                if (dead)
                {
                    list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_HIGHLIGHT_STYLE)));
                }

                if (fullText.IndexOf(':') < 0 && !dead)
                {
                    uint heading = IDS_HEADING_PERSONAL;
                    if (showingMissions)
                    {
                        bool first = openMainButton!.is_story_pending() && !notFirst;
                        heading = first ? IDS_HEADING_FAILURE : IDS_HEADING_OBJECTIVE;
                    }
                    string headed = "";
                    LoadResourceString(heading, ref headed, neuroNetBufferSize);
                    headed += line;
                    RichText_Read(headed, (uint)headed.Length, list, false);
                }
                else
                {
                    RichText_Read(line, (uint)line.Length, list, false);
                }
                notFirst = true;
            }
        }
        text.append(list);
        list.Delete();
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == WIN_COMMAND_SHOW)
        {
            if (parent != null)
            {
                move_to(parent.transform.Translation);
            }
            show();
            return true;
        }

        if (command == WIN_COMMAND_HIDE)
        {
            Win3D_SetParent(this, null);
            Win3D_Destroy(this);
            return true;
        }

        return false;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message != WIN_CLICKED)
        {
            return 0;
        }

        global::System.Func<WinControl?, bool> @is = (WinControl? control) =>
        {
            return arg1 == MsgArg.Of(control);
        };
        global::System.Action closeWindow = () =>
        {
            NeuroNet_CloseWindow();
            NavBar_ResumePendingEntry(true);
        };

        if (@is(closeButton))
        {
            closeWindow();
            return 1;
        }

        if (@is(missionButton))
        {
            select(true);
            return 1;
        }

        if (@is(logButton))
        {
            select(false);
            return 1;
        }

        if (@is(reloadButton))
        {
            closeWindow();
            reload();
            return 1;
        }

        if (@is(loadButton))
        {
            closeWindow();
            LoadSave_Open(LOADSAVE_STORY_SAVE);
            return 1;
        }

        if (@is(quitButton))
        {
            closeWindow();
            Main_ReturnToIntro();
            return 1;
        }

        if (@is(respawnButton))
        {
            closeWindow();
            keepStoryObjectives = true;
            Intro_SetReturnMode(INTRO_RETURN_RESPAWN);
            KeyMap_SendEvent(USER_EXIT_GAME, false);
            return 1;
        }

        if (@is(newPlayerButton))
        {
            closeWindow();
            Intro_SetReturnMode(INTRO_RETURN_CHARACTERS);
            KeyMap_SendEvent(USER_EXIT_GAME, false);
            return 1;
        }

        if (@is(newServerButton))
        {
            closeWindow();
            ListServer_Disconnect();
            Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
            KeyMap_SendEvent(USER_EXIT_GAME, false);
            return 1;
        }

        return 0;
    }

    private void reload()
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            Intro_SetReturnMode(INTRO_RETURN_RESPAWN);
            KeyMap_SendEvent(USER_EXIT_GAME, false);
            return;
        }

        CHARACTER_ID id = new CHARACTER_ID();
        if (loginMgr.RequestCharacters() == 1)
        {
            int count = loginMgr.GetCharacterCount();
            for (int i = 0; i < count; i++)
            {
                CCharacterSet.CharacterInfo? character = loginMgr.GetCharacter(i);
                if (character!.unknown201)
                {
                    id = character.id;
                    break;
                }
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_StoryStar.cpp", 1375,
                "Failed to retrieve available save games\n");
        }

        if (id.is_valid())
        {
            Main_SetCharacter(id, true);
            return;
        }

        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_StoryStar.cpp", 1385,
            "Failed to find character to reload\n");
        LoadSave_Open(LOADSAVE_STORY_SAVE);
    }

    public override void draw()
    {
        base.draw();
        if (scroll >= 0)
        {
            text!.set_scroll(0, scroll);
            scroll = -1;
        }
    }

    public override void update()
    {
        update_Own();
        if (logCount != MissionLog().size())
        {
            update_log();
        }
    }
}

public partial class MissionLogMoveToNNWindow
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        button = create_button_control("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", null, null,
            null, STAR_IN_CORNER, null, zero, false, false, false, false, 0, 0, 0);
        ((ButtonMover)this).Begin(0.3f);
        ((ButtonMover)this).Add(button, STAR_IN_CORNER, STAR_ON_BAR);
        set_offset(zero);
        return base.setup(parent, param);
    }

    public override void update()
    {
        if (!((ButtonMover)this).IsActive())
        {
            Win3D_Destroy(this);
            return;
        }

        update_Own();
        ((ButtonMover)this).Update();
    }
}

public partial class MissionLogMoveFromNNWindow
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        button = create_button_control("DummyMissionLog", "interface\\NeuroNet\\icons\\NN_storystar.3db", null, null,
            null, STAR_ON_BAR, null, zero, false, false, false, false, 0, 0, 0);
        ((ButtonMover)this).Begin(0.2f);
        ((ButtonMover)this).Add(button, STAR_ON_BAR, STAR_IN_CORNER);
        set_offset(zero);
        return setup_Own(parent, param);
    }
}

public static partial class Globals
{
    public static void StoryStar_SetNewRank(uint rank)
    {
        newRank = rank;
    }

    public static void StoryStar_ForgetLastObjective()
    {
        lastObjectiveKept = false;
    }

    public static void StoryStar_RequeueLastObjective()
    {
        if (lastObjectiveKept && Objectives().empty() && Win3D_Find("MissionObjectiveWindow") == null)
        {
            Objectives().push_back(LastObjective().Clone());
        }
    }

    public static void StoryStar_ClearObjectives()
    {
        if (!keepStoryObjectives)
        {
            Objectives().clear();
            objectiveShownQueued = false;
            lastObjectiveKept = false;
        }

        if (missionObjectiveWindow != null)
        {
            Win3D_SetParent(missionObjectiveWindow, null);
            Win3D_Destroy(missionObjectiveWindow);
        }
    }

    public static void StoryStar_SetMissionMessage(FmtStr message, uint kind)
    {
        switch (kind)
        {
            case STORY_MESSAGE_START:
                CutMissionLog();
                return;

            case STORY_MESSAGE_FAILED:
            case STORY_MESSAGE_SUCCEEDED:
            case STORY_MESSAGE_FAILURE:
            case STORY_MESSAGE_SUCCESS:
                {
                    FmtStr text = new FmtStr();
                    switch (kind)
                    {
                        case STORY_MESSAGE_FAILED:
                            text.begin_mad_lib(message.strid == FmtStrIds.IDS_SPACE ? IDS_RESULT_FAILURE : message.strid);
                            break;

                        case STORY_MESSAGE_SUCCEEDED:
                            text.begin_mad_lib(message.strid == FmtStrIds.IDS_SPACE ? IDS_RESULT_SUCCESS : message.strid);
                            break;

                        case STORY_MESSAGE_FAILURE:
                            StoryStar_ClearObjectives();
                            break;

                        case STORY_MESSAGE_SUCCESS:
                            StoryStar_ClearObjectives();
                            text.begin_mad_lib(IDS_RESULT_SUCCESS);
                            break;
                    }

                    if (text.strid != 0)
                    {
                        QueueObjective(text);
                        if (kind == STORY_MESSAGE_FAILURE || kind == STORY_MESSAGE_SUCCESS)
                        {
                            LogObjective(message);
                        }
                        LogObjective(text);
                    }
                    else
                    {
                        QueueObjective(message);
                        LogObjective(message);
                    }
                }
                break;

            case STORY_MESSAGE_SHIP_LOST:
                LogObjective(message);
                break;

            default:
                if (kind == STORY_MESSAGE_OBJECTIVE || kind == STORY_MESSAGE_OBJECTIVE_HISTORY)
                {
                    QueueObjective(message);
                }
                if (kind == STORY_MESSAGE_HISTORY || kind == STORY_MESSAGE_OBJECTIVE_HISTORY)
                {
                    LogObjective(message);
                }
                return;
        }

        if (kind != STORY_MESSAGE_FAILED && kind != STORY_MESSAGE_SHIP_LOST)
        {
            return;
        }

        if (!global::Liberty.Game.Common.Globals.SinglePlayer() && Win3D_HasCapture())
        {
            openMainButton!.set_story_pending(true);
            Mouse_SetEnabled(true);
            return;
        }

        Letterbox_Set(0.0f, 3.0f);
        Mouse_SetEnabled(true);
        Mouse_SetCursor("Arrow", false);
        if (storyStar != null)
        {
            Win3D_SetParent(storyStar, null);
            Win3D_Destroy(storyStar);
            openMainButton!.close();
        }
        openMainButton!.set_story_pending(true);
        neuroNetDialogOpen = false;
        KeyMap_SendEvent(USER_STORY_STAR, false);
        neuroNetDialogOpen = true;
    }

    public static void StoryStar_SetMissionLog(MissionLogData log)
    {
        StdList<FmtStr> missionLog = MissionLog();
        if (!object.ReferenceEquals(missionLog, log.entries))
        {
            missionLog.clear();
            foreach (FmtStr entry in log.entries)
            {
                missionLog.push_back(entry.Clone());
            }
        }
        if (!keepStoryObjectives)
        {
            Objectives().clear();
            objectiveShownQueued = false;
            lastObjectiveKept = false;
        }
    }

    public static void StoryStar_ShowNextObjective()
    {
        if ((arrivalTextWindow != null && arrivalTextWindow.is_shown()) || missionObjectiveWindow != null)
        {
            quietTime = 0.0f;
            return;
        }

        StdList<FmtStr> objectives = Objectives();
        if (objectives.empty() && newRank == 0)
        {
            quietTime = (float)(quietTime + Timing_GetDelta());
            return;
        }

        if (NeuroNet_IsWindowOpen() || NavBar_IsVendorOpen() || !Mouse_IsEnabled() || neuroNetDialogOpen ||
            Timing_IsGameSuspended())
        {
            return;
        }
        if (Win3D_Find("NeuroNetMissionMessage") != null || Win3D_Find("NN_Trade") != null ||
            Win3D_Find("NN_Scanner") != null || Win3D_Find("NN_CommodityByBase") != null)
        {
            return;
        }

        if (newRank != 0)
        {
            FmtStr text = new FmtStr();
            text.begin_mad_lib(IDS_LEVEL_UP);
            text.append_int(newRank);
            newRank = 0;
            objectives.push_front(text.Clone());
            ResolveText(objectives.front());
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_GAIN_LEVEL);
        }

        MissionObjectiveWindow? window = (MissionObjectiveWindow?)
            Win3D_CreateWindow("MissionObjectiveWindow", "MissionObjectiveWindow", null, 0);
        quietTime = 0.0f;
        if (window != null)
        {
            window.show_objective();
        }
    }

    public static void StoryStar_ShowChangedObjectives()
    {
        navMapObjectivesChanged = true;
        contactListObjectivesChanged = true;
        if (missionObjectives.empty())
        {
            return;
        }

        Player_ClearWaypoints();
        int count = Player_GetObjectiveCount();
        for (int i = 0; i < count; i++)
        {
            MissionObjective? objective = Player_GetObjective(i);
            if (objective != null)
            {
                if ((objective.state & OBJECTIVE_RESET) != 0)
                {
                    StoryStar_ClearObjectives();
                }
                if ((objective.state & OBJECTIVE_LOG) != 0)
                {
                    LogObjective(objective.text);
                }
                if ((objective.state & OBJECTIVE_QUEUE) != 0)
                {
                    QueueObjective(objective.text);
                }
                objective.state &= OBJECTIVE_STATE;
            }
        }
    }
}

internal static partial class NN_StoryStar_cpp
{
    internal const uint IDS_RESULT_FAILURE = 0x412;
    internal const uint IDS_RESULT_SUCCESS = 0x4CF;
    internal const uint IDS_AWAITING_OBJECTIVE = 0x549C;
    internal const uint IDS_LEVEL_UP = 0x3D3;
    internal const uint IDS_GAME_SAVED = 0x762;
    internal const uint IDS_NO_MISSION_INFORMATION = 0x40F;
    internal const uint IDS_HEADING_FAILURE = 0x3DB;
    internal const uint IDS_HEADING_OBJECTIVE = 0x626;
    internal const uint IDS_HEADING_PERSONAL = 0x63C;
    internal const int IDS_TITLE_SINGLE_PLAYER = 0x610;
    internal const int IDS_TITLE = 0x62F;
    internal const int IDS_TIP_LOAD_AUTOSAVE = 0x320;
    internal const int IDS_TIP_LOAD_GAME = 0x321;
    internal const int IDS_TIP_MAIN_MENU = 0x322;
    internal const int IDS_TIP_MISSION = 0x323;
    internal const int IDS_TIP_LOG = 0x324;
    internal const int IDS_TIP_RESPAWN = 0x5D0;
    internal const int IDS_TIP_NEW_PLAYER = 0x5D1;
    internal const int IDS_TIP_NEW_SERVER = 0x5D2;
    internal const int IDS_LOAD_AUTOSAVE = 0x652;
    internal const int IDS_LOAD_GAME = 0x653;
    internal const int IDS_MAIN_MENU = 0x655;
    internal const int IDS_RESPAWN = 0x751;
    internal const int IDS_NEW_PLAYER = 0x5CE;
    internal const int IDS_NEW_SERVER = 0x5CF;
    internal const int IDS_MISSION = 0x628;
    internal const int IDS_LOG = 0x629;
    internal static readonly Vector STAR_ON_BAR = new(0.40800002f, 0.459f, -1.25f);
    internal static readonly Vector STAR_IN_CORNER = new(0.0f, 0.29f, -1.25f);

    internal static StdList<FmtStr>? MissionLog_log;

    internal static StdList<FmtStr> MissionLog()
    {
        MissionLog_log ??= new StdList<FmtStr>(() => new FmtStr());
        return MissionLog_log;
    }

    internal static StdList<FmtStr>? Objectives_objectives;

    internal static StdList<FmtStr> Objectives()
    {
        Objectives_objectives ??= new StdList<FmtStr>(() => new FmtStr());
        return Objectives_objectives;
    }

    internal static FmtStr? LastObjective_objective;

    internal static FmtStr LastObjective()
    {
        LastObjective_objective ??= new FmtStr();
        return LastObjective_objective;
    }

    internal static bool lastObjectiveKept = false;
    internal static bool objectiveShownQueued = false;
    internal static float quietTime = 0.0f;
    internal static uint newRank = 0;

    internal static uint ValueOf(FmtStr.Val? val)
    {
        return val!.value is uint bits ? bits : 0;
    }

    internal static void SetValue(FmtStr.Val? val, uint value)
    {
        val!.value = value;
    }

    internal static void ResolveText(FmtStr text)
    {
        for (FmtStr.Val? val = text.vals; val != null; val = val.next)
        {
            switch (val.type)
            {
                case 'S':
                    {
                        Universe.ISystem? system = Universe.get_system(ValueOf(val));
                        SetValue(val, system != null ? system.get_name() : 0);
                    }
                    break;

                case 'B':
                    {
                        Universe.IBase? @base = Universe.get_base(ValueOf(val));
                        SetValue(val, @base != null ? @base.get_name() : 0);
                    }
                    break;

                case 'G':
                    {
                        GoodInfo? good = GoodList.find_by_id(ValueOf(val));
                        SetValue(val, good != null ? (uint)good.idsName : 0);
                    }
                    break;

                case 'N':
                    if (val.value != null)
                    {
                        FmtStr.NavMarker marker = (FmtStr.NavMarker)val.value;
                        uint name = marker.idsName;
                        SetValue(val, name);
                        val.type = 'M';
                    }
                    break;

                case 'R':
                    {
                        int rep = (int)ValueOf(val);
                        FmtStr first = new FmtStr();
                        FmtStr last = new FmtStr();
                        string? name = null;
                        SetValue(val, Reputation.Vibe.GetName(rep, first, last, ref name) != 0 ? first.strid : 0);
                    }
                    break;

                case 'F':
                    {
                        uint name = Reputation.get_name(ValueOf(val));
                        SetValue(val, name == unchecked((uint)-1) ? 0 : name);
                    }
                    break;

                case 'Z':
                    {
                        Universe.IZone? zone = Universe.get_zone(ValueOf(val));
                        if (zone != null)
                        {
                            SetValue(val, zone.get_name());
                        }
                    }
                    break;

                case '!':
                    ResolveText((FmtStr)val.value!);
                    break;
            }
        }
    }

    internal static int FormatText(FmtStr text, char[] chars, int buffer, int size, bool missions)
    {
        int start = buffer;
        int end = buffer + size;
        if (text.strid == 0)
        {
            chars[buffer] = '\0';
            return 0;
        }
        chars[buffer] = '\0';

        string format = "";
        LoadResourceString(text.strid, ref format, 4096);

        bool percent = false;
        int p = 0;
        while (CRuntime.CharAt(format, p) != 0)
        {
            char c = CRuntime.CharAt(format, p++);
            if (c == '%')
            {
                percent = true;
                continue;
            }

            if (!percent)
            {
                if (end - buffer < 2)
                {
                    break;
                }
                chars[buffer++] = c;
                chars[buffer] = '\0';
                continue;
            }

            percent = false;

            char[] digits = new char[65];
            int n = 0;
            while (CRuntime.CharAt(format, p) >= '0' && CRuntime.CharAt(format, p) <= '9' && n < 64)
            {
                digits[n++] = CRuntime.CharAt(format, p++);
            }
            digits[n] = '\0';
            byte index = (byte)CRuntime._wtoi(Text.FromWide(digits));

            int variant = -1;
            if (CRuntime.CharAt(format, p) == 'v')
            {
                sbyte v = (sbyte)CRuntime.CharAt(format, p + 1);
                if (v >= '0' && v <= '9')
                {
                    p += 2;
                    variant = v - '0';
                }
            }

            FmtStr.Val? val = text.find_val(index, c);
            if (val == null)
            {
                continue;
            }

            uint value = ValueOf(val);
            switch (c)
            {
                case 'M':
                    if (missions && value != FmtStrIds.IDS_NONE)
                    {
                        AppendResourceString(chars, ref buffer, end, value);
                    }
                    break;

                case 's':
                case 'S':
                case 'B':
                case 'G':
                case 'R':
                    if (value != FmtStrIds.IDS_NONE)
                    {
                        AppendResourceString(chars, ref buffer, end, value);
                    }
                    break;

                case 'F':
                    if (variant < 0)
                    {
                        AppendResourceString(chars, ref buffer, end, value);
                    }
                    else
                    {
                        AppendResourceString(chars, ref buffer, end,
                            FmtStrIds.FACTION_COUNT * (uint)variant + value - FmtStrIds.IDS_FACTION_FIRST + FmtStrIds.IDS_FACTION_VARIANTS);
                    }
                    break;

                case 'd':
                    {
                        string number = "";
                        FormatNumber(ref number, (int)value, FmtStrIds.IDS_NUMBER_PREFIX);
                        int length = number.Length;
                        if (buffer + length < end)
                        {
                            number.CopyTo(0, chars, buffer, length);
                            chars[buffer + length] = '\0';
                            buffer += length;
                        }
                    }
                    break;

                case 'Z':
                    if (value >= FmtStrIds.MAP_GRID_CELLS)
                    {
                        if (variant < 0)
                        {
                            AppendResourceString(chars, ref buffer, end, value);
                        }
                        else
                        {
                            AppendResourceString(chars, ref buffer, end, 200 * (uint)variant + value - FmtStrIds.IDS_ZONE_FIRST + FmtStrIds.IDS_ZONE_VARIANTS);
                        }
                    }
                    else
                    {
                        uint row = ((value >> 3) & 7) + FmtStrIds.IDS_GRID_LETTERS;
                        uint column = (value & 7) + FmtStrIds.IDS_GRID_DIGITS;
                        AppendResourceString(chars, ref buffer, end, variant < 0 ? FmtStrIds.IDS_SECTOR : 200 * (uint)variant + FmtStrIds.IDS_SECTOR_VARIANTS);
                        AppendResourceString(chars, ref buffer, end, FmtStrIds.IDS_SPACE);
                        AppendResourceString(chars, ref buffer, end, column);
                        AppendResourceString(chars, ref buffer, end, row);
                    }
                    break;

                case 'I':
                    AppendResourceString(chars, ref buffer, end,
                        FmtStrIds.DESCRIPTION_COUNT * (uint)(variant > 0 ? variant : 0) + value + FmtStrIds.IDS_INSTALLATIONS);
                    break;

                case 'L':
                    AppendResourceString(chars, ref buffer, end, FmtStrIds.DESCRIPTION_COUNT * (uint)(variant > 0 ? variant : 0) + value + FmtStrIds.IDS_LOOT);
                    break;

                case '!':
                    buffer += FormatText((FmtStr)val.value!, chars, buffer, end - buffer,
                        missions);
                    break;
            }
        }

        if (buffer == end)
        {
            buffer--;
            chars[buffer] = '\0';
        }

        return buffer - start;
    }

    internal static bool SameText(FmtStr a, FmtStr b)
    {
        char[] text = new char[neuroNetBufferSize];
        char[] buffer = new char[neuroNetBufferSize];
        FormatText(a, text, 0, neuroNetBufferSize, true);
        FormatText(b, buffer, 0, neuroNetBufferSize, true);
        return string.CompareOrdinal(Text.FromWide(text), Text.FromWide(buffer)) == 0;
    }

    internal static void SendLogEntry(FmtStr? entry)
    {
        MissionLogData log = new MissionLogData();
        if (entry != null)
        {
            log.type = 1;
            log.entries.push_back(entry.Clone());
        }
        Globals.g_pServer!.SetMissionLog(clientID, log);
    }

    internal static void QueueObjective(FmtStr next)
    {
        if (next.strid == IDS_AWAITING_OBJECTIVE)
        {
            LastObjective().CopyFrom(next);
            lastObjectiveKept = true;
            return;
        }

        StdList<FmtStr> objectives = Objectives();
        if (Letterbox_IsOn())
        {
            objectives.clear();
            objectiveShownQueued = false;
        }
        FmtStr? last = objectives.empty() ? null : objectives.back();
        objectives.push_back(next.Clone());
        KnowledgeMap_LearnText(next);
        FmtStr text = objectives.back();
        ResolveText(text);
        if (last != null && SameText(text, last))
        {
            objectives.pop_back();
        }
    }

    internal static void LogObjective(FmtStr objective)
    {
        StdList<FmtStr> log = MissionLog();
        if (!log.empty() && log.front().strid == IDS_AWAITING_OBJECTIVE)
        {
            log.pop_front();
        }

        char[] buffer = new char[neuroNetBufferSize];
        FmtStr? last = null;
        foreach (FmtStr entry in log)
        {
            FormatText(entry, buffer, 0, neuroNetBufferSize, true);
            if (buffer[0] != '*')
            {
                last = entry;
                break;
            }
        }

        log.push_front(objective.Clone());
        FmtStr text = log.front();
        ResolveText(text);
        if (last != null && SameText(text, last))
        {
            log.pop_front();
            return;
        }

        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            SendLogEntry(text);
        }
    }

    internal static WINFACTORY<NeuroNetStoryStar> storyStarFactory;
    internal static WINFACTORY<MissionObjectiveWindow> objectiveFactory;
    internal static WINFACTORY<MissionLogMoveToNNWindow> moveToFactory;
    internal static WINFACTORY<MissionLogMoveFromNNWindow> moveFromFactory;
    internal static NeuroNetStoryStar? storyStar;

    internal static void CutMissionLog()
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            SendLogEntry(null);
        }

        StdList<FmtStr> log = MissionLog();
        char[] text = new char[neuroNetBufferSize];
        for (StdList<FmtStr>.Iterator it = log.begin(); it != log.end(); )
        {
            FormatText(it.Value, text, 0, neuroNetBufferSize, true);
            if (text[0] != '*')
            {
                it = log.erase(it);
            }
            else
            {
                ++it;
            }
        }

        if (global::Liberty.Game.Common.Globals.SinglePlayer())
        {
            for (StdList<FmtStr>.ReverseIterator it = log.rbegin(); it != log.rend(); ++it)
            {
                SendLogEntry(it.Value);
            }
        }

        StdList<FmtStr> objectives = Objectives();
        if (missionObjectiveWindow != null && !objectives.empty() && objectives.front().strid != IDS_LEVEL_UP)
        {
            Win3D_SetParent(missionObjectiveWindow, null);
            Win3D_Destroy(missionObjectiveWindow);
        }
        objectives.clear();
        objectiveShownQueued = false;
    }
}
