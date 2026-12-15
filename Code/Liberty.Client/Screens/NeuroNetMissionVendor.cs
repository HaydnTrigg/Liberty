using System;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Game.Common;
using Liberty.Game.Server;

namespace Liberty.Client.Screens;

public class NeuroNetMissionVendor : WindowControl, Event.IHandler
{
    public void ClearVideo()
    {
        VideoName = "";
        VideoMaterial.Reset();
    }

    public void ReleaseVideo()
    {
        VideoMaterial.Release();
        ClearVideo();
    }

    public new Vector Position;
    public bool MissionAccepted;
    public int MaterialLibrary;
    public string VideoName = "";
    public SwappedMaterial VideoMaterial = new();
    public int FirstRow;
    public int SelectedMission;
    public FormattedText ServerAnswer = new();
    public MissionVendorProperties[] Missions = [];
    public int MissionCount;
    public string[] MissionTypeIcons = [];
    public ButtonControl? CloseButton;
    public int HoverRow;
    public int SelectedRow;
    public bool NoMissions;

    public static MissionVendorEmptyReason EmptyReason = MissionVendorEmptyReason.HasOffers;

    private MissionBoard? _board;
    private MissionBoard Board => _board ?? throw new InvalidOperationException("The job board has no mission list.");

    public NeuroNetMissionVendor()
    {
        MissionAccepted = false;
        MaterialLibrary = -1;
        FirstRow = 0;
        SelectedMission = 0;
        MissionCount = 0;
        ClearVideo();
        HoverRow = -1;
        SelectedRow = 0;
        NoMissions = false;
    }

    protected override void Destruct()
    {
        ServerAnswer.Destroy();
        for (int missionIndex = Missions.Length - 1; missionIndex >= 0; missionIndex--)
        {
            Missions[missionIndex].Delete();
        }
        ReleaseVideo();
        RenderHost.Batcher.FreeLibrary((uint)MaterialLibrary);
        MaterialLibrary = -1;
        ServerAnswer.Delete();
        VideoMaterial.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        Size = new Vector(0.43f, 0.3f, 0.0f);
        MouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
        Position = new Vector(0.0f, -0.1f, -1.498f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        StaticControl background = CreateStatic("MissionVendorBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp",
            Position, null, zero, false, false, false, true, true, false, 0);
        CloseButton = CreateButtonControl("MissionVendorCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, Position + new Vector(0.584f, 0.455f, 0.0f), null, new Vector(0.025f, 0.025f, 0.0f),
            false, false, IdsCloseTip, StringId.None, UserCommand.None);
        CreateText("MissionVendorTitle", "PageHeader", Position + new Vector(-0.6f, 0.486f, 0.0f), null, 1.2f,
            0.03f, IdsTitle, TextAlignment.Center, StringId.None, true);

        BaseId @base = LocationController.Instance.RequiredCurrentRoom.Base;
        MirrorDatabase<MissionVendorProperties> list = LocationController.Instance.GetMissions(@base);
        if (list.Count() == 0)
        {
            NoMissions = true;
            StringId ids = StringId.None;
            if (Player.GetShipArchetype() == ArchetypeId.None)
            {
                ids = IdsEmptyNoShip;
            }
            else
            {
                switch (EmptyReason)
                {
                    case MissionVendorEmptyReason.NoFaction:
                        ids = IdsEmptyReason1;
                        break;
                    case MissionVendorEmptyReason.NoDifficulty:
                        ids = IdsEmptyReason2;
                        break;
                    case MissionVendorEmptyReason.NotCreated:
                        ids = IdsEmptyReason3;
                        break;
                    case MissionVendorEmptyReason.HasOffers:
                    case MissionVendorEmptyReason.Failed:
                        ids = IdsEmpty;
                        break;
                }
            }
            CreateText("MissionVendorNoMissions", "SubHeader", new Vector(-0.54f, -0.01f, Position.Z), null, 1.055f,
                0.03f, ids, TextAlignment.Center, StringId.None, true);
            ((Event.IHandler)this).AddCancel();
            return base.Setup(parent, setup);
        }

        _board = new MissionBoard(this, background);
        ZOrder = NeuroNet.OrderControls;

        MissionTypeIcons = [.. s_missionIcons];

        BuildList();
        SelectMission();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, setup);
    }

