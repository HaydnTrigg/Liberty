
namespace Liberty.Client;
using static Liberty.Client.NN_MissionVendor_cpp;

public partial class NN_MissionVendor
{
    public NN_MissionVendor()
    {
        callback = null;
        user = null;
        closing = false;
        materials = -1;
        firstRow = 0;
        unknown374 = 0;
        selected = 0;
        missions = null;
        missionCount = 0;
        clear_video();
        hoverRow = -1;
        selectedRow = 0;
        noMissions = false;
    }

    protected override void Destruct()
    {
        text.destroy();
        if (missions != null)
        {
            for (int i = missions.Length - 1; i >= 0; i--)
            {
                missions[i].Delete();
            }
        }
        release_video();
        ClientDALib.MaterialLib!.FreeLibrary((uint)materials);
        materials = -1;
        text.Delete();
        video.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        string name;

        size = new Vector(0.43f, 0.3f, 0.0f);
        mouseAreaOffset = new Vector(0.0f, 0.033f, -1.0f);
        position = new Vector(0.0f, -0.1f, -1.498f);
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        background = create_static("MissionVendorBackground", "Interface\\NeuroNet\\NewsVendor\\NEWS_background.cmp",
            position, null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        closeButton = create_button_control("MissionVendorCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", null,
            "ui_select_item", null, position + new Vector(0.584f, 0.455f, 0.0f), null, new Vector(0.025f, 0.025f, 0.0f),
            false, false, false, false, (int)IDS_CLOSE_TIP, 0, 0);
        title = create_text("MissionVendorTitle", "PageHeader", position + new Vector(-0.6f, 0.486f, 0.0f), null, 1.2f,
            0.03f, 2.0f, (int)IDS_TITLE, 1, 0, true);

        uint @base = locationController.get_current_room()!.@base;
        MirrorDatabase<MissionVendorProperties>? list = locationController.get_missions(@base);
        if (list!.count() == 0)
        {
            noMissions = true;
            uint ids = 0;
            if (Player_GetShipArch() == 0)
            {
                ids = IDS_EMPTY_NO_SHIP;
            }
            else
            {
                switch (missionVendorWhyEmpty)
                {
                    case 1:
                        ids = IDS_EMPTY_REASON1;
                        break;
                    case 2:
                        ids = IDS_EMPTY_REASON2;
                        break;
                    case 3:
                        ids = IDS_EMPTY_REASON3;
                        break;
                    case 0:
                    case 4:
                        ids = IDS_EMPTY;
                        break;
                }
            }
            create_text("MissionVendorNoMissions", "SubHeader", new Vector(-0.54f, -0.01f, position.Z), null, 1.055f,
                0.03f, 2.0f, (int)ids, 1, 0, true);
            ((Event.Handler)this).add_cancel(0);
            return base.setup(parent, param);
        }

        create_static("MissionVendorHeadlinesFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineframe.3db",
            position + new Vector(-0.215f, 0.217f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
            false, zero);
        create_static("MissionVendorStoryFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_textframe.3db",
            position + new Vector(-0.006f, -0.149f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
            false, zero);
        create_static("MissionVendorVideoFrame", "Interface\\NeuroNet\\NewsVendor\\NEWS_videowindow.3db",
            position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
            false, zero);
        materials = LoadMaterialLibrary("Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db");
        create_static("MissionVendorVideoScreen", "Interface\\NeuroNet\\MissionVendor\\MV_videoscreen.3db",
            position + new Vector(0.364f, 0.288f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
            false, zero);
        create_text("MissionVendorAcceptText", "ButtonText", position + new Vector(0.237f, 0.105f, 0.0f), null, 0.277f,
            0.03f, 2.0f, (int)IDS_ACCEPT, 1, 0, true);
        acceptButton = create_button("MissionVendorAcceptButton", "ui_execute_transaction",
            position + new Vector(0.37f, 0.078f, 0.0f), new Vector(0.133f, 0.026f, 0.0f), false, false, (int)IDS_ACCEPT_TIP, 0, 0);

        Vector top = position + new Vector(-0.39f, 0.36f, 0.0f);
        for (int i = 0; i < ROW_COUNT; i++)
        {
            Vector row = top - new Vector(0.0f, i * 0.0615f, 0.0f);
            name = CFormat.Sprintf("MissionVendorSummaryIcon%d", i);
            rowIcons[i] = create_static(name, "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
                row + new Vector(-0.125f, 0.0f, 0.0f), null, zero, false, false, false, true, false, false, true, 0, 0,
                false, zero);
            name = CFormat.Sprintf("MissionVendorIconFrame%d", i);
            rowIconFrames[i] = create_button(name, "ui_select_item", row + new Vector(-0.125f, 0.0f, 0.0f),
                new Vector(0.03f, 0.03f, 0.0f), false, false, (int)IDS_ROW_TIP, 0, 0);
            name = CFormat.Sprintf("MissionVendorSummaryBox%d", i);
            rowBoxes[i] = create_button(name, null, row + new Vector(0.185f, 0.0f, 0.0f), new Vector(0.245f, 0.031f, 0.0f),
                false, false, (int)IDS_ROW_TIP, 0, 0);
            name = CFormat.Sprintf("MissionVendorSummaryDest%d", i);
            rowDests[i] = create_text(name, "NewsMission", row + new Vector(0.19500001f, 0.017f, 0.0f), null, 0.49f, 0.03f,
                1.5f, 0, 0, 0, false);
            name = CFormat.Sprintf("MissionVendorSummaryTitle%d", i);
            rowTitles[i] = create_text(name, "NewsMission", row + new Vector(0.19500001f, -0.009f, 0.0f), null, 0.49f, 0.03f,
                1.5f, 0, 0, 0, false);
            name = CFormat.Sprintf("MissionVendorSummaryReward%d", i);
            rowRewards[i] = create_text(name, "NewsMission", row + new Vector(0.293f, 0.004f, 0.0f), null, 0.27f, 0.03f,
                1.5f, 0, 2, 0, false);
        }

        scroll = create_scroll("MissionVendorSummaryScroll", position + new Vector(0.09f, 0.39699998f, 0.0f), 0.019f, 0.317f, 0,
            5, 5, false);

        reject = create_text("MissionVendorMissionReject", "Normal", position + new Vector(-0.493f, 0.0085f, 0.0f), null,
            0.7f, 0.03f, 1.8f, (int)IDS_NO_MISSION_CHOSEN, 0, 0, true);
        missionDest = create_text("MissionVendorMissionDest", "NewsMission", position + new Vector(-0.494f, 0.022f, 0.0f),
            null, 0.7f, 0.03f, 1.5f, 0, 0, 0, true);
        missionTitle = create_text("MissionVendorMissionTitle", "NewsMission", position + new Vector(-0.494f, -0.006f, 0.0f),
            null, 0.7f, 0.03f, 1.5f, 0, 0, 0, true);
        missionReward = create_text("MissionVendorMissionReward", "NewsMission", position + new Vector(0.348f, 0.009f, 0.0f),
            null, 0.2f, 0.03f, 1.5f, 0, 2, 0, true);
        missionText = create_rich_text("MissionVendorMissionFullText", 1.08f, 0.27f,
            position + new Vector(-0.556f, -0.051f, 0.0f), true);
        icon = create_static("MissionVendorIcon", "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db",
            new Vector(-0.535f, -0.111f, position.Z), null, new Vector(0.03f, 0.03f, 0.0f), false, false, false, true, false,
            false, true, 0, 0, false, zero);
        zOrder = ORDER_CONTROLS;

        icons.assign(MISSION_ICONS);

        build_list();
        select_mission();
        ((Event.Handler)this).add_cancel(0);
        return base.setup(parent, param);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_VENDOR_CLOSE:
                Win3D_Destroy(this);
                return 0;

            case SCROLL_CHANGED:
                if (arg1 == MsgArg.Of(scroll) && arg2.AsInt() != firstRow)
                {
                    firstRow = arg2.AsInt();
                    refresh();
                }
                return 0;

            case WIN_MOUSE_ENTER:
            case WIN_MOUSE_LEAVE:
                for (int i = 0; i < ROW_COUNT; i++)
                {
                    if (message == WIN_MOUSE_ENTER)
                    {
                        hoverRow = firstRow + i;
                    }
                    else if (hoverRow == firstRow + i)
                    {
                        hoverRow = -1;
                    }
                    if (arg1 == MsgArg.Of(rowIconFrames[i])
                        || arg1 == MsgArg.Of(rowBoxes[i]))
                    {
                        if (arg1 != MsgArg.Of(rowIconFrames[i]))
                        {
                            rowIconFrames[i]!.handle_message(message, 0, 0);
                        }
                        if (arg1 != MsgArg.Of(rowBoxes[i]))
                        {
                            rowBoxes[i]!.handle_message(message, 0, 0);
                        }
                        return 0;
                    }
                }
                return 0;

            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(closeButton))
                {
                    if (callback != null)
                    {
                        callback(user, 0);
                    }
                    close();
                    return 0;
                }
                if (arg1 == MsgArg.Of(acceptButton))
                {
                    if (selected >= 0)
                    {
                        if (callback != null)
                        {
                            callback(user, 1);
                        }
                        MissionVendorProperties mission = missions![selected];
                        Globals.g_pServer!.MissionResponse(mission.offerID, mission.responseType, true, clientID);
                    }
                    return 0;
                }

                selectedRow = -1;
                for (int i = 0; i < ROW_COUNT; i++)
                {
                    if (arg1 == MsgArg.Of(rowIconFrames[i])
                        || arg1 == MsgArg.Of(rowBoxes[i]))
                    {
                        selectedRow = i;
                        break;
                    }
                }
                selected = firstRow + selectedRow;
                select_mission();
                return 0;
        }
        return 0;
    }

    public void close()
    {
        NavBar_ResumePendingEntry(false);
        Win3D_Destroy(this);
    }

    public void build_list()
    {
        MirrorDatabase<MissionVendorProperties>? list = locationController.get_missions(locationController.@base);
        int count = list!.count();
        missions = Arrays.New<MissionVendorProperties>(count);
        missionCount = count;
        for (int i = 0; i < count; i++)
        {
            missions[i].CopyFrom(list.at(i)!);
        }
        firstRow = 0;
        unknown374 = 0;
        selected = 0;
        scroll!.handle_message(SCROLL_SET_RANGE, 0, missionCount - 1);
    }

    public void refresh()
    {
        string buffer = "";
        int row = 0;

        for (int index = firstRow; index < missionCount; index++)
        {
            MissionVendorProperties mission = missions![index];
            rowIcons[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowIconFrames[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowBoxes[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowDests[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowTitles[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowRewards[row]!.handle_message(WIN_DISABLE, 0, 0);
            rowIcons[row]!.handle_message(WIN_HIDE, 0, 0);
            rowIconFrames[row]!.handle_message(WIN_HIDE, 0, 0);
            rowBoxes[row]!.handle_message(WIN_HIDE, 0, 0);
            rowDests[row]!.handle_message(WIN_HIDE, 0, 0);
            rowTitles[row]!.handle_message(WIN_HIDE, 0, 0);
            rowRewards[row]!.handle_message(WIN_HIDE, 0, 0);

            string? iconName = icons[0];
            uint tip = 0;
            if ((uint)mission.type < (uint)icons.size())
            {
                iconName = icons[mission.type];
                tip = MISSION_TIPS[mission.type];
            }
            rowIcons[row]!.handle_message(WIN_SET_MODEL, iconName, 0);
            rowIconFrames[row]!.handle_message(WIN_SET_TOOLTIP, tip, 0);
            rowBoxes[row]!.handle_message(WIN_SET_TOOLTIP, tip, 0);

            mission.text0.sprintf(ref buffer, 1024);
            rowDests[row]!.handle_message(TEXT_SET_TEXT, buffer, 0);
            mission.text1.sprintf(ref buffer, 1024);
            rowTitles[row]!.handle_message(TEXT_SET_TEXT, buffer, 0);
            FormatReward(mission, ref buffer, 1024);
            rowRewards[row]!.handle_message(TEXT_SET_TEXT, buffer, 0);

            uint shown = index == selected ? 1u : 0u;
            rowIconFrames[row]!.handle_message(WIN_SET_SELECTED, shown, 0);
            rowBoxes[row]!.handle_message(WIN_SET_SELECTED, shown, 0);

            if (++row >= ROW_COUNT)
            {
                break;
            }
        }

        for (; row < ROW_COUNT; row++)
        {
            rowIcons[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowIconFrames[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowBoxes[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowDests[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowTitles[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowRewards[row]!.handle_message(WIN_DISABLE, 1, 0);
            rowIcons[row]!.handle_message(WIN_HIDE, 1, 0);
            rowIconFrames[row]!.handle_message(WIN_HIDE, 1, 0);
            rowBoxes[row]!.handle_message(WIN_HIDE, 1, 0);
            rowDests[row]!.handle_message(WIN_HIDE, 1, 0);
            rowTitles[row]!.handle_message(WIN_HIDE, 1, 0);
            rowRewards[row]!.handle_message(WIN_HIDE, 1, 0);
            rowIcons[row]!.handle_message(WIN_SET_MODEL, icons[0], 0);
            rowBoxes[row]!.handle_message(TEXT_SET_IDS, 0, 0);
            rowDests[row]!.handle_message(TEXT_SET_IDS, 0, 0);
            rowTitles[row]!.handle_message(TEXT_SET_IDS, 0, 0);
            rowRewards[row]!.handle_message(TEXT_SET_IDS, 0, 0);
        }
    }

    public void show_mission()
    {
        string buffer = "";

        if (selected == -1)
        {
            reject!.handle_message(TEXT_SET_IDS, IDS_NO_MISSION_CHOSEN, 0);
            missionDest!.handle_message(TEXT_SET_IDS, 0, 0);
            missionTitle!.handle_message(TEXT_SET_IDS, 0, 0);
            missionReward!.handle_message(TEXT_SET_IDS, 0, 0);
            text.sprintf(ref buffer, 1024);
            ShowText(missionText, buffer);
            return;
        }

        MissionVendorProperties mission = missions![selected];
        mission.text0.sprintf(ref buffer, 1024);
        missionDest!.handle_message(TEXT_SET_TEXT, buffer, 0);
        mission.text1.sprintf(ref buffer, 1024);
        missionTitle!.handle_message(TEXT_SET_TEXT, buffer, 0);
        FormatReward(mission, ref buffer, 1024);
        missionReward!.handle_message(TEXT_SET_TEXT, buffer, 0);
        reject!.handle_message(TEXT_SET_IDS, 0, 0);
        mission.text2.sprintf(ref buffer, 1024);
        ShowText(missionText, buffer);
        show_video();
    }

    public void show_video()
    {
        if (selected < 0)
        {
            icon!.handle_message(WIN_HIDE, 1, 0);
            return;
        }

        MissionVendorProperties mission = missions![selected];
        string? texture = mission.get_icon_texture();
        release_video();
        if (texture != null)
        {
            videoName = texture;
            if (!video.set_material("MV_vidmaterial"))
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find material %s in vendor\n",
                    "Lancer/nn/NN_MissionVendor.cpp", 489, "MV_vidmaterial");
            }
            video.swap(videoName, "Interface\\NeuroNet\\MissionVendor\\MissionVendor.txm");
        }

        string? iconName = icons[0];
        uint tip = 0;
        if ((uint)mission.type < (uint)icons.size())
        {
            iconName = icons[mission.type];
            tip = MISSION_TIPS[mission.type];
        }
        icon!.handle_message(WIN_SET_MODEL, iconName, 0);
        icon.handle_message(WIN_SET_TOOLTIP, tip, 0);
        icon.handle_message(WIN_HIDE, 0, 0);
    }

    public void select_mission()
    {
        refresh();
        show_mission();
        if (selected != -1)
        {
            MissionVendorProperties mission = missions![selected];
            KnowledgeMap_LearnText(mission.text0);
            KnowledgeMap_LearnText(mission.text1);
            KnowledgeMap_LearnText(mission.text2);
        }
    }

    public override void draw()
    {
        if (!noMissions)
        {
            int shown = selected - firstRow;
            int hover = hoverRow - firstRow;
            for (Win3D? window = child; window != null; window = window.next)
            {
                window.zOrder = ORDER_CONTROLS;
                if (hover >= 0 && hover < ROW_COUNT)
                {
                    WinControl? control = window.as_control();
                    if (control == rowIconFrames[hover] || control == rowBoxes[hover])
                    {
                        window.zOrder = ORDER_HOVER;
                    }
                }
                if (selectedRow >= 0 && shown >= 0 && shown < ROW_COUNT)
                {
                    WinControl? control = window.as_control();
                    if (control == rowIconFrames[shown] || control == rowBoxes[shown])
                    {
                        window.zOrder = ORDER_SELECTED;
                    }
                }
            }
            WireControls_ShareSides(rowIconFrames, ROW_COUNT);
            WireControls_ShareSides(rowBoxes, ROW_COUNT);
            background!.zOrder = ORDER_BACKGROUND;
            missionText!.zOrder = ORDER_TEXT;
        }
        base.draw();
    }

    public override void update()
    {
        base.update();
        if (closing)
        {
            closing = false;
            close();
        }
    }

    public virtual bool handle(int @event)
    {
        if (@event == USER_STACKABLE_CANCEL)
        {
            if (callback != null)
            {
                callback(user, 0);
            }
            close();
            return true;
        }
        return false;
    }
}

public static partial class Globals
{
    public static void MissionVendor_Acceptance(MissionVendorAcceptance acceptance)
    {
        NN_MissionVendor? vendor = (NN_MissionVendor?)Win3D_FindByType("NN_MissionVendor");
        if (vendor == null)
        {
            return;
        }
        if (acceptance.accepted)
        {
            vendor.closing = true;
            return;
        }
        vendor.selected = -1;
        vendor.text.destroy();
        vendor.text.CopyFrom(acceptance.text);
        vendor.select_mission();
    }
}

internal static partial class NN_MissionVendor_cpp
{
    internal const int ROW_COUNT = 5;
    internal const uint IDS_CLOSE_TIP = 0x72E;
    internal const uint IDS_TITLE = 0x72B;
    internal const uint IDS_ACCEPT = 0x3E9;
    internal const uint IDS_ACCEPT_TIP = 0x331;
    internal const uint IDS_ROW_TIP = 0x72C;
    internal const uint IDS_NO_MISSION_CHOSEN = 0x72F;
    internal const uint IDS_REWARD = 0x732;
    internal const uint IDS_NO_REWARD = 0x741;
    internal const uint IDS_EMPTY_NO_SHIP = 0x3B0;
    internal const uint IDS_EMPTY_REASON1 = 0x384;
    internal const uint IDS_EMPTY_REASON2 = 0x385;
    internal const uint IDS_EMPTY_REASON3 = 0x386;
    internal const uint IDS_EMPTY = 0x3D0;
    internal static uint[] MISSION_TIPS = new uint[] { 0, 0x32FA, 0x32FB, 0x32FC, 0x32FD, 0x32FE, 0x32FF };
    internal static string?[] MISSION_ICONS = new string?[] { "Interface\\NeuroNet\\NewsVendor\\NEWS_headlineicon.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroy.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroyinstall.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionassassinate.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missiondestroycontra.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionbounty.3db", "Interface\\NeuroNet\\MissionVendor\\MV_missionretrieve.3db" };
    internal const uint ORDER_BACKGROUND = 99;
    internal const uint ORDER_CONTROLS = 100;
    internal const uint ORDER_HOVER = 101;
    internal const uint ORDER_SELECTED = 102;
    internal const uint ORDER_TEXT = 103;
    internal static WINFACTORY<NN_MissionVendor> factory;

    internal static void FormatReward(MissionVendorProperties mission, ref string buffer, int count)
    {
        FmtStr reward = new();
        if (mission.reward != 0)
        {
            reward.begin_mad_lib(IDS_REWARD);
            reward.append_int(mission.reward);
        }
        else
        {
            reward.begin_mad_lib(IDS_NO_REWARD);
        }
        reward.end_mad_lib();
        reward.sprintf(ref buffer, count);
    }

    internal static void ShowText(RichTextWin? window, string? text)
    {
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        RichText_Read(text, (uint)text!.Length, list, false);
        window!.clear();
        window.append(list);
        window.set_scroll(0, 0);
        list.Delete();
    }
}
