using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetStoryStar : WindowControl
{
    public const uint StoryMessageFailed = 0;
    public const uint StoryMessageSucceeded = 1;
    public const uint StoryMessageFailure = 2;
    public const uint StoryMessageSuccess = 3;
    public const uint StoryMessageShipLost = 5;
    public const uint StoryMessageObjective = 7;
    public const uint StoryMessageHistory = 8;
    public const uint StoryMessageObjectiveHistory = 9;
    public const uint StoryMessageStart = 10;

    private WindowControl? _closeButton;
    private RichTextWindow? _text;
    private int _shownEntryCount;
    private WindowControl? _reloadButton;
    private WindowControl? _loadButton;
    private WindowControl? _quitButton;
    private WindowControl? _respawnButton;
    private WindowControl? _newPlayerButton;
    private WindowControl? _newServerButton;
    private WindowControl? _missionButton;
    private TextControl? _missionText;
    private WindowControl? _logButton;
    private TextControl? _logText;
    private bool _showingMissions;
    private bool _mouseShown;
    private int _missionScroll;
    private int _logScroll;
    private int _pendingScroll;
    private bool _suspended;

    public NeuroNetStoryStar()
    {
        _closeButton = null;
        _text = null;
        _shownEntryCount = 0;
        _reloadButton = null;
        _loadButton = null;
        _quitButton = null;
        _respawnButton = null;
        _newPlayerButton = null;
        _newServerButton = null;
        _missionButton = null;
        _missionText = null;
        _logButton = null;
        _logText = null;
        _showingMissions = true;
        _mouseShown = false;
        _missionScroll = 0;
        _logScroll = 0;
        _pendingScroll = -1;
        _suspended = false;
        s_openWindow = this;
    }

    protected override void Destruct()
    {
        s_openWindow = null;
        NeuroNet.InterfaceMoving = false;
        if (_suspended)
        {
            NeuroNetPause.Resume(_mouseShown);
            _suspended = false;
            WindowManager.NeuroNetDialogOpen = false;
        }
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        NavBar.ResumePendingEntry(true);
        SetModel("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", null);
        Size.Set(Object);
        bool died = NeuroNetMainButton.Opened!.IsStoryPending();
        if (!died)
        {
            _closeButton = CreateButtonControl("StoryStarCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
                "ui_select_item", null, new Vector(0.405f, 0.239f, 0.0f), null, new Vector(0.018f, 0.018f, 0.0f), false,
                false, (int)ResourceStrings.IdsClose, 0, 0);
        }
        else
        {
            WindowManager.NeuroNetDialogOpen = true;
            _mouseShown = NeuroNetPause.Suspend();
            _suspended = true;
        }

        CreateText("StoryStarTitle", "PageHeader", new Vector(-0.42f, 0.251f, 0.0f), null, 0.851f, 0.03f, GameMode.IsSinglePlayer() ? IdsTitleSinglePlayer : IdsTitle, 1, 0, true);
        float height = died && !GameMode.IsSinglePlayer() ? 0.309f : 0.368f;
        _text = CreateRichText("StoryStarHistoryText", 0.77f, height, new Vector(-0.39f, 0.2f, 0.0f), true);
        _missionScroll = 0;
        _logScroll = 0;
        _pendingScroll = -1;

        if (died)
        {
            NeuroNet.InterfaceMoving = true;
            Vector buttonSize = new Vector(0.133f, 0.026f, 0.0f);
            if (GameMode.IsSinglePlayer())
            {
                _reloadButton = CreateButton("LoadAutosaveButton", "ui_select_item", new Vector(-0.278f, -0.21f, 0.0f),
                    buttonSize, false, IdsTipLoadAutosave, 0, 0);
                _loadButton = CreateButton("LoadSavegameButton", "ui_select_item", new Vector(0.274f, -0.21f, 0.0f),
                    buttonSize, false, IdsTipLoadGame, 0, 0);
            }
            _quitButton = CreateButton("MainMenuButton", "ui_select_item", new Vector(-0.001f, -0.21f, 0.0f), buttonSize,
                false, IdsTipMainMenu, 0, 0);
            if (!GameMode.IsSinglePlayer())
            {
                _respawnButton = CreateButton("RespawnButtonButton", "ui_select_item", new Vector(-0.278f, -0.148f, 0.0f),
                    buttonSize, false, IdsTipRespawn, 0, 0);
                _newPlayerButton = CreateButton("NewPlayerButtonButton", "ui_select_item", new Vector(-0.001f, -0.148f, 0.0f),
                    buttonSize, false, IdsTipNewPlayer, 0, 0);
                _newServerButton = CreateButton("NewServerButtonButton", "ui_select_item", new Vector(0.274f, -0.148f, 0.0f),
                    buttonSize, false, IdsTipNewServer, 0, 0);
            }

            if (GameMode.IsSinglePlayer())
            {
                CreateText("LoadAutosaveText", "ButtonText", new Vector(-0.409f, -0.19f, 0.0f), null, 0.262f,
                    0.03f, IdsLoadAutosave, 1, 0, true);
                CreateText("LoadSavegameText", "ButtonText", new Vector(0.143f, -0.19f, 0.0f), null, 0.262f,
                    0.03f, IdsLoadGame, 1, 0, true);
            }
            CreateText("MainMenuText", "ButtonText", new Vector(-0.13f, -0.19f, 0.0f), null, 0.262f, 0.03f,
                IdsMainMenu, 1, 0, true);
            if (!GameMode.IsSinglePlayer())
            {
                CreateText("RespawnTextText", "ButtonText", new Vector(-0.409f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, IdsRespawn, 1, 0, true);
                CreateText("NewPlayerTextText", "ButtonText", new Vector(-0.13f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, IdsNewPlayer, 1, 0, true);
                CreateText("NewServerTextText", "ButtonText", new Vector(0.143f, -0.128f, 0.0f), null,
                    0.262f, 0.03f, IdsNewServer, 1, 0, true);
            }
        }
        else if (GameMode.IsSinglePlayer())
        {
            _missionButton = CreateButton("MissionButton", "ui_select_item", new Vector(-0.203f, -0.21f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsTipMission, 0, 0);
            _missionText = CreateText("MissionText", "ButtonText", new Vector(-0.334f, -0.188f, 0.0f), null, 0.266f, 0.03f,
                IdsMission, 1, 0, true);
            _logButton = CreateButton("LogButton", "ui_select_item", new Vector(0.201f, -0.21f, 0.0f),
                new Vector(0.133f, 0.026f, 0.0f), false, IdsTipLog, 0, 0);
            _logText = CreateText("LogText", "ButtonText", new Vector(0.068f, -0.188f, 0.0f), null, 0.268f, 0.03f, IdsLog, 1, 0, true);
        }

        if (Player.MissionObjectivesById.Count == 0 && !NeuroNetMainButton.Opened.IsStoryPending() && GameMode.IsSinglePlayer())
        {
            _showingMissions = false;
            Select(false);
        }
        else
        {
            Select(true);
        }

        SetOffset(new Vector(0.0f, 0.0f, 0.0f));
        Hide();
        return base.Setup(parent, argument);
    }

    private void Select(bool missions)
    {
        int horizontalScroll = 0;
        int verticalScroll = 0;
        _text!.GetScroll(ref horizontalScroll, ref verticalScroll);
        if (_showingMissions)
        {
            _missionScroll = verticalScroll;
        }
        else
        {
            _logScroll = verticalScroll;
        }
        _showingMissions = missions;
        _pendingScroll = missions ? _missionScroll : _logScroll;
        if (_missionButton != null && _logButton != null)
        {
            _missionButton.SetSelected(missions);
            _missionText!.SetSelected(missions);
            _logButton.SetSelected(!missions);
            _logText!.SetSelected(!missions);
        }
        UpdateLog();
    }

    private void UpdateLog()
    {
        _text!.Clear();
        RenderDisplayList list = new RenderDisplayList();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        List<FormattedText> log = MissionLog();
        _shownEntryCount = log.Count;
        if (_shownEntryCount == 0)
        {
            RichText.ReadInfocard(IdsNoMissionInformation, list);
        }
        else
        {
            char[] storyText = new char[NeuroNet.BufferSize];
            char[] storyBuffer = new char[NeuroNet.BufferSize];
            bool notFirst = false;
            bool currentObjectiveFound = false;
            foreach (FormattedText entry in log)
            {
                FormatText(entry, storyText, 0, NeuroNet.BufferSize, true);
                string fullText = TextOf(storyText, 0);
                string line = fullText;
                if (_showingMissions)
                {
                    if (line.StartsWith('*'))
                    {
                        continue;
                    }

                    bool isCurrentObjective = false;
                    if (!currentObjectiveFound)
                    {
                        int half = NeuroNet.BufferSize / 2;
                        int count = Player.GetObjectiveCount();
                        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
                        {
                            MissionObjective? objective = Player.GetObjective(objectiveIndex);
                            if (objective == null)
                            {
                                continue;
                            }

                            FormattedText objectiveText = objective.Text.Clone();
                            ResolveText(objectiveText);
                            FormatText(objectiveText, storyBuffer, 0, half, false);
                            FormatText(entry, storyBuffer, half, half, false);
                            if (string.Equals(TextOf(storyBuffer, half), TextOf(storyBuffer, 0), StringComparison.Ordinal))
                            {
                                currentObjectiveFound = true;
                                isCurrentObjective = true;
                                break;
                            }
                        }
                    }
                    list.Nodes.Add(new RdlEntry(new StyleNode(isCurrentObjective ? RichTextStyle.Highlight : RichTextStyle.Text)));
                }
                else
                {
                    if (!line.StartsWith('*'))
                    {
                        continue;
                    }
                    line = line.Substring(1);
                }

                if (notFirst)
                {
                    RichText.Read("\n\n", 2, list, false);
                }

                bool isDeathMessage = entry.StringId == ResourceStrings.IdsYouAreDead;
                if (isDeathMessage)
                {
                    list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Highlight)));
                }

                if (fullText.IndexOf(':') < 0 && !isDeathMessage)
                {
                    uint heading = IdsHeadingPersonal;
                    if (_showingMissions)
                    {
                        bool first = NeuroNetMainButton.Opened!.IsStoryPending() && !notFirst;
                        heading = first ? IdsHeadingFailure : IdsHeadingObjective;
                    }
                    string headed = "";
                    ResourceStrings.Load(heading, ref headed, NeuroNet.BufferSize);
                    headed += line;
                    RichText.Read(headed, (uint)headed.Length, list, false);
                }
                else
                {
                    RichText.Read(line, (uint)line.Length, list, false);
                }
                notFirst = true;
            }
        }
        _text.Append(list);
        list.Delete();
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        if (command == WindowCommand.Show)
        {
            if (Parent != null)
            {
                MoveTo(Parent.Transform.Translation);
            }
            Show();
            return true;
        }

        if (command == WindowCommand.Hide)
        {
            WindowManager.SetParent(this, null);
            WindowManager.Destroy(this);
            return true;
        }

        return false;
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message != ControlNotification.Clicked)
        {
            return false;
        }

        global::System.Func<WindowControl?, bool> isSender = (WindowControl? control) =>
        {
            return sender == control;
        };
        global::System.Action closeWindow = () =>
        {
            NeuroNet.CloseWindow();
            NavBar.ResumePendingEntry(true);
        };

        if (isSender(_closeButton))
        {
            closeWindow();
            return true;
        }

        if (isSender(_missionButton))
        {
            Select(true);
            return true;
        }

        if (isSender(_logButton))
        {
            Select(false);
            return true;
        }

        if (isSender(_reloadButton))
        {
            closeWindow();
            Reload();
            return true;
        }

        if (isSender(_loadButton))
        {
            closeWindow();
            NeuroNetLoadSave.Open(NeuroNetLoadSave.ModeStoryLoad);
            return true;
        }

        if (isSender(_quitButton))
        {
            closeWindow();
            ClientMain.RequestReturnToIntro();
            return true;
        }

        if (isSender(_respawnButton))
        {
            closeWindow();
            NeuroNet.KeepStoryObjectives = true;
            Intro.SetReturnMode(Intro.ReturnRespawn);
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            return true;
        }

        if (isSender(_newPlayerButton))
        {
            closeWindow();
            Intro.SetReturnMode(Intro.ReturnCharacters);
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            return true;
        }

        if (isSender(_newServerButton))
        {
            closeWindow();
            ListServer.Disconnect();
            Intro.SetReturnMode(Intro.ReturnServerList);
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            return true;
        }

        return false;
    }

    private void Reload()
    {
        if (!GameMode.IsSinglePlayer())
        {
            Intro.SetReturnMode(Intro.ReturnRespawn);
            KeyMap.SendEvent(UserCommand.ExitGame, false);
            return;
        }

        CharacterId id = new CharacterId();
        if (LoginManager.Instance.RequestCharacters() == 1)
        {
            int count = LoginManager.Instance.GetCharacterCount();
            for (int characterIndex = 0; characterIndex < count; characterIndex++)
            {
                CharacterSet.CharacterInfo? character = LoginManager.Instance.GetCharacter(characterIndex);
                if (character!.IsAutoSave)
                {
                    id = character.Id;
                    break;
                }
            }
        }
        else
        {
            GameLog.Error("Failed to retrieve available save games");
        }

        if (id.IsValid())
        {
            ClientMain.SetCharacter(id, true);
            return;
        }

        GameLog.Error("Failed to find character to reload");
        NeuroNetLoadSave.Open(NeuroNetLoadSave.ModeStoryLoad);
    }

    public override void Draw()
    {
        base.Draw();
        if (_pendingScroll >= 0)
        {
            _text!.SetScroll(0, _pendingScroll);
            _pendingScroll = -1;
        }
    }

    public override void Update()
    {
        UpdateOwn();
        if (_shownEntryCount != MissionLog().Count)
        {
            UpdateLog();
        }
    }

    public static void SetNewRank(uint rank)
    {
        s_newRank = rank;
    }

    public static void ForgetLastObjective()
    {
        s_lastObjectiveKept = false;
    }

    public static void RequeueLastObjective()
    {
        if (s_lastObjectiveKept && Objectives().Count == 0 && WindowManager.Find("MissionObjectiveWindow") == null)
        {
            Objectives().Add(LastObjective().Clone());
        }
    }

    public static void ClearObjectives()
    {
        if (!NeuroNet.KeepStoryObjectives)
        {
            Objectives().Clear();
            s_objectiveShownQueued = false;
            s_lastObjectiveKept = false;
        }

        if (MissionObjectiveWindow.Instance != null)
        {
            WindowManager.SetParent(MissionObjectiveWindow.Instance, null);
            WindowManager.Destroy(MissionObjectiveWindow.Instance);
        }
    }

    public static void SetMissionMessage(FormattedText message, uint kind)
    {
        switch (kind)
        {
            case StoryMessageStart:
                CutMissionLog();
                return;

            case StoryMessageFailed:
            case StoryMessageSucceeded:
            case StoryMessageFailure:
            case StoryMessageSuccess:
                {
                    FormattedText text = new FormattedText();
                    switch (kind)
                    {
                        case StoryMessageFailed:
                            text.BeginMadLib(message.StringId == FormattedStringIds.IdsSpace ? IdsResultFailure : message.StringId);
                            break;

                        case StoryMessageSucceeded:
                            text.BeginMadLib(message.StringId == FormattedStringIds.IdsSpace ? IdsResultSuccess : message.StringId);
                            break;

                        case StoryMessageFailure:
                            ClearObjectives();
                            break;

                        case StoryMessageSuccess:
                            ClearObjectives();
                            text.BeginMadLib(IdsResultSuccess);
                            break;
                    }

                    if (text.StringId != 0)
                    {
                        QueueObjective(text);
                        if (kind == StoryMessageFailure || kind == StoryMessageSuccess)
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

            case StoryMessageShipLost:
                LogObjective(message);
                break;

            default:
                if (kind == StoryMessageObjective || kind == StoryMessageObjectiveHistory)
                {
                    QueueObjective(message);
                }
                if (kind == StoryMessageHistory || kind == StoryMessageObjectiveHistory)
                {
                    LogObjective(message);
                }
                return;
        }

        if (kind != StoryMessageFailed && kind != StoryMessageShipLost)
        {
            return;
        }

        if (!GameMode.IsSinglePlayer() && WindowManager.HasCapture())
        {
            NeuroNetMainButton.Opened!.SetStoryPending(true);
            Mouse.SetEnabled(true);
            return;
        }

        Letterbox.Set(0.0f, 3.0f);
        Mouse.SetEnabled(true);
        Mouse.SetCursor("Arrow", false);
        if (s_openWindow != null)
        {
            WindowManager.SetParent(s_openWindow, null);
            WindowManager.Destroy(s_openWindow);
            NeuroNetMainButton.Opened!.Close();
        }
        NeuroNetMainButton.Opened!.SetStoryPending(true);
        WindowManager.NeuroNetDialogOpen = false;
        KeyMap.SendEvent(UserCommand.StoryStar, false);
        WindowManager.NeuroNetDialogOpen = true;
    }

    public static void SetMissionLog(MissionLogData log)
    {
        List<FormattedText> missionLog = MissionLog();
        missionLog.Clear();
        foreach (FormattedText entry in log.Entries)
        {
            missionLog.Add(entry.Clone());
        }
        if (!NeuroNet.KeepStoryObjectives)
        {
            Objectives().Clear();
            s_objectiveShownQueued = false;
            s_lastObjectiveKept = false;
        }
    }

    public static void ShowNextObjective()
    {
        if ((NeuroNetArrivalText.Window != null && NeuroNetArrivalText.Window.IsShown()) || MissionObjectiveWindow.Instance != null)
        {
            s_quietTime = 0.0f;
            return;
        }

        List<FormattedText> objectives = Objectives();
        if (objectives.Count == 0 && s_newRank == 0)
        {
            s_quietTime = (float)(s_quietTime + FrameTiming.GetDelta());
            return;
        }

        if (NeuroNet.IsWindowOpen() || NavBar.IsVendorOpen() || !Mouse.IsEnabled() || WindowManager.NeuroNetDialogOpen ||
            FrameTiming.IsGameSuspended())
        {
            return;
        }
        if (WindowManager.Find("NeuroNetMissionMessage") != null || WindowManager.Find("NN_Trade") != null ||
            WindowManager.Find("NN_Scanner") != null || WindowManager.Find("NN_CommodityByBase") != null)
        {
            return;
        }

        if (s_newRank != 0)
        {
            FormattedText text = new FormattedText();
            text.BeginMadLib(IdsLevelUp);
            text.AppendInt(s_newRank);
            s_newRank = 0;
            FormattedText queued = text.Clone();
            objectives.Insert(0, queued);
            ResolveText(queued);
            InterfaceSound.PlayOrRestart(InterfaceSound.GainLevel);
        }

        MissionObjectiveWindow? window = (MissionObjectiveWindow?)
            WindowManager.CreateWindow("MissionObjectiveWindow", "MissionObjectiveWindow", null, null);
        s_quietTime = 0.0f;
        if (window != null)
        {
            window.ShowObjective();
        }
    }

    public static void ShowChangedObjectives()
    {
        NeuroNetNavMap.ObjectivesChanged = true;
        HudContactList.ObjectivesChanged = true;
        if (Player.MissionObjectivesById.Count == 0)
        {
            return;
        }

        Player.ClearWaypoints();
        int count = Player.GetObjectiveCount();
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            MissionObjective? objective = Player.GetObjective(objectiveIndex);
            if (objective != null)
            {
                if ((objective.State & Player.ObjectiveQueueResetFlag) != 0)
                {
                    ClearObjectives();
                }
                if ((objective.State & Player.ObjectiveLoggedFlag) != 0)
                {
                    LogObjective(objective.Text);
                }
                if ((objective.State & Player.ObjectiveQueuedFlag) != 0)
                {
                    QueueObjective(objective.Text);
                }
                objective.State &= Player.ObjectiveStateMask;
            }
        }
    }

    internal const uint IdsResultFailure = 0x412;
    internal const uint IdsResultSuccess = 0x4CF;
    internal const uint IdsAwaitingObjective = 0x549C;
    internal const uint IdsLevelUp = 0x3D3;
    internal const uint IdsGameSaved = 0x762;
    internal const uint IdsNoMissionInformation = 0x40F;
    internal const uint IdsHeadingFailure = 0x3DB;
    internal const uint IdsHeadingObjective = 0x626;
    internal const uint IdsHeadingPersonal = 0x63C;
    internal const int IdsTitleSinglePlayer = 0x610;
    internal const int IdsTitle = 0x62F;
    internal const int IdsTipLoadAutosave = 0x320;
    internal const int IdsTipLoadGame = 0x321;
    internal const int IdsTipMainMenu = 0x322;
    internal const int IdsTipMission = 0x323;
    internal const int IdsTipLog = 0x324;
    internal const int IdsTipRespawn = 0x5D0;
    internal const int IdsTipNewPlayer = 0x5D1;
    internal const int IdsTipNewServer = 0x5D2;
    internal const int IdsLoadAutosave = 0x652;
    internal const int IdsLoadGame = 0x653;
    internal const int IdsMainMenu = 0x655;
    internal const int IdsRespawn = 0x751;
    internal const int IdsNewPlayer = 0x5CE;
    internal const int IdsNewServer = 0x5CF;
    internal const int IdsMission = 0x628;
    internal const int IdsLog = 0x629;
    internal static readonly Vector s_starOnBar = new(0.40800002f, 0.459f, -1.25f);
    internal static readonly Vector s_starInCorner = new(0.0f, 0.29f, -1.25f);
    internal static List<FormattedText>? s_missionLog;

    internal static List<FormattedText> MissionLog()
    {
        s_missionLog ??= [];
        return s_missionLog;
    }

    internal static List<FormattedText>? s_objectives;

    internal static List<FormattedText> Objectives()
    {
        s_objectives ??= [];
        return s_objectives;
    }

    internal static FormattedText? s_lastObjective;

    internal static FormattedText LastObjective()
    {
        s_lastObjective ??= new FormattedText();
        return s_lastObjective;
    }

    internal static bool s_lastObjectiveKept = false;
    internal static bool s_objectiveShownQueued = false;
    internal static float s_quietTime = 0.0f;
    internal static uint s_newRank = 0;

    internal static uint ValueOf(FormattedText.Argument? formatValue)
    {
        return formatValue!.Value is uint bits ? bits : 0;
    }

    internal static void SetValue(FormattedText.Argument? formatValue, uint value)
    {
        formatValue!.Value = value;
    }

    internal static void ResolveText(FormattedText text)
    {
        for (FormattedText.Argument? formatValue = text.Arguments; formatValue != null; formatValue = formatValue.Next)
        {
            switch (formatValue.Type)
            {
                case 'S':
                    {
                        Universe.StarSystem? system = Universe.GetSystem(ValueOf(formatValue));
                        SetValue(formatValue, system != null ? system.GetName() : 0);
                    }
                    break;

                case 'B':
                    {
                        Universe.Base? @base = Universe.GetBase(ValueOf(formatValue));
                        SetValue(formatValue, @base != null ? @base.GetName() : 0);
                    }
                    break;

                case 'G':
                    {
                        GoodInfo? good = GoodList.FindById(ValueOf(formatValue));
                        SetValue(formatValue, good != null ? (uint)good.IdsName : 0);
                    }
                    break;

                case 'N':
                    if (formatValue.Value != null)
                    {
                        FormattedText.NavigationMarker marker = (FormattedText.NavigationMarker)formatValue.Value;
                        uint name = marker.IdsName;
                        SetValue(formatValue, name);
                        formatValue.Type = 'M';
                    }
                    break;

                case 'R':
                    {
                        int reputationId = (int)ValueOf(formatValue);
                        FormattedText first = new FormattedText();
                        FormattedText last = new FormattedText();
                        string? name = null;
                        SetValue(formatValue, Reputation.Vibe.GetName(reputationId, first, last, ref name) != 0 ? first.StringId : 0);
                    }
                    break;

                case 'F':
                    {
                        uint name = Reputation.GetName(ValueOf(formatValue));
                        SetValue(formatValue, name == unchecked((uint)-1) ? 0 : name);
                    }
                    break;

                case 'Z':
                    {
                        Universe.Zone? zone = Universe.GetZone(ValueOf(formatValue));
                        if (zone != null)
                        {
                            SetValue(formatValue, zone.GetName());
                        }
                    }
                    break;

                case '!':
                    ResolveText((FormattedText)formatValue.Value!);
                    break;
            }
        }
    }

    internal static int FormatText(FormattedText text, char[] chars, int position, int size, bool includeMarkerNames)
    {
        int start = position;
        int end = position + size;
        if (text.StringId == 0)
        {
            chars[position] = '\0';
            return 0;
        }
        chars[position] = '\0';

        string format = "";
        ResourceStrings.Load(text.StringId, ref format, 4096);

        char FormatCharacterAt(int index) => index < format.Length ? format[index] : '\0';

        bool afterPercent = false;
        int formatIndex = 0;
        while (FormatCharacterAt(formatIndex) != 0)
        {
            char character = FormatCharacterAt(formatIndex++);
            if (character == '%')
            {
                afterPercent = true;
                continue;
            }

            if (!afterPercent)
            {
                if (end - position < 2)
                {
                    break;
                }
                chars[position++] = character;
                chars[position] = '\0';
                continue;
            }

            afterPercent = false;

            int digitsStart = formatIndex;
            while (char.IsAsciiDigit(FormatCharacterAt(formatIndex)) && formatIndex - digitsStart < 64)
            {
                formatIndex++;
            }
            byte argumentIndex = (byte)LeadingNumber.Integer(format[digitsStart..formatIndex]);

            int variant = -1;
            if (FormatCharacterAt(formatIndex) == 'v')
            {
                sbyte variantDigit = (sbyte)FormatCharacterAt(formatIndex + 1);
                if (variantDigit >= '0' && variantDigit <= '9')
                {
                    formatIndex += 2;
                    variant = variantDigit - '0';
                }
            }

            FormattedText.Argument? formatValue = text.FindArgument(argumentIndex, character);
            if (formatValue == null)
            {
                continue;
            }

            uint value = ValueOf(formatValue);
            switch (character)
            {
                case 'M':
                    if (includeMarkerNames && value != FormattedStringIds.IdsNone)
                    {
                        ResourceStrings.Append(chars, ref position, end, value);
                    }
                    break;

                case 's':
                case 'S':
                case 'B':
                case 'G':
                case 'R':
                    if (value != FormattedStringIds.IdsNone)
                    {
                        ResourceStrings.Append(chars, ref position, end, value);
                    }
                    break;

                case 'F':
                    if (variant < 0)
                    {
                        ResourceStrings.Append(chars, ref position, end, value);
                    }
                    else
                    {
                        ResourceStrings.Append(chars, ref position, end,
                            FormattedStringIds.FactionCount * (uint)variant + value - FormattedStringIds.IdsFactionFirst + FormattedStringIds.IdsFactionVariants);
                    }
                    break;

                case 'd':
                    {
                        string number = "";
                        NeuroNetInventory.FormatNumber(ref number, (int)value, FormattedStringIds.IdsNumberPrefix);
                        int length = number.Length;
                        if (position + length < end)
                        {
                            number.CopyTo(0, chars, position, length);
                            chars[position + length] = '\0';
                            position += length;
                        }
                    }
                    break;

                case 'Z':
                    if (value >= FormattedStringIds.MapGridCells)
                    {
                        if (variant < 0)
                        {
                            ResourceStrings.Append(chars, ref position, end, value);
                        }
                        else
                        {
                            ResourceStrings.Append(chars, ref position, end, 200 * (uint)variant + value - FormattedStringIds.IdsZoneFirst + FormattedStringIds.IdsZoneVariants);
                        }
                    }
                    else
                    {
                        uint row = ((value >> 3) & 7) + FormattedStringIds.IdsGridLetters;
                        uint column = (value & 7) + FormattedStringIds.IdsGridDigits;
                        ResourceStrings.Append(chars, ref position, end, variant < 0 ? FormattedStringIds.IdsSector : 200 * (uint)variant + FormattedStringIds.IdsSectorVariants);
                        ResourceStrings.Append(chars, ref position, end, FormattedStringIds.IdsSpace);
                        ResourceStrings.Append(chars, ref position, end, column);
                        ResourceStrings.Append(chars, ref position, end, row);
                    }
                    break;

                case 'I':
                    ResourceStrings.Append(chars, ref position, end,
                        FormattedStringIds.DescriptionCount * (uint)(variant > 0 ? variant : 0) + value + FormattedStringIds.IdsInstallations);
                    break;

                case 'L':
                    ResourceStrings.Append(chars, ref position, end, FormattedStringIds.DescriptionCount * (uint)(variant > 0 ? variant : 0) + value + FormattedStringIds.IdsLoot);
                    break;

                case '!':
                    position += FormatText((FormattedText)formatValue.Value!, chars, position, end - position,
                        includeMarkerNames);
                    break;
            }
        }

        if (position == end)
        {
            position--;
            chars[position] = '\0';
        }

        return position - start;
    }

    internal static string TextOf(char[] chars, int start)
    {
        int end = Array.IndexOf(chars, '\0', start);
        return new string(chars, start, (end < 0 ? chars.Length : end) - start);
    }

    internal static bool SameText(FormattedText left, FormattedText right)
    {
        char[] leftText = new char[NeuroNet.BufferSize];
        char[] rightText = new char[NeuroNet.BufferSize];
        FormatText(left, leftText, 0, NeuroNet.BufferSize, true);
        FormatText(right, rightText, 0, NeuroNet.BufferSize, true);
        return string.Equals(TextOf(leftText, 0), TextOf(rightText, 0), StringComparison.Ordinal);
    }

    internal static void SendLogEntry(FormattedText? entry)
    {
        MissionLogData log = new MissionLogData();
        if (entry != null)
        {
            log.Type = 1;
            log.Entries.Add(entry.Clone());
        }
        ClientMain.Server!.SetMissionLog(Player.ClientId, log);
    }

    internal static void QueueObjective(FormattedText next)
    {
        if (next.StringId == IdsAwaitingObjective)
        {
            LastObjective().CopyFrom(next);
            s_lastObjectiveKept = true;
            return;
        }

        List<FormattedText> objectives = Objectives();
        if (Letterbox.IsOn())
        {
            objectives.Clear();
            s_objectiveShownQueued = false;
        }
        FormattedText? last = objectives.Count == 0 ? null : objectives[^1];
        FormattedText text = next.Clone();
        objectives.Add(text);
        KnowledgeMap.LearnText(next);
        ResolveText(text);
        if (last != null && SameText(text, last))
        {
            objectives.RemoveAt(objectives.Count - 1);
        }
    }

    internal static void LogObjective(FormattedText objective)
    {
        List<FormattedText> log = MissionLog();
        if (log.Count != 0 && log[0].StringId == IdsAwaitingObjective)
        {
            log.RemoveAt(0);
        }

        char[] buffer = new char[NeuroNet.BufferSize];
        FormattedText? last = null;
        foreach (FormattedText entry in log)
        {
            FormatText(entry, buffer, 0, NeuroNet.BufferSize, true);
            if (buffer[0] != '*')
            {
                last = entry;
                break;
            }
        }

        FormattedText text = objective.Clone();
        log.Insert(0, text);
        ResolveText(text);
        if (last != null && SameText(text, last))
        {
            log.RemoveAt(0);
            return;
        }

        if (GameMode.IsSinglePlayer())
        {
            SendLogEntry(text);
        }
    }

    internal static NeuroNetStoryStar? s_openWindow;

    internal static void CutMissionLog()
    {
        if (GameMode.IsSinglePlayer())
        {
            SendLogEntry(null);
        }

        List<FormattedText> log = MissionLog();
        char[] text = new char[NeuroNet.BufferSize];
        log.RemoveAll(entry =>
        {
            FormatText(entry, text, 0, NeuroNet.BufferSize, true);
            return text[0] != '*';
        });

        if (GameMode.IsSinglePlayer())
        {
            for (int entryIndex = log.Count - 1; entryIndex >= 0; entryIndex--)
            {
                SendLogEntry(log[entryIndex]);
            }
        }

        List<FormattedText> objectives = Objectives();
        if (MissionObjectiveWindow.Instance != null && objectives.Count != 0 && objectives[0].StringId != IdsLevelUp)
        {
            WindowManager.SetParent(MissionObjectiveWindow.Instance, null);
            WindowManager.Destroy(MissionObjectiveWindow.Instance);
        }
        objectives.Clear();
        s_objectiveShownQueued = false;
    }
}