    public override void CloseVendorWindow()
    {
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == _board?.Scroll && value != FirstRow)
                {
                    FirstRow = value;
                    Refresh();
                }
                return false;

            case ControlNotification.MouseEnter:
            case ControlNotification.MouseLeave:
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (message == ControlNotification.MouseEnter)
                    {
                        HoverRow = FirstRow + rowIndex;
                    }
                    else if (HoverRow == FirstRow + rowIndex)
                    {
                        HoverRow = -1;
                    }
                    if (_board is { } board
                        && (sender == board.RowIconFrames[rowIndex] || sender == board.RowBoxes[rowIndex]))
                    {
                        if (sender != board.RowIconFrames[rowIndex])
                        {
                            board.RowIconFrames[rowIndex].HandleMessage(message, null, 0);
                        }
                        if (sender != board.RowBoxes[rowIndex])
                        {
                            board.RowBoxes[rowIndex].HandleMessage(message, null, 0);
                        }
                        return false;
                    }
                }
                return false;

            case ControlNotification.Clicked:
                if (sender == CloseButton)
                {
                    Close();
                    return false;
                }
                if (sender == _board?.AcceptButton)
                {
                    if (SelectedMission >= 0)
                    {
                        MissionVendorProperties mission = Missions[SelectedMission];
                        ClientMain.Server.MissionResponse(mission.OfferId, mission.ResponseType, true, Player.ClientId);
                    }
                    return false;
                }

                SelectedRow = -1;
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (_board is { } board
                        && (sender == board.RowIconFrames[rowIndex] || sender == board.RowBoxes[rowIndex]))
                    {
                        SelectedRow = rowIndex;
                        break;
                    }
                }
                SelectedMission = FirstRow + SelectedRow;
                SelectMission();
                return false;
        }
        return false;
    }

    public void Close()
    {
        NavBar.ResumePendingEntry(false);
        WindowManager.Destroy(this);
    }

    public void BuildList()
    {
        MirrorDatabase<MissionVendorProperties> list = LocationController.Instance.GetMissions(LocationController.Instance.CurrentBase);
        int count = list.Count();
        Missions = Arrays.New<MissionVendorProperties>(count);
        MissionCount = count;
        for (int missionIndex = 0; missionIndex < count; missionIndex++)
        {
            Missions[missionIndex].CopyFrom(list.Records[missionIndex]);
        }
        FirstRow = 0;
        SelectedMission = 0;
        Board.Scroll.SetScrollRange(0, MissionCount - 1);
    }

    public void Refresh()
    {
        string buffer = "";
        int row = 0;

        for (int missionIndex = FirstRow; missionIndex < MissionCount; missionIndex++)
        {
            MissionVendorProperties mission = Missions[missionIndex];
            Board.RowIcons[row].Active = true;
            Board.RowIconFrames[row].Active = true;
            Board.RowBoxes[row].Active = true;
            Board.RowDestinations[row].Active = true;
            Board.RowTitles[row].Active = true;
            Board.RowRewards[row].Active = true;
            Board.RowIcons[row].Show();
            Board.RowIconFrames[row].Show();
            Board.RowBoxes[row].Show();
            Board.RowDestinations[row].Show();
            Board.RowTitles[row].Show();
            Board.RowRewards[row].Show();

            string iconName = NoMissionIcon;
            StringId tip = StringId.None;
            if ((uint)mission.MissionType < (uint)MissionTypeIcons.Length)
            {
                iconName = MissionTypeIcons[(int)mission.MissionType];
                tip = FormattedStringIds.IdsMissionTitle + (uint)mission.MissionType;
            }
            Board.RowIcons[row].SetModel(iconName, null);
            Board.RowIconFrames[row].SetToolTip(tip);
            Board.RowBoxes[row].SetToolTip(tip);

            mission.Destination.Format(ref buffer, 1024);
            Board.RowDestinations[row].ReplaceText(buffer);
            mission.Title.Format(ref buffer, 1024);
            Board.RowTitles[row].ReplaceText(buffer);
            FormatReward(mission, ref buffer, 1024);
            Board.RowRewards[row].ReplaceText(buffer);

            bool shown = missionIndex == SelectedMission;
            Board.RowIconFrames[row].SetSelected(shown);
            Board.RowBoxes[row].SetSelected(shown);

            if (++row >= RowCount)
            {
                break;
            }
        }

        for (; row < RowCount; row++)
        {
            Board.RowIcons[row].Active = false;
            Board.RowIconFrames[row].Active = false;
            Board.RowBoxes[row].Active = false;
            Board.RowDestinations[row].Active = false;
            Board.RowTitles[row].Active = false;
            Board.RowRewards[row].Active = false;
            Board.RowIcons[row].Hide();
            Board.RowIconFrames[row].Hide();
            Board.RowBoxes[row].Hide();
            Board.RowDestinations[row].Hide();
            Board.RowTitles[row].Hide();
            Board.RowRewards[row].Hide();
            Board.RowIcons[row].SetModel(NoMissionIcon, null);
            Board.RowBoxes[row].ReplaceTextIds(StringId.None);
            Board.RowDestinations[row].ReplaceTextIds(StringId.None);
            Board.RowTitles[row].ReplaceTextIds(StringId.None);
            Board.RowRewards[row].ReplaceTextIds(StringId.None);
        }
    }

    public void ShowMission()
    {
        string buffer = "";

        if (SelectedMission == -1)
        {
            Board.RejectText.ReplaceTextIds(IdsNoMissionChosen);
            Board.MissionDestination.ReplaceTextIds(StringId.None);
            Board.MissionTitle.ReplaceTextIds(StringId.None);
            Board.MissionReward.ReplaceTextIds(StringId.None);
            ServerAnswer.Format(ref buffer, 1024);
            ShowText(Board.MissionText, buffer);
            return;
        }

        MissionVendorProperties mission = Missions[SelectedMission];
        mission.Destination.Format(ref buffer, 1024);
        Board.MissionDestination.ReplaceText(buffer);
        mission.Title.Format(ref buffer, 1024);
        Board.MissionTitle.ReplaceText(buffer);
        FormatReward(mission, ref buffer, 1024);
        Board.MissionReward.ReplaceText(buffer);
        Board.RejectText.ReplaceTextIds(StringId.None);
        mission.Text.Format(ref buffer, 1024);
        ShowText(Board.MissionText, buffer);
        ShowVideo();
    }

    public void ShowVideo()
    {
        MissionVendorProperties mission = Missions[SelectedMission];
        string? texture = mission.GetIconTexture();
        ReleaseVideo();
        if (texture != null)
        {
            VideoName = texture;
            if (!VideoMaterial.SetMaterial("MV_vidmaterial"))
            {
                GameLog.Error("Cannot find material MV_vidmaterial in vendor");
            }
            VideoMaterial.Swap(VideoName, "Interface\\NeuroNet\\MissionVendor\\MissionVendor.txm");
        }

        string iconName = NoMissionIcon;
        StringId tip = StringId.None;
        if ((uint)mission.MissionType < (uint)MissionTypeIcons.Length)
        {
            iconName = MissionTypeIcons[(int)mission.MissionType];
            tip = FormattedStringIds.IdsMissionTitle + (uint)mission.MissionType;
        }
        Board.MissionIcon.SetModel(iconName, null);
        Board.MissionIcon.SetToolTip(tip);
        Board.MissionIcon.Show();
    }

    public void SelectMission()
    {
        Refresh();
        ShowMission();
        if (SelectedMission != -1)
        {
            MissionVendorProperties mission = Missions[SelectedMission];
            KnowledgeMap.LearnText(mission.Destination);
            KnowledgeMap.LearnText(mission.Title);
            KnowledgeMap.LearnText(mission.Text);
        }
    }

    public override void Draw()
    {
        if (!NoMissions)
        {
            int shownRow = SelectedMission - FirstRow;
            int hoveredRow = HoverRow - FirstRow;
            for (Window3D? window = Child; window != null; window = window.Next)
            {
                window.ZOrder = NeuroNet.OrderControls;
                if (hoveredRow >= 0 && hoveredRow < RowCount)
                {
                    WindowControl? control = window.AsControl();
                    if (control == Board.RowIconFrames[hoveredRow] || control == Board.RowBoxes[hoveredRow])
                    {
                        window.ZOrder = NeuroNet.OrderHover;
                    }
                }
                if (SelectedRow >= 0 && shownRow >= 0 && shownRow < RowCount)
                {
                    WindowControl? control = window.AsControl();
                    if (control == Board.RowIconFrames[shownRow] || control == Board.RowBoxes[shownRow])
                    {
                        window.ZOrder = NeuroNet.OrderSelected;
                    }
                }
            }
            WireControls.ShareSides(Board.RowIconFrames, RowCount);
            WireControls.ShareSides(Board.RowBoxes, RowCount);
            Board.Background.ZOrder = NeuroNet.OrderBackground;
            Board.MissionText.ZOrder = NeuroNet.OrderText;
        }
        base.Draw();
    }

    public override void Update()
    {
        base.Update();
        if (MissionAccepted)
        {
            MissionAccepted = false;
            Close();
        }
    }

    public virtual bool Handle(UserCommand @event)
    {
        if (@event == UserCommand.StackableCancel)
        {
            Close();
            return true;
        }
        return false;
    }

    public static void Acceptance(MissionVendorAcceptance acceptance)
    {
        NeuroNetMissionVendor? vendor = (NeuroNetMissionVendor?)WindowManager.FindByType("NN_MissionVendor");
        if (vendor == null)
        {
            return;
        }
        if (acceptance.Accepted)
        {
            vendor.MissionAccepted = true;
            return;
        }
        vendor.SelectedMission = -1;
        vendor.ServerAnswer.Destroy();
        vendor.ServerAnswer.CopyFrom(acceptance.Text);
        vendor.SelectMission();
    }

    internal const int RowCount = 5;
    internal const StringId IdsCloseTip = (StringId)0x72E;
    internal const StringId IdsTitle = (StringId)0x72B;
    internal const StringId IdsAccept = (StringId)0x3E9;
    internal const StringId IdsAcceptTip = (StringId)0x331;
    internal const StringId IdsRowTip = (StringId)0x72C;
    internal const StringId IdsNoMissionChosen = (StringId)0x72F;
    internal const StringId IdsReward = (StringId)0x732;
    internal const StringId IdsNoReward = (StringId)0x741;
    internal const StringId IdsEmptyNoShip = (StringId)0x3B0;
    internal const StringId IdsEmptyReason1 = (StringId)0x384;
    internal const StringId IdsEmptyReason2 = (StringId)0x385;
    internal const StringId IdsEmptyReason3 = (StringId)0x386;
    internal const StringId IdsEmpty = (StringId)0x3D0;
    internal const string NoMissionIcon = "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db";
    internal static string[] s_missionIcons = new string[] { "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroy.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroyinstall.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionassassinate.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroycontra.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionbounty.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionretrieve.3db" };

    internal static void FormatReward(MissionVendorProperties mission, ref string buffer, int count)
    {
        FormattedText reward = new();
        if (mission.Reward != 0)
        {
            reward.BeginMadLib(IdsReward);
            reward.AppendInt(mission.Reward);
        }
        else
        {
            reward.BeginMadLib(IdsNoReward);
        }
        reward.Format(ref buffer, count);
    }

    internal static void ShowText(RichTextWindow window, string text)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Text)));
        RichText.Read(text, (uint)text.Length, list, false);
        window.Clear();
        window.Append(list);
        window.SetScroll(0, 0);
        list.Delete();
    }

    private sealed class MissionBoard
    {
        public readonly StaticControl Background;
        public readonly WireButtonControl AcceptButton;
        public readonly StaticControl[] RowIcons = new StaticControl[RowCount];
        public readonly WireButtonControl[] RowIconFrames = new WireButtonControl[RowCount];
        public readonly WireButtonControl[] RowBoxes = new WireButtonControl[RowCount];
        public readonly TextControl[] RowDestinations = new TextControl[RowCount];
        public readonly TextControl[] RowTitles = new TextControl[RowCount];
        public readonly TextControl[] RowRewards = new TextControl[RowCount];
        public readonly UIScroll Scroll;
        public readonly TextControl MissionDestination;
        public readonly TextControl MissionTitle;
        public readonly TextControl MissionReward;
        public readonly RichTextWindow MissionText;
        public readonly TextControl RejectText;
        public readonly StaticControl MissionIcon;

        public MissionBoard(NeuroNetMissionVendor window, StaticControl background)
        {
            Background = background;
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            string name;

            window.CreateStatic("MissionVendorHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
                window.Position + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("MissionVendorStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
                window.Position + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateStatic("MissionVendorVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
                window.Position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.MaterialLibrary = ModelLoader.LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
            window.CreateStatic("MissionVendorVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
                window.Position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, 0);
            window.CreateText("MissionVendorAcceptText", "ButtonText", window.Position + new Vector(0.237f, 0.105f, 0.0f), null, 0.277f,
                0.03f, IdsAccept, TextAlignment.Center, StringId.None, true);
            AcceptButton = window.CreateButton("MissionVendorAcceptButton", "ui_execute_transaction",
                window.Position + new Vector(0.37f, 0.078f, 0.0f), new Vector(0.133f, 0.026f, 0.0f), false, IdsAcceptTip, UserCommand.None);

            Vector top = window.Position + new Vector(-0.39f, 0.36f, 0.0f);
            for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
            {
                Vector row = top - new Vector(0.0f, rowIndex * 0.0615f, 0.0f);
                name = $"MissionVendorSummaryIcon{rowIndex}";
                RowIcons[rowIndex] = window.CreateStatic(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                    row + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, 0);
                name = $"MissionVendorIconFrame{rowIndex}";
                RowIconFrames[rowIndex] = window.CreateButton(name, "ui_select_item", row + new Vector(-0.125f, 0.0f, 0.0f),
                    new Vector(0.03f, 0.03f, 0.0f), false, IdsRowTip, UserCommand.None);
                name = $"MissionVendorSummaryBox{rowIndex}";
                RowBoxes[rowIndex] = window.CreateButton(name, null, row + new Vector(0.185f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                    false, IdsRowTip, UserCommand.None);
                name = $"MissionVendorSummaryDest{rowIndex}";
                RowDestinations[rowIndex] = window.CreateText(name, "NewsMission", row + new Vector(0.19500001f, 0.017f, 0.0f), null, 0.49f, 0.03f,
                    StringId.None, TextAlignment.Near, StringId.None, false);
                name = $"MissionVendorSummaryTitle{rowIndex}";
                RowTitles[rowIndex] = window.CreateText(name, "NewsMission", row + new Vector(0.19500001f, -0.009f, 0.0f), null, 0.49f, 0.03f,
                    StringId.None, TextAlignment.Near, StringId.None, false);
                name = $"MissionVendorSummaryReward{rowIndex}";
                RowRewards[rowIndex] = window.CreateText(name, "NewsMission", row + new Vector(0.293f, 0.004f, 0.0f), null, 0.27f, 0.03f,
                    StringId.None, TextAlignment.Far, StringId.None, false);
            }

            Scroll = window.CreateScroll("MissionVendorSummaryScroll", window.Position + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0,
                5, 5, false);

            RejectText = window.CreateText("MissionVendorMissionReject", "Normal", window.Position + new Vector(-0.493f, 0.0085f, 0.0f), null,
                0.7f, 0.03f, IdsNoMissionChosen, TextAlignment.Near, StringId.None, true);
            MissionDestination = window.CreateText("MissionVendorMissionDest", "NewsMission", window.Position + new Vector(-0.494f, 0.022f, 0.0f),
                null, 0.7f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, true);
            MissionTitle = window.CreateText("MissionVendorMissionTitle", "NewsMission", window.Position + new Vector(-0.494f, -0.006f, 0.0f),
                null, 0.7f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, true);
            MissionReward = window.CreateText("MissionVendorMissionReward", "NewsMission", window.Position + new Vector(0.348f, 0.009f, 0.0f),
                null, 0.2f, 0.03f, StringId.None, TextAlignment.Far, StringId.None, true);
            MissionText = window.CreateRichText("MissionVendorMissionFullText", 1.08f, 0.27f,
                window.Position + new Vector(-0.556f, -0.051f, 0.0f), true);
            MissionIcon = window.CreateStatic("MissionVendorIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                new Vector(-0.535f, -0.111f, window.Position.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
                false, 0);
        }
    }
}
