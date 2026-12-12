using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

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
    public MissionVendorProperties[]? Missions;
    public int MissionCount;
    public string?[] MissionTypeIcons = [];
    public WireButtonControl? AcceptButton;
    public ButtonControl? CloseButton;
    public StaticControl?[] RowIcons = new StaticControl?[5];
    public WireButtonControl?[] RowIconFrames = new WireButtonControl?[5];
    public WireButtonControl?[] RowBoxes = new WireButtonControl?[5];
    public TextControl?[] RowDestinations = new TextControl?[5];
    public TextControl?[] RowTitles = new TextControl?[5];
    public TextControl?[] RowRewards = new TextControl?[5];
    public UIScroll? Scroll;
    public TextControl? MissionDestination;
    public TextControl? MissionTitle;
    public TextControl? MissionReward;
    public RichTextWindow? MissionText;
    public TextControl? RejectText;
    public int HoverRow;
    public int SelectedRow;
    public StaticControl? MissionIcon;
    public StaticControl? Background;
    public bool NoMissions;

    public static uint EmptyReason = 0;

    public NeuroNetMissionVendor()
    {
        MissionAccepted = false;
        MaterialLibrary = -1;
        FirstRow = 0;
        SelectedMission = 0;
        Missions = null;
        MissionCount = 0;
        ClearVideo();
        HoverRow = -1;
        SelectedRow = 0;
        NoMissions = false;
    }

    protected override void Destruct()
    {
        ServerAnswer.Destroy();
        if (Missions != null)
        {
            for (int missionIndex = Missions.Length - 1; missionIndex >= 0; missionIndex--)
            {
                Missions[missionIndex].Delete();
            }
        }
        ReleaseVideo();
        RenderHost.Batcher.FreeLibrary((uint)MaterialLibrary);
        MaterialLibrary = -1;
        ServerAnswer.Delete();
        VideoMaterial.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        string name;

        Size = new Vector(0.43f, 0.3f, 0.0f);
        MouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
        Position = new Vector(0.0f, -0.1f, -1.498f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Background = CreateStatic("MissionVendorBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp",
            Position, null, zero, false, false, false, true, true, false, 0);
        CloseButton = CreateButtonControl("MissionVendorCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, Position + new Vector(0.584f, 0.455f, 0.0f), null, new Vector(0.025f, 0.025f, 0.0f),
            false, false, (int)IdsCloseTip, 0, 0);
        CreateText("MissionVendorTitle", "PageHeader", Position + new Vector(-0.6f, 0.486f, 0.0f), null, 1.2f,
            0.03f, (int)IdsTitle, 1, 0, true);

        uint @base = LocationController.Instance.GetCurrentRoom()!.Base;
        MirrorDatabase<MissionVendorProperties>? list = LocationController.Instance.GetMissions(@base);
        if (list!.Count() == 0)
        {
            NoMissions = true;
            uint ids = 0;
            if (Player.GetShipArchetype() == 0)
            {
                ids = IdsEmptyNoShip;
            }
            else
            {
                switch (EmptyReason)
                {
                    case 1:
                        ids = IdsEmptyReason1;
                        break;
                    case 2:
                        ids = IdsEmptyReason2;
                        break;
                    case 3:
                        ids = IdsEmptyReason3;
                        break;
                    case 0:
                    case 4:
                        ids = IdsEmpty;
                        break;
                }
            }
            CreateText("MissionVendorNoMissions", "SubHeader", new Vector(-0.54f, -0.01f, Position.Z), null, 1.055f,
                0.03f, (int)ids, 1, 0, true);
            ((Event.IHandler)this).AddCancel();
            return base.Setup(parent, argument);
        }

        CreateStatic("MissionVendorHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
            Position + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateStatic("MissionVendorStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
            Position + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateStatic("MissionVendorVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
            Position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        MaterialLibrary = ModelLoader.LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
        CreateStatic("MissionVendorVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
            Position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, 0);
        CreateText("MissionVendorAcceptText", "ButtonText", Position + new Vector(0.237f, 0.105f, 0.0f), null, 0.277f,
            0.03f, (int)IdsAccept, 1, 0, true);
        AcceptButton = CreateButton("MissionVendorAcceptButton", "ui_execute_transaction",
            Position + new Vector(0.37f, 0.078f, 0.0f), new Vector(0.133f, 0.026f, 0.0f), false, (int)IdsAcceptTip, 0, 0);

        Vector top = Position + new Vector(-0.39f, 0.36f, 0.0f);
        for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
        {
            Vector row = top - new Vector(0.0f, rowIndex * 0.0615f, 0.0f);
            name = $"MissionVendorSummaryIcon{rowIndex}";
            RowIcons[rowIndex] = CreateStatic(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                row + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, 0);
            name = $"MissionVendorIconFrame{rowIndex}";
            RowIconFrames[rowIndex] = CreateButton(name, "ui_select_item", row + new Vector(-0.125f, 0.0f, 0.0f),
                new Vector(0.03f, 0.03f, 0.0f), false, (int)IdsRowTip, 0, 0);
            name = $"MissionVendorSummaryBox{rowIndex}";
            RowBoxes[rowIndex] = CreateButton(name, null, row + new Vector(0.185f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                false, (int)IdsRowTip, 0, 0);
            name = $"MissionVendorSummaryDest{rowIndex}";
            RowDestinations[rowIndex] = CreateText(name, "NewsMission", row + new Vector(0.19500001f, 0.017f, 0.0f), null, 0.49f, 0.03f,
                0, 0, 0, false);
            name = $"MissionVendorSummaryTitle{rowIndex}";
            RowTitles[rowIndex] = CreateText(name, "NewsMission", row + new Vector(0.19500001f, -0.009f, 0.0f), null, 0.49f, 0.03f,
                0, 0, 0, false);
            name = $"MissionVendorSummaryReward{rowIndex}";
            RowRewards[rowIndex] = CreateText(name, "NewsMission", row + new Vector(0.293f, 0.004f, 0.0f), null, 0.27f, 0.03f,
                0, 2, 0, false);
        }

        Scroll = CreateScroll("MissionVendorSummaryScroll", Position + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0,
            5, 5, false);

        RejectText = CreateText("MissionVendorMissionReject", "Normal", Position + new Vector(-0.493f, 0.0085f, 0.0f), null,
            0.7f, 0.03f, (int)IdsNoMissionChosen, 0, 0, true);
        MissionDestination = CreateText("MissionVendorMissionDest", "NewsMission", Position + new Vector(-0.494f, 0.022f, 0.0f),
            null, 0.7f, 0.03f, 0, 0, 0, true);
        MissionTitle = CreateText("MissionVendorMissionTitle", "NewsMission", Position + new Vector(-0.494f, -0.006f, 0.0f),
            null, 0.7f, 0.03f, 0, 0, 0, true);
        MissionReward = CreateText("MissionVendorMissionReward", "NewsMission", Position + new Vector(0.348f, 0.009f, 0.0f),
            null, 0.2f, 0.03f, 0, 2, 0, true);
        MissionText = CreateRichText("MissionVendorMissionFullText", 1.08f, 0.27f,
            Position + new Vector(-0.556f, -0.051f, 0.0f), true);
        MissionIcon = CreateStatic("MissionVendorIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
            new Vector(-0.535f, -0.111f, Position.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
            false, 0);
        ZOrder = OrderControls;

        MissionTypeIcons = [.. s_missionIcons];

        BuildList();
        SelectMission();
        ((Event.IHandler)this).AddCancel();
        return base.Setup(parent, argument);
    }

    public override void CloseVendorWindow()
    {
        WindowManager.Destroy(this);
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.ScrollChanged:
                if (sender == Scroll && value != FirstRow)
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
                    if (sender == RowIconFrames[rowIndex]
                        || sender == RowBoxes[rowIndex])
                    {
                        if (sender != RowIconFrames[rowIndex])
                        {
                            RowIconFrames[rowIndex]!.HandleMessage(message, null, 0);
                        }
                        if (sender != RowBoxes[rowIndex])
                        {
                            RowBoxes[rowIndex]!.HandleMessage(message, null, 0);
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
                if (sender == AcceptButton)
                {
                    if (SelectedMission >= 0)
                    {
                        MissionVendorProperties mission = Missions![SelectedMission];
                        ClientMain.Server!.MissionResponse(mission.OfferId, mission.ResponseType, true, Player.ClientId);
                    }
                    return false;
                }

                SelectedRow = -1;
                for (int rowIndex = 0; rowIndex < RowCount; rowIndex++)
                {
                    if (sender == RowIconFrames[rowIndex]
                        || sender == RowBoxes[rowIndex])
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
        MirrorDatabase<MissionVendorProperties>? list = LocationController.Instance.GetMissions(LocationController.Instance.CurrentBase);
        int count = list!.Count();
        Missions = Arrays.New<MissionVendorProperties>(count);
        MissionCount = count;
        for (int missionIndex = 0; missionIndex < count; missionIndex++)
        {
            Missions[missionIndex].CopyFrom(list.RecordAt(missionIndex)!);
        }
        FirstRow = 0;
        SelectedMission = 0;
        Scroll!.SetScrollRange(0, MissionCount - 1);
    }

    public void Refresh()
    {
        string buffer = "";
        int row = 0;

        for (int missionIndex = FirstRow; missionIndex < MissionCount; missionIndex++)
        {
            MissionVendorProperties mission = Missions![missionIndex];
            RowIcons[row]!.Active = true;
            RowIconFrames[row]!.Active = true;
            RowBoxes[row]!.Active = true;
            RowDestinations[row]!.Active = true;
            RowTitles[row]!.Active = true;
            RowRewards[row]!.Active = true;
            RowIcons[row]!.Show();
            RowIconFrames[row]!.Show();
            RowBoxes[row]!.Show();
            RowDestinations[row]!.Show();
            RowTitles[row]!.Show();
            RowRewards[row]!.Show();

            string? iconName = MissionTypeIcons[0];
            uint tip = 0;
            if ((uint)mission.MissionType < (uint)MissionTypeIcons.Length)
            {
                iconName = MissionTypeIcons[mission.MissionType];
                tip = s_missionTips[mission.MissionType];
            }
            RowIcons[row]!.SetModel(iconName, null);
            RowIconFrames[row]!.SetToolTip((int)tip);
            RowBoxes[row]!.SetToolTip((int)tip);

            mission.Destination.Format(ref buffer, 1024);
            RowDestinations[row]!.ReplaceText(buffer);
            mission.Title.Format(ref buffer, 1024);
            RowTitles[row]!.ReplaceText(buffer);
            FormatReward(mission, ref buffer, 1024);
            RowRewards[row]!.ReplaceText(buffer);

            bool shown = missionIndex == SelectedMission;
            RowIconFrames[row]!.SetSelected(shown);
            RowBoxes[row]!.SetSelected(shown);

            if (++row >= RowCount)
            {
                break;
            }
        }

        for (; row < RowCount; row++)
        {
            RowIcons[row]!.Active = false;
            RowIconFrames[row]!.Active = false;
            RowBoxes[row]!.Active = false;
            RowDestinations[row]!.Active = false;
            RowTitles[row]!.Active = false;
            RowRewards[row]!.Active = false;
            RowIcons[row]!.Hide();
            RowIconFrames[row]!.Hide();
            RowBoxes[row]!.Hide();
            RowDestinations[row]!.Hide();
            RowTitles[row]!.Hide();
            RowRewards[row]!.Hide();
            RowIcons[row]!.SetModel(MissionTypeIcons[0], null);
            RowBoxes[row]!.ReplaceTextIds(0);
            RowDestinations[row]!.ReplaceTextIds(0);
            RowTitles[row]!.ReplaceTextIds(0);
            RowRewards[row]!.ReplaceTextIds(0);
        }
    }

    public void ShowMission()
    {
        string buffer = "";

        if (SelectedMission == -1)
        {
            RejectText!.ReplaceTextIds(IdsNoMissionChosen);
            MissionDestination!.ReplaceTextIds(0);
            MissionTitle!.ReplaceTextIds(0);
            MissionReward!.ReplaceTextIds(0);
            ServerAnswer.Format(ref buffer, 1024);
            ShowText(MissionText, buffer);
            return;
        }

        MissionVendorProperties mission = Missions![SelectedMission];
        mission.Destination.Format(ref buffer, 1024);
        MissionDestination!.ReplaceText(buffer);
        mission.Title.Format(ref buffer, 1024);
        MissionTitle!.ReplaceText(buffer);
        FormatReward(mission, ref buffer, 1024);
        MissionReward!.ReplaceText(buffer);
        RejectText!.ReplaceTextIds(0);
        mission.Text.Format(ref buffer, 1024);
        ShowText(MissionText, buffer);
        ShowVideo();
    }

    public void ShowVideo()
    {
        MissionVendorProperties mission = Missions![SelectedMission];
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

        string? iconName = MissionTypeIcons[0];
        uint tip = 0;
        if ((uint)mission.MissionType < (uint)MissionTypeIcons.Length)
        {
            iconName = MissionTypeIcons[mission.MissionType];
            tip = s_missionTips[mission.MissionType];
        }
        MissionIcon!.SetModel(iconName, null);
        MissionIcon.SetToolTip((int)tip);
        MissionIcon.Show();
    }

    public void SelectMission()
    {
        Refresh();
        ShowMission();
        if (SelectedMission != -1)
        {
            MissionVendorProperties mission = Missions![SelectedMission];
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
                window.ZOrder = OrderControls;
                if (hoveredRow >= 0 && hoveredRow < RowCount)
                {
                    WindowControl? control = window.AsControl();
                    if (control == RowIconFrames[hoveredRow] || control == RowBoxes[hoveredRow])
                    {
                        window.ZOrder = OrderHover;
                    }
                }
                if (SelectedRow >= 0 && shownRow >= 0 && shownRow < RowCount)
                {
                    WindowControl? control = window.AsControl();
                    if (control == RowIconFrames[shownRow] || control == RowBoxes[shownRow])
                    {
                        window.ZOrder = OrderSelected;
                    }
                }
            }
            WireControls.ShareSides(RowIconFrames, RowCount);
            WireControls.ShareSides(RowBoxes, RowCount);
            Background!.ZOrder = OrderBackground;
            MissionText!.ZOrder = OrderText;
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

    public virtual bool Handle(int @event)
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
    internal const uint IdsCloseTip = 0x72E;
    internal const uint IdsTitle = 0x72B;
    internal const uint IdsAccept = 0x3E9;
    internal const uint IdsAcceptTip = 0x331;
    internal const uint IdsRowTip = 0x72C;
    internal const uint IdsNoMissionChosen = 0x72F;
    internal const uint IdsReward = 0x732;
    internal const uint IdsNoReward = 0x741;
    internal const uint IdsEmptyNoShip = 0x3B0;
    internal const uint IdsEmptyReason1 = 0x384;
    internal const uint IdsEmptyReason2 = 0x385;
    internal const uint IdsEmptyReason3 = 0x386;
    internal const uint IdsEmpty = 0x3D0;
    internal static uint[] s_missionTips = new uint[] { 0, 0x32FA, 0x32FB, 0x32FC, 0x32FD, 0x32FE, 0x32FF };
    internal static string?[] s_missionIcons = new string?[] { "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroy.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroyinstall.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionassassinate.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroycontra.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionbounty.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionretrieve.3db" };
    internal const uint OrderBackground = 99;
    internal const uint OrderControls = 100;
    internal const uint OrderHover = 101;
    internal const uint OrderSelected = 102;
    internal const uint OrderText = 103;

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

    internal static void ShowText(RichTextWindow? window, string? text)
    {
        RenderDisplayList list = new();
        list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Text)));
        RichText.Read(text, (uint)text!.Length, list, false);
        window!.Clear();
        window.Append(list);
        window.SetScroll(0, 0);
        list.Delete();
    }
}
