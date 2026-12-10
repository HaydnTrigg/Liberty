
namespace Liberty.Client;
using static Liberty.Client.NN_Preferences_cpp;

public partial class PreferenceOption
{
    public void read(INI_Reader ini, bool apply)
    {
        int count = (int)ini.get_num_parameters();
        ids = ini.get_value_int(0);
        if (count > 1)
        {
            toolTip = ini.get_value_int(1);
            percent = ini.get_value_int(2);
            slider = ini.get_value_bool(3);
            greyInGame = ini.get_value_bool(4);
            if (count > 5)
            {
                detailFrom = ini.get_value_int(5);
                detailTo = ini.get_value_int(6);
            }
        }
        else
        {
            single = true;
        }

        if (apply)
        {
            PerfOptions.CallbackClass? option = PerfOptions.FindCallback(ids);
            if (option != null)
            {
                option.set_value((float)(percent * 0.01));
            }
        }
    }
}

public partial class NN_Preferences
{

    public override bool setup(Win3D? parent, MsgArg menu)
    {
        settingUp = true;
        apply = false;
        turn = 0.0;
        turnSpeed = 360.0;
        pageChosen = false;
        turnedOver = false;
        slidingOut = false;
        slide = -2.0;
        deepModes = false;
        awaitingKey = false;
        confirmingDisplay = false;
        closed = false;
        spreadingDetail = false;
        pageChanged = false;
        keyFound = false;
        questionShown = false;
        box = null;
        closeButton = null;
        creditsButton = null;
        creditsText = null;

        int i, j;
        for (i = 0; i < 5; i++)
        {
            resolutions[i].width = RESOLUTION_WIDTHS[i];
            resolutions[i].height = RESOLUTION_HEIGHTS[i];
            resolutions[i].depth = 16;
            resolutions[i + 5].width = RESOLUTION_WIDTHS[i];
            resolutions[i + 5].height = RESOLUTION_HEIGHTS[i];
            resolutions[i + 5].depth = 32;
        }
        for (i = 0; i < 10; i++)
        {
            available[i] = false;
            offeredIndex[i] = -1;
        }
        offered = 0;
        find_resolutions();

        group = 0;
        neuroNetDialogOpen = true;
        inGame = menu == 0;
        if (inGame)
        {
            mouseShown = Pause_Suspend();
        }
        page = PAGE_KEYS;

        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        if (inGame)
        {
            create_static("Options_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
                null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
            create_static("OptionsBox", "Interface\\NeuroNet\\Inventory\\FRONT_options_box2.cmp",
                new Vector(0.0f, -0.075f, -1.0f), null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        }
        else
        {
            box = create_static("big box", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box2.cmp",
                new Vector(0.15f, -0.051f, -1.0f), null, zero, false, false, false, true, true, false, true, 0, 0, false,
                zero);
        }

        chosenWidth = 0;
        displayWidth = 0;
        displayDeep = clientConfig.display.color_bpp == 32;
        chosenDeep = displayDeep;
        if (!deepModes && displayDeep)
        {
            displayDeep = false;
            chosenDeep = false;
        }

        if (inGame)
        {
            closeButton = create_button_control("PreferencesCloseButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.43f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false,
                false, false, (int)IDS_CLOSE, 0, 0);
            screenTitle = create_text("Screen Title", "PageHeader", new Vector(-0.09f, 0.247f, 0.0f), null, 0.481f, 0.06f,
                1.75f, (int)IDS_OPTIONS, 1, 0, true);
        }
        else
        {
            screenTitle = create_text("Screen Title", "PageHeader", new Vector(-0.09f, 0.279f, 0.0f), null, 0.481f, 0.06f,
                1.75f, (int)IDS_OPTIONS, 1, 0, true);
        }
        screenTitle!.color = colorLightBlue;

        float x = -0.3f;
        float y = 0.205f;
        float step = 0.077f;
        if (!inGame)
        {
            x = -0.33f;
            y = 0.21f;
            step = 0.085f;
        }
        const string buttonModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
        interfaceButton = create_button_control("interfaceButton", buttonModel, null, "ui_select_item", null,
            new Vector(x, y, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
        interfaceButton!.set_unknown335(true);
        keymapButton = create_button_control("keymapButton", buttonModel, null, "ui_select_item", null,
            new Vector(x, y - step, 0.0f), null, new Vector(0.13f, 0.025f, 0.0f), false, false, false, false, 0, 0, 0);
        keymapButton!.set_unknown335(true);
        videoButton = create_button_control("VideoButton", buttonModel, null, "ui_select_item", null,
            new Vector(x, y - step * 2, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
        videoButton!.set_unknown335(true);
        audioButton = create_button_control("AudioButton", buttonModel, null, "ui_select_item", null,
            new Vector(x, y - step * 3, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
        audioButton!.set_unknown335(true);
        if (!inGame)
        {
            creditsButton = create_button_control("CreditsButton", buttonModel, null, "ui_select_item", null,
                new Vector(x, y - step * 4, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
        }
        mainMenuButton = create_button_control("MainMenuButton", buttonModel, null, "ui_select_item", null,
            new Vector(x, y - step * 6, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, false, false, 0, 0, 0);
        mainMenuButton!.set_unknown335(true);

        x = (float)(x - 0.13);
        tabs[1] = create_text("InterfaceText", "ButtonText", new Vector(x, (float)(y + 0.015), 0.0f), null, 0.258f, 0.03f, 1.25f,
            (int)IDS_GENERAL, 1, 0, true);
        SetClickable(tabs[1], true);
        tabs[0] = create_text("keymapText", "ButtonText", new Vector(x, (float)(y + 0.015 - step), 0.0f), null, 0.258f, 0.03f,
            1.25f, (int)IDS_CONTROLS, 1, 0, true);
        SetClickable(tabs[0], true);
        tabs[2] = create_text("VideoText", "ButtonText", new Vector(x, (float)(y + 0.015 - step * 2), 0.0f), null, 0.258f, 0.03f,
            1.25f, (int)IDS_PERFORMANCE, 1, 0, true);
        SetClickable(tabs[2], true);
        tabs[3] = create_text("AudioText", "ButtonText", new Vector(x, (float)(y + 0.015 - step * 3), 0.0f), null, 0.258f, 0.03f,
            1.25f, (int)IDS_AUDIO, 1, 0, true);
        SetClickable(tabs[3], true);
        if (!inGame)
        {
            creditsText = create_text("CreditsText", "ButtonText", new Vector(x, (float)(y + 0.015 - step * 4), 0.0f), null, 0.258f,
                0.03f, 1.25f, (int)IDS_CREDITS, 1, 0, true);
            SetClickable(creditsText, true);
            mainMenuText = create_text("mainMenuText", "ButtonText", new Vector(x, (float)(y + 0.015 - step * 6), 0.0f), null, 0.258f,
                0.03f, 1.25f, (int)IDS_MAIN_MENU, 1, 0, true);
        }
        else
        {
            mainMenuText = create_text("mainMenuText", "ButtonText", new Vector(x, (float)(y + 0.015 - step * 6), 0.0f), null, 0.258f,
                0.03f, 1.25f, (int)IDS_RETURN_TO_GAME, 1, 0, true);
        }
        SetClickable(mainMenuText, true);
        mainMenuText!.color = colorLightBlue;

        y = 0.195f;
        if (!inGame)
        {
            y = 0.205f;
        }
        read_options(OPTIONS_FILE);
        string name;
        for (i = 0; i < OPTION_ROWS; i++)
        {
            float rowY = y - i * 0.035f;
            name = Text.Fit(CFormat.Sprintf("opt_titleText %d", i), 255);
            optTitleTexts[i] = create_text(name, "PageHeader", new Vector(-0.03f, rowY, 0.0f), null, 0.215f, 0.03f, 1.43f, 0,
                0, 0, false);
            name = Text.Fit(CFormat.Sprintf("opt_text %d", i), 255);
            optTexts[i] = create_text(name, "SubHeader", new Vector(0.0f, rowY, 0.0f), null, 0.215f, 0.03f, 1.0f, 0, 0, 0,
                false);
            SetClickable(optTexts[i], true);
            optTexts[i]!.mouseBlink = false;
            name = Text.Fit(CFormat.Sprintf("opt_toggle %d", i), 255);
            optToggles[i] = create_toggle_button(name, "Interface\\NeuroNet\\Inventory\\check.3db",
                "Interface\\NeuroNet\\Inventory\\repairblackbox.3db", "ui_shipview_select", null,
                new Vector(0.415f, rowY, 0.0f), null, new Vector(0.015f, 0.015f, 0.0f), false, false, false, false, (int)IDS_ENABLED,
                (int)IDS_DISABLED);
            optToggles[i]!.handle_message(BUTTON_SET_DRAW_WIRE, 1, 0);
            optToggles[i]!.customColor = colorGrey;
            name = Text.Fit(CFormat.Sprintf("opt_toggleText %d", i), 255);
            optToggleTexts[i] = create_text(name, "SubHeader", new Vector(0.28f, rowY - 0.003f, 0.0f), null, 0.22f, 0.03f, 0.9f,
                0, 2, 0, false);
            name = Text.Fit(CFormat.Sprintf("opt_scroll %d", i), 255);
            optScrolls[i] = create_scroll(name, new Vector(0.19f, y + 0.007f - i * 0.035f, -1.0f), 0.24f, 0.014f, 0, 100, 1,
                true);
            optScrolls[i]!.handle_message(SCROLL_SET_RANGE, 0, 100);
            MakeDiscrete(optScrolls[i]);
            name = Text.Fit(CFormat.Sprintf("opt_smallText %d", i), 255);
            optSmallTexts[i] = create_text(name, "HudSmall", new Vector(0.133f, rowY, 0.0f), null, 0.11f, 0.02f, 0.8f, 0, 2, 0,
                false);
            name = Text.Fit(CFormat.Sprintf("opt_scrollTextLeft %d", i), 255);
            optScrollTextsLeft[i] = create_text(name, "ToolTip", new Vector(0.26f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, 0.8f, 0,
                0, 0, false);
            name = Text.Fit(CFormat.Sprintf("opt_scrollTextRight %d", i), 255);
            optScrollTextsRight[i] = create_text(name, "ToolTip", new Vector(0.359f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, 0.8f,
                0, 2, 0, false);
            name = Text.Fit(CFormat.Sprintf("opt_smallBtn %d", i), 255);
            optSmallButtons[i] = create_button(name, "ui_select_item", new Vector(0.32f, rowY, 0.0f), new Vector(0.09f, 0.011f, 0.0f),
                false, false, 0, 0, 0);
            optSmallButtons[i]!.color = colorGrey;
            optSmallButtons[i]!.flush = true;
            name = Text.Fit(CFormat.Sprintf("opt_smallBtnText %d", i), 255);
            optSmallButtonTexts[i] = create_text(name, "ItemName", new Vector(0.32f, rowY - 0.003f, 0.0f), null, 0.18f, 0.03f, 0.9f,
                0, 1, 0, false);
        }

        firstOption = 0;
        optionsScroll = create_scroll("opt_rows_scroll", new Vector(0.445f, y + 0.015f, -1.0f), 0.015f,
            OPTION_ROWS * 0.035f - 0.005f, 0, OPTION_ROWS - 1, OPTION_ROWS, false);
        optionsScroll!.hide();

        optStaticBar = create_wire_static("opt_static_bar", new Vector(0.31f, 0.31f, -1.0f), new Vector(0.53f, 0.0295f, 0.0f), false,
            false, 0, WIRE_TOP);
        cancelButton = create_button("opt_cancel_btn", "ui_select_item", new Vector(0.301f, -0.295f, 0.0f),
            new Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, 0);
        defaultsButton = create_button("opt_set_defaults_btn", "ui_select_item", new Vector(-0.015f, -0.295f, 0.0f),
            new Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, 0);
        cancelButton!.color = colorGrey;
        defaultsButton!.color = colorGrey;
        cancelText = create_text("opt_cancel_txt", "ItemName", new Vector(0.301f, -0.297f, 0.0f), null, 0.27f, 0.03f, 1.0f,
            (int)IDS_CANCEL, 1, 0, false);
        defaultsText = create_text("opt_set_defaults_txt", "ItemName", new Vector(-0.015f, -0.297f, 0.0f), null, 0.27f,
            0.03f, 1.0f, (int)IDS_DEFAULT, 1, 0, false);
        UICycle? cycle = create_cycle("video_mode_cycle", new Vector(0.415f, 0.219f, -1.0f), 0.012f, 0.025f, 0, 0, 0, false);
        videoMode[0] = cycle;
        videoMode[1] = create_wire_static("video_mode_box", new Vector(0.604f, 0.412f, -1.0f), new Vector(0.22f, 0.025f, 0.0f),
            false, false, 0, WIRE_ALL_SIDES);
        videoMode[2] = create_wire_static("video_mode_box2", new Vector(0.842f, 0.412f, -1.0f), new Vector(0.013f, 0.025f, 0.0f),
            false, false, 0, WIRE_ALL_SIDES);
        videoMode[3] = create_text("video_mode_text", "ItemName", new Vector(0.301f, 0.202f, 0.0f), null, 0.219f, 0.03f,
            0.9f, 0, 1, 0, false);
        MakeDiscrete(cycle);
        SetClickable(videoMode[3], true);
        set_changed(false);
        hide_page3();
        hide_page2();

        read_key_groups(KEYS_FILE);
        keymapScroll = create_scroll("keymap_scroll", new Vector(0.415f, 0.135f, -1.0f), 0.015f, 0.39f, 0,
            keyGroups[0].size(), KEY_ROWS, false);
        for (j = 0; j < 3; j++)
        {
            name = Text.Fit(CFormat.Sprintf("IGroup_Btn_Row%d", j), 255);
            groupButtons[j] = create_button(name, "ui_select_item", new Vector((float)(j * 0.175 - 0.03), 0.19f, 0.0f),
                new Vector(0.07f, 0.015f, 0.0f), false, false, 0, 0, WIRE_ALL_SIDES);
            groupButtons[j]!.blinkOver = false;
        }
        groupTexts[0] = create_text("IGroup_Txt_Row1", "ItemName", new Vector(-0.028f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            0.9f, (int)IDS_SHIP_CONTROLS, 1, 0, false);
        groupTexts[1] = create_text("IGroup_Txt_Row2", "ItemName", new Vector(0.148f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            0.9f, (int)IDS_USER_INTERFACE, 1, 0, false);
        groupTexts[2] = create_text("IGroup_Txt_Row3", "ItemName", new Vector(0.324f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            0.9f, (int)IDS_MULTIPLAYER, 1, 0, false);
        for (i = 0; i < 3; i++)
        {
            SetClickable(groupTexts[i], true);
        }
        for (j = 0; j < KEY_ROWS; j++)
        {
            name = Text.Fit(CFormat.Sprintf("IBtn_Row%d", j), 255);
            keyButtons[j] = create_button(name, "ui_select_item", new Vector(0.34f, (float)(0.1745 - (j - 1) * 0.059), -1.0f),
                new Vector(0.15f, 0.0295f, 0.0f), false, false, 0, 0, WIRE_RIGHT | WIRE_LEFT);
            keyButtons[j]!.blinkOver = false;
            name = Text.Fit(CFormat.Sprintf("IBtn_alt_Row%d", j), 255);
            altKeyButtons[j] = create_button(name, "ui_select_item", new Vector(0.64f, (float)(0.1745 - (j - 1) * 0.059), -1.0f),
                new Vector(0.15f, 0.0295f, 0.0f), false, false, 0, 0, 0);
            altKeyButtons[j]!.sides = 0;
            name = Text.Fit(CFormat.Sprintf("ICommand_Row%d", j), 255);
            commandTexts[j] = create_text(name, "ItemName", new Vector(-0.014f, (float)(0.128f - (j + 0.5) * 0.0295f), 0.0f), null,
                0.196f, 0.03f, 1.1f, 0, 0, 0, false);
            SetClickable(commandTexts[j], true);
            commandTexts[j]!.mouseBlink = false;
            name = Text.Fit(CFormat.Sprintf("IKey_Row%d", j), 255);
            keyTexts[j] = create_text(name, "ItemName", new Vector(0.17f, (float)(0.133f - (j + 0.5) * 0.0295f), 0.0f), null,
                0.145f, 0.017f, 1.1f, 0, 1, 0, false);
            name = Text.Fit(CFormat.Sprintf("IKey_alt_Row%d", j), 255);
            altKeyTexts[j] = create_text(name, "ItemName", new Vector(0.316f, (float)(0.133f - (j + 0.5) * 0.0295f), 0.0f), null,
                0.145f, 0.017f, 1.1f, 0, 1, 0, false);
            SetClickable(keyTexts[j], true);
            SetClickable(altKeyTexts[j], true);
        }
        keymapColumn1 = create_text("keymap_col1", "ItemName", new Vector(0.17f, 0.153f, 0.0f), null, 0.145f, 0.017f, 1.1f,
            (int)IDS_PRIMARY, 1, 0, false);
        keymapColumn2 = create_text("keymap_col2", "ItemName", new Vector(0.316f, 0.153f, 0.0f), null, 0.145f, 0.017f, 1.1f,
            (int)IDS_SECONDARY, 1, 0, false);
        for (i = 0; i < OPTION_ROWS; i++)
        {
            name = Text.Fit(CFormat.Sprintf("Istatics_Row%d", i), 255);
            rowFrames[i] = create_wire_static(name, new Vector(0.287f, (float)(0.1745 - (i - 1) * 0.059), -1.0f),
                new Vector(0.53f, 0.0295f, 0.0f), false, false, 0, WIRE_TOP);
        }
        rowFrames[13]!.flush = true;
        fill_key_rows(0);
        hide_page0();

        RichTextWin? credits = create_rich_text("CreditsMessageText", 0.5f, 0.44f, new Vector(-0.113f, 0.208f, -1.0f), false);
        creditsMessage = credits;
        credits!.clear();
        creditsSpeed = 20.0;
        RenderDisplayList infocards = new RenderDisplayList();
        for (i = 0; i < 20; i++)
        {
            credits.append(new ParagraphNode());
        }
        for (uint ids = IDS_CREDITS_FIRST; ids <= IDS_CREDITS_LAST; ids++)
        {
            RichText_ReadInfocard(ids, infocards);
        }
        credits.append(infocards);
        infocards.Delete();
        if (!inGame)
        {
            HideCredits(this);
        }

        setKeyFrame = create_static("SetKeyFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
            new Vector(0.0f, 0.0f, -1.0f), null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        setKeyText1 = create_text("SetKeyFrameText1", "ConfirmText", new Vector(-0.011f, 0.08f, 0.0f), null, 0.27f, 0.03f,
            1.5f, (int)IDS_PRESS_NEW_KEY_FOR, 1, 0, false);
        setKeyText2 = create_text("SetKeyFrameText2", "ConfirmText", new Vector(-0.011f, 0.04f, 0.0f), null, 0.27f, 0.03f,
            1.5f, 0, 1, 0, false);
        setKeyText3 = create_text("SetKeyFrameText3", "ConfirmText", new Vector(-0.011f, -0.006f, 0.0f), null, 0.27f, 0.03f,
            1.5f, 0, 1, 0, false);
        setKeyOverwriteButton = create_button("SetKeyOverwriteBtn", "ui_select_item", new Vector(-0.112f, -0.07f, 0.0f),
            new Vector(0.1f, 0.021f, 0.0f), false, false, 0, 0, 0);
        setKeyCancelButton = create_button("SetKeyCancelBtn", "ui_select_item", new Vector(0.112f, -0.07f, 0.0f),
            new Vector(0.1f, 0.021f, 0.0f), false, false, 0, 0, 0);
        setKeyCancelButton!.flush = true;
        setKeyOverwriteText = create_text("keymap_keyBtnText1", "ButtonText", new Vector(-0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
            1.5f, (int)IDS_CONTINUE, 1, 0, false);
        setKeyCancelText = create_text("keymap_keyBtnText2", "ButtonText", new Vector(0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
            1.5f, (int)IDS_CANCEL, 1, 0, false);
        HidePrompt(this);

        hide_rows(false);
        hide_rows(true);
        hide_page1();
        if (inGame)
        {
            show_page1();
        }
        set_offset(new Vector(0.0f, 0.0f, -1.0f));
        move_to(transform.Translation);
        zOrder = 100;
        layer = 6;
        settingUp = false;
        if (!base.setup(parent, menu))
        {
            closed = true;
            return false;
        }
        return true;
    }

    public override void update()
    {
        base.update();
        double delta = Timing_GetDelta();

        Win3D?[] left = new Win3D?[] { interfaceButton, keymapButton, videoButton, audioButton, creditsButton, mainMenuButton };
        Win3D?[] right = new Win3D?[] { tabs[1], tabs[0], tabs[2], tabs[3], creditsText, mainMenuText };
        void slideTabs()
        {
            for (int i = 0; i < 6; i++)
            {
                double x = (6 - i) * 0.1 + slide;
                if (x > 0.0)
                {
                    left[i]!.move_to(new Vector(0.0f, 0.0f, 0.0f));
                    right[i]!.move_to(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    left[i]!.move_to(new Vector((float)x, 0.0f, 0.0f));
                    right[i]!.move_to(new Vector((float)x, 0.0f, 0.0f));
                }
            }
        }
        if (delta > 0.2)
        {
            delta = 0.2;
        }
        if (slide < 1.0 && !inGame && !slidingOut)
        {
            slide += delta * 1.5;
            slideTabs();
            if (slide > 0.0)
            {
                show_page1();
                show_page1();
                pageChosen = false;
                box!.move_to(new Vector(0.0f, 0.0f, 0.0f));
                slide = 1.0;
            }
            else
            {
                box!.move_to(new Vector((float)(slide * -1.2), 0.0f, 0.0f));
            }
            if (slide > -0.8 && slide < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        else if (slidingOut && !inGame)
        {
            if (delta > 0.03)
            {
                delta = 0.03;
            }
            slide -= delta * 1.5;
            slideTabs();
            if (slide + 0.6 > 0.0)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
            if (slide < -1.0)
            {
                for (int i = 0; i < 6; i++)
                {
                    left[i]!.hide();
                    right[i]!.hide();
                }
                closed = true;
                neuroNetDialogOpen = false;
                return;
            }
            box!.move_to(new Vector((float)(slide * -1.2), 0.0f, 0.0f));
        }

        if (!inGame)
        {
            if (pageChosen)
            {
                if (delta > 0.03)
                {
                    delta = 0.03;
                }
                turn += delta * turnSpeed;
                if (turn >= 180.0)
                {
                    turn = 0.0;
                    ShowChosenPage(this);
                    turnedOver = !turnedOver;
                    pageChosen = false;
                }
                Matrix3 orientation = RotateMatrix(new Vector((float)(turnedOver ? turn + 180.0 : turn), 0.0f, 0.0f));
                DALib.Engine.SetOrientation(box!.@object.get_instance(), orientation);
                DALib.Engine.UpdateInstance(box.@object.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
            }
        }
        else
        {
            ShowChosenPage(this);
            pageChosen = false;
        }

        if (page == PAGE_CREDITS && !pageChosen)
        {
            creditsScroll += delta * creditsSpeed;
            creditsMessage!.set_scroll(0, DoubleToInt(creditsScroll));
        }

        if (confirmingDisplay)
        {
            confirmTime -= delta;
            if (confirmTime <= 0.0)
            {
                cancel();
                return;
            }
            string text = Text.Fit(CFormat.Sprintf("%1.0f", confirmTime), 31);
            SetText(setKeyText3, text);
        }
    }

    public override void draw()
    {
        NeuroNet_FlushControls();
        for (Win3D? window = child; window != null; window = window.next)
        {
            if (window.visible)
            {
                if (window.as_control() == setKeyFrame)
                {
                    NeuroNet_FlushControls();
                }
                window.draw();
            }
        }
    }

    public void hide_rows(bool hide)
    {
        if (page == PAGE_KEYS)
        {
            for (int i = 0; i < KEY_ROWS; i++)
            {
                if (hide)
                {
                    keyButtons[i]!.hide();
                    altKeyButtons[i]!.hide();
                    SetClickable(keyTexts[i], false);
                    SetClickable(altKeyTexts[i], false);
                    commandTexts[i]!.hide();
                    keyTexts[i]!.hide();
                    altKeyTexts[i]!.hide();
                    rowFrames[i]!.hide();
                }
                else
                {
                    keyButtons[i]!.show();
                    altKeyButtons[i]!.show();
                    commandTexts[i]!.show();
                    keyTexts[i]!.show();
                    altKeyTexts[i]!.show();
                    rowFrames[i]!.show();
                    SetClickable(keyTexts[i], true);
                    SetClickable(altKeyTexts[i], true);
                }
            }
            if (!hide)
            {
                keymapScroll!.show();
                rowFrames[13]!.show();
                return;
            }
            keymapScroll!.hide();
            rowFrames[13]!.hide();
        }
        else if (page == PAGE_INTERFACE || page == PAGE_AUDIO || page == PAGE_VIDEO)
        {
            for (int i = 0; i < OPTION_ROWS; i++)
            {
                if (hide)
                {
                    optToggles[i]!.hide();
                    optScrolls[i]!.hide();
                    optSmallButtons[i]!.hide();
                    optSmallButtonTexts[i]!.hide();
                    SetClickable(optTexts[i], false);
                }
                else
                {
                    SetClickable(optTexts[i], true);
                }
            }
            if (!hide)
            {
                scroll_options(firstOption);
                return;
            }
            optionsScroll!.hide();
        }
        if (hide)
        {
            creditsMessage!.hide();
        }
    }

    public void show_prompt()
    {
        SetTextResource(setKeyOverwriteText, IDS_CONTINUE);
        SetTextResource(setKeyCancelText, IDS_CANCEL);
        setKeyFrame!.show();
        hide_rows(true);
        setKeyOverwriteButton!.show();
        setKeyCancelButton!.show();
        setKeyOverwriteText!.show();
        setKeyCancelText!.show();
        setKeyText1!.show();
        if (confirmingDisplay || awaitingKey)
        {
            setKeyText2!.show();
            setKeyText3!.show();
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == TEXT_MOUSE_OVER || message == WIN_MOUSE_OVER)
        {
            if (page != PAGE_KEYS)
            {
                if (page == PAGE_INTERFACE && (IsControl(arg1, videoMode[0]) || IsControl(arg1, videoMode[3])))
                {
                    for (int i = 0; i < OPTION_ROWS; i++)
                    {
                        if (interfaceOptions[i].ids == IDS_OPTION_RESOLUTION)
                        {
                            show_row_tip(i);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < OPTION_ROWS; i++)
                    {
                        if (IsControl(arg1, optTexts[i]) || IsControl(arg1, optToggles[i]) ||
                            IsControl(arg1, optToggleTexts[i]) || IsControl(arg1, optScrolls[i]) ||
                            IsControl(arg1, optSmallTexts[i]) || IsControl(arg1, optSmallButtons[i]) ||
                            IsControl(arg1, optSmallButtonTexts[i]))
                        {
                            show_row_tip(i);
                        }
                    }
                }
            }
            else
            {
                for (int i = 0; i < KEY_ROWS; i++)
                {
                    if (IsControl(arg1, keyTexts[i]) || IsControl(arg1, altKeyTexts[i]))
                    {
                        Rollover_ShowAt(IDS_KEY_ASSIGNMENT_TIP, 0.0f, 0.2f);
                    }
                    else if (IsControl(arg1, commandTexts[i]))
                    {
                        show_row_tip(i);
                    }
                }
            }
        }
        if (message == WIN_HANDLES_TOOLTIP && slide < 0.0)
        {
            return 1;
        }
        if (pageChosen)
        {
            return 0;
        }

        if (questionShown)
        {
            if (message == WIN_CLICKED)
            {
                if (IsControl(arg1, setKeyOverwriteButton))
                {
                    if (page == PAGE_KEYS)
                    {
                        KeyMap_SaveUser(KeyMap_GetUserPath());
                    }
                    else
                    {
                        if (confirmingDisplay)
                        {
                            confirmingDisplay = false;
                            displayWidth = chosenWidth;
                            displayDeep = chosenDeep;
                            layout_rows(IDS_OPTION_RESOLUTION);
                        }
                        read_row_values();
                    }
                    set_changed(false);
                    show_question(false);
                    HideShownPage(this);
                    if (!pageChanged)
                    {
                        press_button();
                    }
                    PerfOptions.Save(PERF_OPTIONS_FILE);
                    return 1;
                }
                if (IsControl(arg1, setKeyCancelButton))
                {
                    cancel();
                    return 1;
                }
            }
        }
        else if (confirmingDisplay)
        {
            if (message == WIN_CLICKED)
            {
                if (IsControl(arg1, setKeyOverwriteButton))
                {
                    confirmingDisplay = false;
                    HidePrompt(this);
                    hide_rows(false);
                    for (int i = 0; i < OPTION_ROWS; i++)
                    {
                        SetClickable(optTexts[i], true);
                    }
                    displayWidth = chosenWidth;
                    displayDeep = chosenDeep;
                    layout_rows(IDS_OPTION_RESOLUTION);
                    update_changed(-1, -1.0f);
                    return 1;
                }
                if (IsControl(arg1, setKeyCancelButton))
                {
                    set_resolution(displayWidth, displayDeep);
                    confirmingDisplay = false;
                    HidePrompt(this);
                    hide_rows(false);
                    for (int i = 0; i < OPTION_ROWS; i++)
                    {
                        SetClickable(optTexts[i], true);
                    }
                    chosenWidth = displayWidth;
                    chosenDeep = displayDeep;
                    layout_rows(IDS_OPTION_RESOLUTION);
                    update_changed(-1, -1.0f);
                    return 1;
                }
            }
        }
        else if (awaitingKey)
        {
            if (message == WIN_CLICKED)
            {
                if (IsControl(arg1, setKeyOverwriteButton))
                {
                    KeyBinding old = awaitingAltKey ? awaitedKey.second : awaitedKey.first;
                    if (keyFound)
                    {
                        StdVector<PreferenceKey> others = get_group_keys(foundGroup);
                        PreferenceKey other = others[foundRow];
                        KeyBinding taken = foundAltKey ? other.second : other.first;
                        KeyMap_SetKey(awaitedKey.id, taken.key, taken.modifiers, old.key, old.modifiers);
                        KeyMap_SetKey(foundCommand, 0, 0, taken.key, taken.modifiers);
                        EndKeyWait(this);
                        set_changed(true);
                        read_key_groups(KEYS_FILE);
                        fill_key_rows(GetScrollPos(keymapScroll));
                        keyFound = false;
                        return 1;
                    }
                    KeyMap_SetKey(awaitedKey.id, 0, 0, old.key, old.modifiers);
                    set_changed(true);
                    read_key_groups(KEYS_FILE);
                    fill_key_rows(GetScrollPos(keymapScroll));
                    EndKeyWait(this);
                    return 1;
                }
                if (IsControl(arg1, setKeyCancelButton))
                {
                    EndKeyWait(this);
                    return 1;
                }
            }
        }
        else
        {
            switch (message)
            {
                case WIN_CLICKED:
                    switch (page)
                    {
                        case PAGE_KEYS:
                            {
                                for (int g = 0; g < 3; g++)
                                {
                                    if (IsControl(arg1, groupButtons[g]))
                                    {
                                        choose_key_group(g);
                                    }
                                }
                                string? user = KeyMap_GetUserPath();
                                string? standard = KeyMap_GetDefaultPath();
                                if (IsControl(arg1, defaultsButton))
                                {
                                    KeyMap_LoadUser(standard);
                                    set_changed(true);
                                    read_key_groups(KEYS_FILE);
                                    fill_key_rows(GetScrollPos(keymapScroll));
                                }
                                else if (IsControl(arg1, cancelButton))
                                {
                                    if (KeyMap_LoadUser(user) == 0)
                                    {
                                        KeyMap_LoadUser(standard);
                                    }
                                    set_changed(false);
                                    read_key_groups(KEYS_FILE);
                                    fill_key_rows(GetScrollPos(keymapScroll));
                                }
                                else
                                {
                                    for (int i = 0; i < KEY_ROWS; i++)
                                    {
                                        if (IsControl(arg1, keyButtons[i]))
                                        {
                                            await_key(GetScrollPos(keymapScroll) + i, false);
                                        }
                                        else if (IsControl(arg1, altKeyButtons[i]))
                                        {
                                            await_key(GetScrollPos(keymapScroll) + i, true);
                                        }
                                    }
                                }
                            }
                            break;
                        case PAGE_INTERFACE:
                        case PAGE_AUDIO:
                        case PAGE_VIDEO:
                            {
                                StdVector<PreferenceOption> options = page == PAGE_INTERFACE ? interfaceOptions :
                                    page == PAGE_AUDIO ? audioOptions : videoOptions;
                                if (IsControl(arg1, cancelButton))
                                {
                                    restore_row_values(true);
                                    set_changed(false);
                                }
                                else if (IsControl(arg1, defaultsButton))
                                {
                                    for (int i = 0; i < options.size(); i++)
                                    {
                                        PreferenceOption option = options[i].Clone();
                                        if (option.single || option.percent == -1)
                                        {
                                            continue;
                                        }
                                        if (option.slider)
                                        {
                                            set_slider_option(option.ids, option.percent, -1);
                                        }
                                        else
                                        {
                                            set_check_option(option.ids, option.percent, -1);
                                        }
                                    }
                                    PerfOptions.CallbackClass? detail = PerfOptions.FindCallback("default_graphics");
                                    set_slider_option(IDS_OPTION_GRAPHICS_DETAIL, FloatToInt(detail!.applied * 100.0f), -1);
                                    if (page == PAGE_INTERFACE)
                                    {
                                        uint geometry = 0;
                                        ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry);
                                        uint ability = 0;
                                        ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.Ability3, out ability);
                                        ability >>= 20;
                                        layout_rows(-1);
                                        uint width;
                                        int depth;
                                        if (geometry != 0)
                                        {
                                            width = 1024;
                                            depth = 32;
                                        }
                                        else
                                        {
                                            width = 800;
                                            depth = ability > 16 ? 32 : 16;
                                        }
                                        chosenWidth = width;
                                        int position = -1;
                                        for (int j = 0; j < 10; j++)
                                        {
                                            if (available[j] && resolutions[j].width == width && resolutions[j].depth == depth)
                                            {
                                                position = offeredIndex[j];
                                                break;
                                            }
                                        }
                                        if (position == -1)
                                        {
                                            position = 0;
                                        }
                                        int row = FindInterfaceRow(this, IDS_OPTION_RESOLUTION);
                                        if (row >= 0)
                                        {
                                            videoMode[0]!.handle_message(SCROLL_SET_RANGE, 0, offered - 1);
                                            videoMode[0]!.handle_message(SCROLL_SET_POS, position, 0);
                                            set_slider_option(IDS_OPTION_RESOLUTION, position, row);
                                        }
                                    }
                                    else
                                    {
                                        layout_rows(-1);
                                    }
                                    update_changed(-1, -1.0f);
                                }
                                else
                                {
                                    for (int i = 0; i < OPTION_ROWS; i++)
                                    {
                                        if (IsControl(arg1, optToggles[i]))
                                        {
                                            int state = (int)GetToggleState(optToggles[i]);
                                            int ids = GetPageOption(this, i).ids;
                                            set_check_option(ids, state, i);
                                        }
                                        else if (page == PAGE_INTERFACE && IsControl(arg1, optSmallButtons[i]))
                                        {
                                            set_check_option(GetPageOption(this, i).ids, 0, i);
                                        }
                                    }
                                }
                            }
                            break;
                        case PAGE_CREDITS:
                            if (IsControl(arg1, defaultsButton))
                            {
                                creditsScroll = 0.0;
                            }
                            break;
                    }

                    if (IsControl(arg1, keymapButton))
                    {
                        Press(this, PAGE_KEYS);
                    }
                    else if (IsControl(arg1, interfaceButton))
                    {
                        Press(this, PAGE_INTERFACE);
                    }
                    else if (IsControl(arg1, audioButton))
                    {
                        Press(this, PAGE_AUDIO);
                    }
                    else if (IsControl(arg1, videoButton))
                    {
                        Press(this, PAGE_VIDEO);
                    }
                    else if (IsControl(arg1, creditsButton))
                    {
                        Press(this, PAGE_CREDITS);
                    }
                    if (IsControl(arg1, closeButton) || IsControl(arg1, mainMenuButton))
                    {
                        Press(this, BUTTON_ACCEPT);
                    }
                    break;

                case WIN_RELEASED_OUTSIDE:
                    if (page == PAGE_AUDIO)
                    {
                        for (int i = 0; i < OPTION_ROWS; i++)
                        {
                            if (IsControl(arg1, optScrolls[i]))
                            {
                                int ids = GetPageOption(this, i).ids;
                                if (ids == IDS_OPTION_VOICE_VOLUME)
                                {
                                    InterfaceSound_Stop(INTERFACE_SOUND_VOICE_TEST);
                                }
                                if (ids == IDS_OPTION_SFX_VOLUME)
                                {
                                    InterfaceSound_Stop(INTERFACE_SOUND_EFFECTS_TEST);
                                }
                                if (ids == IDS_OPTION_MUSIC_VOLUME)
                                {
                                    InterfaceSound_Stop(INTERFACE_SOUND_MUSIC_TEST);
                                }
                            }
                        }
                    }
                    break;

                case SCROLL_CHANGED:
                    if (IsControl(arg1, optionsScroll))
                    {
                        if (arg2.AsInt() != firstOption)
                        {
                            scroll_options(arg2.AsInt());
                        }
                        break;
                    }
                    switch (page)
                    {
                        case PAGE_KEYS:
                            if (IsControl(arg1, keymapScroll))
                            {
                                fill_key_rows(arg2.AsInt());
                            }
                            break;
                        case PAGE_INTERFACE:
                            for (int i = 0; i < OPTION_ROWS; i++)
                            {
                                if (IsControl(arg1, optScrolls[i]))
                                {
                                    set_slider_option(GetPageOption(this, i).ids, arg2.AsInt(), i);
                                }
                            }
                            if (IsControl(arg1, videoMode[0]))
                            {
                                set_slider_option(IDS_OPTION_RESOLUTION, arg2.AsInt(), FindInterfaceRow(this, IDS_OPTION_RESOLUTION));
                            }
                            break;
                        case PAGE_AUDIO:
                            for (int i = 0; i < OPTION_ROWS; i++)
                            {
                                if (IsControl(arg1, optScrolls[i]))
                                {
                                    set_slider_option(GetPageOption(this, i).ids, arg2.AsInt(), i);
                                }
                            }
                            break;
                        case PAGE_VIDEO:
                            for (int i = 0; i < OPTION_ROWS; i++)
                            {
                                if (IsControl(arg1, optScrolls[i]))
                                {
                                    set_slider_option(GetPageOption(this, i).ids, arg2.AsInt(), i);
                                }
                            }
                            break;
                    }
                    break;
            }
        }
        return 0;
    }

    private static readonly int[] take_key_reserved = new int[] { VK_SHIFT, VK_CONTROL, VK_MENU, VK_ESCAPE, VK_F1, KEY_BUTTON0, VK_LWIN, VK_RWIN };

    public bool take_key(int key, int modifiers)
    {
        foreach (int r in take_key_reserved)
        {
            if (key == r)
            {
                return false;
            }
        }

        foundRow = -1;
        foundAltKey = false;
        for (int g = 0; g < 4 && foundRow == -1; g++)
        {
            StdVector<PreferenceKey> keys = get_group_keys(g);
            for (int j = 0; j < keys.size() && foundRow == -1; j++)
            {
                if (key == keys[j].first.key && keys[j].first.modifiers == modifiers)
                {
                    foundRow = j;
                    foundGroup = g;
                    foundCommand = keys[j].id;
                    foundAltKey = false;
                    keyFound = true;
                }
                else if (key == keys[j].second.key && keys[j].second.modifiers == modifiers)
                {
                    foundRow = j;
                    foundGroup = g;
                    foundCommand = keys[j].id;
                    foundAltKey = true;
                    keyFound = true;
                }
            }
        }

        if (foundRow < 0)
        {
            KeyBinding old = awaitingAltKey ? awaitedKey.second : awaitedKey.first;
            KeyMap_SetKey(awaitedKey.id, key, modifiers, old.key, old.modifiers);
            set_changed(true);
            read_key_groups(KEYS_FILE);
            fill_key_rows(GetScrollPos(keymapScroll));
            EndKeyWait(this);
            return true;
        }

        for (int i = 0; i < KEY_ROWS; i++)
        {
            keyButtons[i]!.hide();
            altKeyButtons[i]!.hide();
            rowFrames[i]!.hide();
        }
        string name = "";
        PreferenceKey other = get_group_keys(foundGroup)[foundRow];
        KeyMap_GetKeyName(foundAltKey ? other.second : other.first, ref name, 256);
        setKeyText1!.set_text(name);
        SetTextResource(setKeyText2, IDS_ALREADY_MAPPED_TO);
        SetTextResource(setKeyText3, (uint)other.ids);
        SetTextResource(setKeyOverwriteText, IDS_CONTINUE);
        show_prompt();
        return true;
    }

    public override bool handle_command(int message, MsgArg arg1, MsgArg arg2)
    {
        return false;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (awaitingKey)
        {
            if (@event!.key == KEY_BUTTON0)
            {
                return true;
            }
            if (@event.type != WINEVENT_PRESSED || take_key(@event.key, 0))
            {
                return true;
            }
        }
        return false;
    }

    public override bool on_key(int key, in WinKey state)
    {
        if (awaitingKey)
        {
            if (!state.down)
            {
                return false;
            }
            int held = KeyMap_GetModifiers();
            if (key == VK_F4)
            {
                if (held == KEYMOD_ALT)
                {
                    return false;
                }
            }
            else if (key == VK_PRINT)
            {
                return false;
            }
            else if (key == VK_ESCAPE)
            {
                EndKeyWait(this);
                return true;
            }
            int modifiers = 0;
            if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_SHIFT) & 0x8000) != 0)
            {
                modifiers = KEYMOD_SHIFT;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_CONTROL) & 0x8000) != 0)
            {
                modifiers = KEYMOD_CONTROL;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VK_MENU) & 0x8000) != 0)
            {
                modifiers = KEYMOD_ALT;
            }
            take_key(key, modifiers);
            return true;
        }

        if (!state.down || key != VK_ESCAPE)
        {
            return false;
        }
        if (questionShown)
        {
            cancel();
            return true;
        }
        Press(this, BUTTON_CLOSE);
        StopTestSounds();
        return true;
    }

    public StdVector<PreferenceKey> get_group_keys(int group)
    {
        if (group >= 0 && group < 3)
        {
            return keyGroups[group].CloneDeep();
        }
        return new StdVector<PreferenceKey>(() => new PreferenceKey());
    }

    public StdVector<PreferenceKey> get_shown_group_keys()
    {
        return get_group_keys(group);
    }

    public void choose_key_group(int index)
    {
        group = index;
        int count = get_shown_group_keys().size();
        keymapScroll!.handle_message(SCROLL_SET_POS, 0, 0);
        keymapScroll.handle_message(SCROLL_SET_RANGE, 0, (uint)(count - 1));
        for (int i = 0; i < KEY_ROWS; i++)
        {
            if (i < count)
            {
                keyButtons[i]!.enabled = true;
                altKeyButtons[i]!.enabled = true;
                commandTexts[i]!.show();
                keyTexts[i]!.show();
                altKeyTexts[i]!.show();
            }
            else
            {
                keyButtons[i]!.enabled = false;
                altKeyButtons[i]!.enabled = false;
                commandTexts[i]!.hide();
                keyTexts[i]!.hide();
                altKeyTexts[i]!.hide();
            }
        }
        fill_key_rows(0);
        if (count <= KEY_ROWS)
        {
            keymapScroll.hide();
        }
        else
        {
            keymapScroll.show();
        }
        for (int j = 0; j < 3; j++)
        {
            if (j != index)
            {
                groupTexts[j]!.color = colorLightBlue;
            }
        }
        groupTexts[index]!.color = colorYellow;
    }

    public void show_page0()
    {
        if (page == PAGE_KEYS && !pageChosen)
        {
            return;
        }
        if (!pageChosen)
        {
            page = PAGE_KEYS;
            pageChosen = true;
            tabs[0]!.color = colorYellow;
            return;
        }
        choose_key_group(0);
        int i;
        for (i = 0; i < KEY_ROWS; i++)
        {
            commandTexts[i]!.show();
            keyTexts[i]!.show();
            keyButtons[i]!.show();
            altKeyTexts[i]!.show();
            altKeyButtons[i]!.show();
        }
        for (i = 0; i < OPTION_ROWS; i++)
        {
            rowFrames[i]!.show();
        }
        for (i = 0; i < 3; i++)
        {
            groupTexts[i]!.show();
            groupButtons[i]!.show();
        }
        keymapColumn1!.show();
        keymapColumn2!.show();
        cancelButton!.show();
        cancelText!.show();
        defaultsButton!.show();
        defaultsText!.show();
        screenTitle!.show();
        SetTextResource(screenTitle, IDS_CONTROL_OPTIONS);
        hide_rows(false);
        creditsMessage!.hide();
    }

    public void show_page1()
    {
        if (page == PAGE_INTERFACE && !pageChosen)
        {
            return;
        }
        if (!pageChosen)
        {
            page = PAGE_INTERFACE;
            pageChosen = true;
            tabs[1]!.color = colorYellow;
            return;
        }
        scroll_options(0);
        read_row_values();
        set_changed(false);
        cancelButton!.show();
        cancelText!.show();
        defaultsButton!.show();
        defaultsText!.show();
        screenTitle!.show();
        SetTextResource(screenTitle, IDS_GENERAL_OPTIONS);
        hide_rows(false);
        find_resolutions();
    }

    public void show_page2()
    {
        if (page == PAGE_VIDEO && !pageChosen)
        {
            return;
        }
        if (!pageChosen)
        {
            page = PAGE_VIDEO;
            pageChosen = true;
            tabs[2]!.color = colorYellow;
            return;
        }
        scroll_options(0);
        read_row_values();
        set_changed(false);
        cancelButton!.show();
        cancelText!.show();
        defaultsButton!.show();
        defaultsText!.show();
        screenTitle!.show();
        optStaticBar!.show();
        SetTextResource(screenTitle, IDS_PERFORMANCE_OPTIONS);
        hide_rows(false);
    }

    public void show_page3()
    {
        if (page == PAGE_AUDIO && !pageChosen)
        {
            return;
        }
        if (!pageChosen)
        {
            page = PAGE_AUDIO;
            pageChosen = true;
            tabs[3]!.color = colorYellow;
            return;
        }
        scroll_options(0);
        read_row_values();
        set_changed(false);
        cancelButton!.show();
        cancelText!.show();
        defaultsButton!.show();
        defaultsText!.show();
        screenTitle!.show();
        SetTextResource(screenTitle, IDS_AUDIO_OPTIONS);
        hide_rows(false);
    }

    public void show_page4()
    {
        if (page == PAGE_CREDITS && !pageChosen)
        {
            return;
        }
        if (!pageChosen)
        {
            page = PAGE_CREDITS;
            pageChosen = true;
            creditsText!.color = colorYellow;
            return;
        }
        SetTextResource(defaultsText, IDS_REPLAY);
        creditsScroll = 0.0;
        creditsMessage!.show();
        defaultsButton!.show();
        defaultsText!.show();
        screenTitle!.show();
        SetTextResource(screenTitle, IDS_CREDITS);
        hide_rows(false);
    }

    public void hide_page0()
    {
        if (pageChanged)
        {
            show_question(true);
            return;
        }
        int i;
        for (i = 0; i < KEY_ROWS; i++)
        {
            commandTexts[i]!.hide();
            keyTexts[i]!.hide();
            altKeyTexts[i]!.hide();
            keyButtons[i]!.hide();
            altKeyButtons[i]!.hide();
        }
        for (i = 0; i < OPTION_ROWS; i++)
        {
            rowFrames[i]!.hide();
        }
        for (i = 0; i < 3; i++)
        {
            groupTexts[i]!.hide();
            groupButtons[i]!.hide();
        }
        keymapColumn1!.hide();
        keymapColumn2!.hide();
        keymapScroll!.hide();
        cancelButton!.hide();
        cancelText!.hide();
        defaultsButton!.hide();
        defaultsText!.hide();
        screenTitle!.hide();
        tabs[0]!.color = colorLightBlue;
    }

    public void hide_page1()
    {
        if (pageChanged)
        {
            show_question(true);
            return;
        }
        for (int i = 0; i < OPTION_ROWS; i++)
        {
            optTitleTexts[i]!.hide();
            optTexts[i]!.hide();
            optToggles[i]!.hide();
            optScrolls[i]!.hide();
            optSmallTexts[i]!.hide();
            optScrollTextsLeft[i]!.hide();
            optScrollTextsRight[i]!.hide();
            optSmallButtons[i]!.hide();
            optSmallButtonTexts[i]!.hide();
            optToggleTexts[i]!.hide();
            optToggles[i]!.enabled = true;
        }
        videoMode[0]!.hide();
        videoMode[1]!.hide();
        videoMode[2]!.hide();
        videoMode[3]!.hide();
        optionsScroll!.hide();
        screenTitle!.hide();
        cancelButton!.hide();
        cancelText!.hide();
        defaultsButton!.hide();
        defaultsText!.hide();
        tabs[1]!.color = colorLightBlue;
    }

    public void hide_page2()
    {
        if (pageChanged)
        {
            show_question(true);
            return;
        }
        for (int i = 0; i < OPTION_ROWS; i++)
        {
            optTitleTexts[i]!.hide();
            optTexts[i]!.hide();
            optToggles[i]!.hide();
            optScrolls[i]!.hide();
            optSmallTexts[i]!.hide();
            optScrollTextsLeft[i]!.hide();
            optScrollTextsRight[i]!.hide();
            optSmallButtons[i]!.hide();
            optSmallButtonTexts[i]!.hide();
            optToggleTexts[i]!.hide();
        }
        optionsScroll!.hide();
        screenTitle!.hide();
        cancelButton!.hide();
        cancelText!.hide();
        defaultsButton!.hide();
        defaultsText!.hide();
        optStaticBar!.hide();
        tabs[2]!.color = colorLightBlue;
    }

    public void hide_page3()
    {
        if (pageChanged)
        {
            show_question(true);
            return;
        }
        for (int i = 0; i < OPTION_ROWS; i++)
        {
            optTitleTexts[i]!.hide();
            optTexts[i]!.hide();
            optToggles[i]!.hide();
            optScrolls[i]!.hide();
            optSmallTexts[i]!.hide();
            optScrollTextsLeft[i]!.hide();
            optScrollTextsRight[i]!.hide();
            optSmallButtons[i]!.hide();
            optSmallButtonTexts[i]!.hide();
            optToggleTexts[i]!.hide();
        }
        optionsScroll!.hide();
        screenTitle!.hide();
        cancelButton!.hide();
        cancelText!.hide();
        defaultsButton!.hide();
        defaultsText!.hide();
        tabs[3]!.color = colorLightBlue;
    }

    public bool tab_center(int tab, ref global::Liberty.Platform.Interop.Point center)
    {
        ButtonControl?[] buttons = new ButtonControl?[] { keymapButton, interfaceButton, videoButton, audioButton };
        if (tab < 0 || tab >= buttons.Length || buttons[tab] == null)
        {
            return false;
        }
        return WorldToPixel(buttons[tab]!.mouse_area_transform().Translation, ref center);
    }

    public void press_button()
    {
        if (button != BUTTON_ACCEPT && button != BUTTON_CLOSE)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_WINDOW_OPEN);
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_NAV_MAP_EXPAND);
        }
        switch (button)
        {
            case PAGE_KEYS:
                show_page0();
                return;
            case PAGE_INTERFACE:
                show_page1();
                return;
            case PAGE_VIDEO:
                show_page2();
                return;
            case PAGE_AUDIO:
                show_page3();
                return;
            case PAGE_CREDITS:
                show_page4();
                return;
            case BUTTON_ACCEPT:
                if (!inGame)
                {
                    slidingOut = true;
                    slide = 0.0;
                    keymapButton!.enabled = false;
                    interfaceButton!.enabled = false;
                    videoButton!.enabled = false;
                    audioButton!.enabled = false;
                    mainMenuButton!.enabled = false;
                    HideShownPage(this);
                    PerfOptions.Save(PERF_OPTIONS_FILE);
                    return;
                }
                closed = true;
                Pause_Resume(mouseShown);
                neuroNetDialogOpen = false;
                PerfOptions.Save(PERF_OPTIONS_FILE);
                Win3D_Destroy(this);
                return;
            case BUTTON_CLOSE:
                closed = true;
                neuroNetDialogOpen = false;
                if (inGame)
                {
                    Pause_Resume(mouseShown);
                    PerfOptions.Save(PERF_OPTIONS_FILE);
                    Win3D_Destroy(this);
                }
                return;
        }
    }

    public bool find_display_mode(DisplayMode? mode, uint width, uint height, int bits)
    {
        mode!.width = 0;
        mode.height = 0;
        uint count = 0;
        ClientDALib.Pipeline!.GetDisplayModeCount(out count);
        for (uint i = 0; i < count; i++)
        {
            global::Liberty.Graphics.DisplayMode info;
            if (ClientDALib.Pipeline.GetDisplayMode(i, out info) != global::Liberty.Graphics.GraphicsResult.Ok ||
                info.PixelFormat == global::Liberty.Graphics.PixelFormat.P8)
            {
                continue;
            }
            if (width != 0 && width != info.Width)
            {
                continue;
            }
            if (height != 0 && height != info.Height)
            {
                continue;
            }
            uint formatBits = pf_to_pixel_format(info.PixelFormat)!.bits;
            if (bits > 0)
            {
                if ((uint)bits != formatBits)
                {
                    continue;
                }
            }
            else if ((uint)mode.color_bpp != formatBits)
            {
                continue;
            }
            if (info.Width * 3 == info.Height * 4)
            {
                mode.width = info.Width;
                mode.height = info.Height;
                break;
            }
        }
        return mode.width > 0 && mode.height > 0;
    }

    public void read_key_groups(string? file)
    {
        foreach (StdVector<PreferenceKey> keys in keyGroups)
        {
            keys.clear();
        }
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not open %s", "Lancer/nn/NN_Preferences.cpp", 1970, file);
            return;
        }
        int group = -1;
        while (ini.read_header())
        {
            if (ini.is_header("Group"))
            {
                group = -1;
                while (ini.read_value())
                {
                    if (ini.is_value("group_num"))
                    {
                        group = ini.get_value_int(0);
                    }
                    else if (ini.is_value("name") && group >= 0 && group < 3)
                    {
                        groupNames[group] = ini.get_value_int(0);
                    }
                }
                if (group == 1)
                {
                    PreferenceKey key = new PreferenceKey();
                    key.first.id = 0;
                    key.first.key = -1;
                    key.first.modifiers = 0;
                    key.id = 0;
                    key.kind = 1;
                    key.ids = (int)IDS_SELECT_MOVE;
                    key.info = (int)IDS_SELECT_MOVE_INFO;
                    key.changeable = false;
                    keyGroups[1].push_back(key);
                }
            }
            if (ini.is_header("Key"))
            {
                int id = -1;
                while (ini.read_value())
                {
                    if (ini.is_value("id"))
                    {
                        string? name = ini.get_value_string();
                        if (CRuntime.atoi(name) != -1)
                        {
                            KeyCmd? cmd = KeyMap_FindCmd(name);
                            if (cmd != null)
                            {
                                id = cmd.id;
                            }
                        }
                        else
                        {
                            id = -1;
                        }
                    }
                }
                add_key_row(id, group);
            }
        }
        ini.close();
    }

    public void add_key_row(int id, int group)
    {
        if (group < 0 || group > 3)
        {
            return;
        }
        PreferenceKey key = new PreferenceKey();
        int name = -1;
        int info = -1;
        key.changeable = true;
        if (id >= 0)
        {
            if (KeyMap_GetKey(id, key.first))
            {
                key.kind = KeyMap_GetAltKey(id, key.second) ? 2 : 1;
            }
            else
            {
                key.kind = 3;
            }
            KeyCmd? cmd = KeyMap_FindCmd(id);
            if (cmd != null)
            {
                if (cmd.ids_name != 0)
                {
                    name = cmd.ids_name;
                    if (id == USER_PAUSE)
                    {
                        key.changeable = false;
                    }
                }
                if (cmd.ids_info != 0)
                {
                    info = cmd.ids_info;
                }
            }
            key.id = id;
        }
        else
        {
            key.kind = 0;
            key.id = 0;
        }
        key.ids = name;
        key.info = info;
        if (group < 3)
        {
            keyGroups[group].push_back(key);
        }
    }

    public void fill_key_rows(int first)
    {
        StdVector<PreferenceKey> keys = get_shown_group_keys();
        if ((nuint)(uint)first > (nuint)keys.size() - (nuint)KEY_ROWS)
        {
            return;
        }
        string name = "";
        for (int i = 0; i < KEY_ROWS; i++)
        {
            if ((uint)(first + i) >= (uint)keys.size())
            {
                continue;
            }
            PreferenceKey key = keys[first + i];
            TextControl firstText = keyTexts[i]!;
            TextControl secondText = altKeyTexts[i]!;
            commandTexts[i]!.color = colorLightBlue;
            keyButtons[i]!.sides = WIRE_RIGHT | WIRE_LEFT;
            if (key.changeable)
            {
                firstText.color = colorLightBlue;
                secondText.color = colorLightBlue;
            }
            else
            {
                firstText.color = colorGrey;
                secondText.color = colorGrey;
            }
            switch (key.kind)
            {
                case 1:
                    KeyMap_GetKeyName(key.first, ref name, 256);
                    firstText.set_text(name);
                    if (key.changeable)
                    {
                        secondText.set_text("");
                    }
                    else
                    {
                        secondText.set_text(name);
                    }
                    break;
                case 2:
                    KeyMap_GetKeyName(key.first, ref name, 256);
                    firstText.set_text(name);
                    KeyMap_GetKeyName(key.second, ref name, 256);
                    secondText.set_text(name);
                    break;
                default:
                    firstText.set_text("");
                    secondText.set_text("");
                    break;
            }
            if (key.ids > 0)
            {
                SetTextResource(commandTexts[i], (uint)key.ids);
            }
            else
            {
                SetText(commandTexts[i], "");
            }
        }
    }

    public void await_key(int row, bool second)
    {
        StdVector<PreferenceKey> keys = get_shown_group_keys();
        PreferenceKey key = keys[row];
        if (key.kind == 0 || !key.changeable)
        {
            return;
        }
        awaitingKey = true;
        Win3D_SetCapture(this);
        awaitedKey.CopyFrom(key);
        SetTextResource(setKeyText1, IDS_PRESS_NEW_KEY_FOR);
        SetTextResource(setKeyText2, (uint)key.ids);
        SetTextResource(setKeyOverwriteText, IDS_CLEAR);
        SetTextResource(setKeyCancelText, IDS_CANCEL);
        hide_rows(true);
        setKeyFrame!.show();
        setKeyText1!.show();
        setKeyText2!.show();
        setKeyCancelButton!.show();
        setKeyCancelText!.show();
        if (second)
        {
            awaitingAltKey = true;
            if (key.kind == 2)
            {
                setKeyOverwriteButton!.show();
                setKeyOverwriteText!.show();
            }
        }
        else
        {
            awaitingAltKey = false;
            if (key.kind != 3)
            {
                setKeyOverwriteButton!.show();
                setKeyOverwriteText!.show();
            }
        }
    }

    public bool read_options(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        bool opened = ini.open(file, false);
        if (!opened)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Could not open %s", "Lancer/nn/NN_Preferences.cpp", 2171, file);
        }

        void readSection(StdVector<PreferenceOption> options)
        {
            while (ini.read_value())
            {
                if (ini.is_value("option"))
                {
                    PreferenceOption option = new PreferenceOption();
                    option.read(ini, apply);
                    options.push_back(option);
                }
            }
        }
        while (opened && ini.read_header())
        {
            if (ini.is_header("Interface"))
            {
                readSection(interfaceOptions);
            }
            if (ini.is_header("Audio"))
            {
                readSection(audioOptions);
            }
            if (ini.is_header("Video"))
            {
                readSection(videoOptions);
            }
        }

        foreach (StdVector<PreferenceOption> options in new StdVector<PreferenceOption>[] { interfaceOptions, audioOptions, videoOptions })
        {
            if (options.size() <= OPTION_ROWS)
            {
                options.resize(OPTION_ROWS + 1);
            }
        }

        PreferenceOption runInBackground = new PreferenceOption();
        runInBackground.ids = PerfOptions.IDS_RUN_IN_BACKGROUND;
        runInBackground.toolTip = PerfOptions.IDS_RUN_IN_BACKGROUND_INFO;
        runInBackground.percent = 100;
        if (apply)
        {
            PerfOptions.CallbackClass? option = PerfOptions.FindCallback(runInBackground.ids);
            if (option != null)
            {
                option.set_value(runInBackground.percent * 0.01f);
            }
        }
        videoOptions.insert(videoOptions.begin() + OPTION_ROWS, runInBackground);
        if (!opened)
        {
            return false;
        }
        ini.close();
        if (apply)
        {
            PerfOptions.ApplyAll();
        }
        return true;
    }

    public void show_options(int detail)
    {
        foreach (StdVector<PreferenceOption> options in new StdVector<PreferenceOption>[] { interfaceOptions, audioOptions, videoOptions })
        {
            for (int i = 0; i < options.size(); i++)
            {
                PreferenceOption option = options[i];
                if (option.percent == -1)
                {
                    continue;
                }
                if (option.slider)
                {
                    set_slider_option(option.ids, option.percent, -1);
                }
                else
                {
                    set_check_option(option.ids, option.percent, -1);
                }
            }
        }

        if (detail == -1)
        {
            detail = FloatToInt(PerfOptions.FindCallback("default_graphics")!.applied * 100.0f);
        }
        set_slider_option(IDS_OPTION_GRAPHICS_DETAIL, detail, -1);
        PerfOptions.CallbackClass? advanced = PerfOptions.FindCallback("advanced_graphics");
        advanced!.set_value(0.0f);
        advanced.update();
    }

    public StdVector<PreferenceOption>? page_options()
    {
        switch (page)
        {
            case PAGE_INTERFACE:
                return interfaceOptions;
            case PAGE_VIDEO:
                return videoOptions;
            case PAGE_AUDIO:
                return audioOptions;
        }
        return null;
    }

    public int page_rows()
    {
        StdVector<PreferenceOption>? options = page_options();
        if (options == null)
        {
            return 0;
        }
        int rows = page == PAGE_VIDEO ? options.size() : OPTION_ROWS;
        int count = options.size();
        return rows < count ? rows : count;
    }

    public void scroll_options(int first)
    {
        int rows = page_rows();
        int last = rows > OPTION_ROWS ? rows - OPTION_ROWS : 0;
        firstOption = global::System.Math.Clamp(first, 0, last);
        optionsScroll!.handle_message(SCROLL_SET_RANGE, 0, (uint)(rows > 0 ? rows - 1 : 0));
        optionsScroll.handle_message(SCROLL_SET_POS, firstOption, 0);
        if (last > 0)
        {
            optionsScroll.show();
        }
        else
        {
            optionsScroll.hide();
        }
        if (page == PAGE_VIDEO && firstOption > 0)
        {
            optStaticBar!.hide();
        }
        else if (page == PAGE_VIDEO)
        {
            optStaticBar!.show();
        }
        layout_rows(-1);
    }

    public void read_row_values()
    {
        if (apply)
        {
            return;
        }
        int count = page_rows();
        rowValues.assign(count, -1.0f);
        for (int k = 0; k < count; k++)
        {
            int i = k - firstOption;
            PreferenceOption option = GetPageOption(this, i);
            if (option.single)
            {
                rowValues[k] = -1.0f;
            }
            else if (i < 0 || i >= OPTION_ROWS)
            {
                rowValues[k] = GetOptionRowValue(option);
            }
            else if (option.slider)
            {
                WinControl? slider = option.ids == IDS_OPTION_RESOLUTION ? videoMode[0] : optScrolls[i];
                rowValues[k] = (float)(uint)GetScrollPos(slider);
            }
            else
            {
                rowValues[k] = GetToggleState(optToggles[i]) >= 0.999 ? 1.0f : 0.0f;
            }
        }
        StopTestSounds();
    }

    public void restore_row_values(bool show)
    {
        if (apply)
        {
            return;
        }
        int count = rowValues.size();
        for (int k = 0; k < count; k++)
        {
            int i = k - firstOption;
            PreferenceOption option = GetPageOption(this, i);
            if (option.single)
            {
                continue;
            }
            if (i < 0 || i >= OPTION_ROWS)
            {
                if (option.ids != IDS_OPTION_RESOLUTION && GetOptionRowValue(option) != rowValues[k])
                {
                    if (option.slider)
                    {
                        set_slider_option(option.ids, FloatToInt(rowValues[k]), -1);
                    }
                    else
                    {
                        set_check_option(option.ids, FloatToInt(rowValues[k]), -1);
                    }
                }
                continue;
            }
            if (option.slider)
            {
                if (option.ids == IDS_OPTION_RESOLUTION)
                {
                    if (displayWidth != chosenWidth || displayDeep != chosenDeep)
                    {
                        for (int j = 0; j < 10; j++)
                        {
                            if (available[j] && resolutions[j].width == displayWidth &&
                                displayDeep == (resolutions[j].depth == 32))
                            {
                                if (show)
                                {
                                    videoMode[0]!.handle_message(SCROLL_SET_POS, offeredIndex[j], 0);
                                    set_slider_option(IDS_OPTION_RESOLUTION, offeredIndex[j], i);
                                }
                                else
                                {
                                    set_slider_option(IDS_OPTION_RESOLUTION, offeredIndex[j], -1);
                                }
                            }
                        }
                    }
                }
                else if ((float)(uint)GetScrollPos(optScrolls[i]) != rowValues[k])
                {
                    int value = FloatToInt(rowValues[k]);
                    if (show)
                    {
                        optScrolls[i]!.handle_message(SCROLL_SET_POS, value, 0);
                        set_slider_option(option.ids, value, i);
                    }
                    else
                    {
                        set_slider_option(option.ids, value, -1);
                    }
                }
            }
            else if (optToggleTexts[i]!.visible)
            {
                int on = rowValues[k] >= 0.999 ? 1 : 0;
                optToggles[i]!.handle_message(TOGGLE_SET_STATE, on == 0, 0);
                set_check_option(option.ids, on == 0 ? 1 : 0, show ? i : -1);
            }
        }
        StopTestSounds();
    }

    public void layout_rows(int ids)
    {
        if (!apply)
        {
            optScrolls[0]!.set_size(0.24f, 0.014f);
            optScrolls[0]!.move_to(new Vector(0.0f, 0.0f, 0.0f));
            optTexts[0]!.set_font("SubHeader");
            optTexts[0]!.set_width(0.215f);
        }
        for (int i = 0; i < OPTION_ROWS; i++)
        {
            if (!apply)
            {
                optToggles[i]!.enabled = true;
            }
            PreferenceOption option = GetPageOption(this, i);

            bool disabled = false;
            if (option.ids == IDS_OPTION_GAMMA)
            {
                uint ability = 0;
                ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
                disabled = ability == 0;
            }
            else if (option.ids == IDS_OPTION_ENVIRONMENT_MAPS)
            {
                uint ability = 0;
                ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
                disabled = ability == 0;
            }
            else if (option.ids == IDS_OPTION_DITHER)
            {
                if (clientConfig.display.color_bpp == 32)
                {
                    disabled = true;
                }
            }
            else if (option.ids == IDS_OPTION_DIFFICULTY)
            {
                if (!global::Liberty.Game.Common.Globals.SinglePlayer())
                {
                    disabled = true;
                }
            }
            if (ids != -1 && ids != option.ids)
            {
                continue;
            }

            optScrolls[i]!.handle_message(SCROLL_SET_RANGE, 0, 100);
            optToggles[i]!.hide();
            optTitleTexts[i]!.hide();
            optScrolls[i]!.hide();
            optSmallTexts[i]!.hide();
            optScrollTextsLeft[i]!.hide();
            optScrollTextsRight[i]!.hide();
            optSmallButtons[i]!.hide();
            optSmallButtonTexts[i]!.hide();
            optToggleTexts[i]!.hide();
            if (option.ids == -1)
            {
                optTexts[i]!.hide();
                continue;
            }
            if (option.single)
            {
                optTexts[i]!.hide();
                SetTextResource(optTitleTexts[i], (uint)option.ids);
                optTitleTexts[i]!.show();
                continue;
            }
            if (disabled)
            {
                optTexts[i]!.hide();
                continue;
            }

            if (option.greyInGame && inGame)
            {
                optTexts[i]!.color = colorGrey;
                optSmallButtonTexts[i]!.color = colorGrey;
                optSmallButtons[i]!.hasColor = true;
                optSmallButtons[i]!.enabled = false;
                optToggleTexts[i]!.color = colorGrey;
                optToggles[i]!.useCustomColor = true;
                optToggles[i]!.enabled = false;
                optScrollTextsLeft[i]!.color = colorGrey;
                optScrollTextsRight[i]!.color = colorGrey;
                optSmallTexts[i]!.color = colorGrey;
                optScrolls[i]!.useColor = true;
                optScrolls[i]!.enabled = false;
            }
            else
            {
                optTexts[i]!.color = colorLightBlue;
                optSmallButtonTexts[i]!.color = colorLightBlue;
                optSmallButtons[i]!.hasColor = false;
                optSmallButtons[i]!.enabled = true;
                optToggleTexts[i]!.color = colorLightBlue;
                optToggles[i]!.useCustomColor = false;
                optToggles[i]!.enabled = true;
                optScrollTextsLeft[i]!.color = colorLightBlue;
                optScrollTextsRight[i]!.color = colorLightBlue;
                optSmallTexts[i]!.color = colorLightBlue;
                optScrolls[i]!.useColor = false;
                optScrolls[i]!.enabled = true;
            }
            optTexts[i]!.show();
            SetTextResource(optTexts[i], (uint)option.ids);

            PerfOptions.CallbackClass? callback = PerfOptions.FindCallback(option.ids);
            if (callback != null)
            {
                float applied = callback.applied;
                if (option.slider)
                {
                    optScrolls[i]!.handle_message(SCROLL_SET_POS, FloatArg(applied * 100.0f), 0);
                    optScrolls[i]!.show();
                }
                else
                {
                    int on = applied > 0.999 ? 1 : 0;
                    optToggles[i]!.handle_message(TOGGLE_SET_STATE, on, 0);
                    optToggles[i]!.show();
                    SetTextResource(optToggleTexts[i], on != 0 ? IDS_ENABLED : IDS_DISABLED);
                    optToggleTexts[i]!.show();
                }
            }

            switch (option.ids)
            {
                case IDS_OPTION_GAMMA:
                    if (callback != null)
                    {
                        string gamma = Text.Fit(CFormat.Sprintf("%3.2f", callback.applied), 31);
                        SetText(optSmallTexts[i], gamma);
                        optSmallTexts[i]!.show();
                    }
                    break;
                case IDS_OPTION_RESOLUTION:
                    {
                        float y = -i * 0.035f;
                        videoMode[0]!.move_to(new Vector(0.0f, y, 0.0f));
                        videoMode[1]!.move_to(new Vector(0.0f, y * 2, 0.0f));
                        videoMode[2]!.move_to(new Vector(0.0f, y * 2, 0.0f));
                        videoMode[3]!.move_to(new Vector(0.0f, y, 0.0f));
                        videoMode[0]!.handle_message(SCROLL_SET_RANGE, 0, offered - 1);
                        DisplayMode mode = clientConfig.display;
                        bool found = false;
                        string resolution = "";
                        for (int j = 0; j < 10; j++)
                        {
                            if (available[j])
                            {
                                ref PreferenceResolution res = ref resolutions[j];
                                if (mode.width == res.width && mode.color_bpp == res.depth)
                                {
                                    displayWidth = res.width;
                                    chosenWidth = res.width;
                                    chosenDeep = res.depth == 32;
                                    FormatResolution(ref resolution, 32, res.width, res.height, false, false);
                                    videoMode[0]!.handle_message(SCROLL_SET_POS, offeredIndex[j], 0);
                                    found = true;
                                }
                            }
                        }
                        if (!found)
                        {
                            displayWidth = mode.width;
                            chosenWidth = mode.width;
                            chosenDeep = mode.color_bpp == 32;
                            FormatResolution(ref resolution, 32, mode.width, mode.height, false, false);
                            videoMode[0]!.handle_message(SCROLL_SET_POS, 0, 0);
                        }
                        if (deepModes)
                        {
                            resolution = Text.Fit(resolution + (chosenDeep ? " x 32" : " x 16"), 31);
                        }
                        SetText(videoMode[3], resolution);
                        videoMode[0]!.show();
                        videoMode[1]!.show();
                        videoMode[2]!.show();
                        videoMode[3]!.show();
                    }
                    break;
                case IDS_OPTION_APPLY_DISPLAY:
                    optSmallButtons[i]!.show();
                    optSmallButtonTexts[i]!.show();
                    SetTextResource(optSmallButtonTexts[i], IDS_APPLY);
                    if (chosenWidth == displayWidth && chosenDeep == displayDeep)
                    {
                        optSmallButtonTexts[i]!.color = colorGrey;
                        optSmallButtons[i]!.hasColor = true;
                        optSmallButtons[i]!.enabled = false;
                    }
                    else
                    {
                        optSmallButtonTexts[i]!.color = colorLightBlue;
                        optSmallButtons[i]!.hasColor = false;
                        optSmallButtons[i]!.enabled = true;
                    }
                    break;
                case IDS_OPTION_DIFFICULTY:
                    {
                        float scale = callback!.applied;
                        optScrolls[i]!.handle_message(SCROLL_SET_RANGE, 0, 3);
                        optScrolls[i]!.handle_message(SCROLL_SET_POS, FloatArg(scale * 2), 0);
                        optScrolls[i]!.show();
                        string name = "";
                        int step = FloatToInt(scale * 2);
                        if (step >= 0 && step < 4)
                        {
                            LoadResourceString(IDS_DIFFICULTY[step], ref name, 64);
                        }
                        SetText(optSmallTexts[i], name);
                        optSmallTexts[i]!.show();
                    }
                    break;
                case IDS_OPTION_MAX_SOUNDS:
                    if (callback != null)
                    {
                        optScrolls[i]!.handle_message(SCROLL_SET_RANGE, 8, 32);
                        float sounds = (float)PerfOptions.GetMaxSubmittedSounds();
                        optScrolls[i]!.handle_message(SCROLL_SET_POS, FloatArg(sounds), 0);
                        optScrolls[i]!.show();
                        string count = Text.Fit(CFormat.Sprintf("%1.0f", sounds), 31);
                        SetText(optSmallTexts[i], count);
                        optSmallTexts[i]!.show();
                    }
                    break;
                case IDS_OPTION_GRAPHICS_DETAIL:
                    optScrolls[i]!.set_size(0.353f, 0.018f);
                    optScrolls[i]!.move_to(new Vector(-0.11f, 0.0f, 0.0f));
                    if (!spreadingDetail)
                    {
                        float applied = PerfOptions.FindCallback("general_graphics")!.applied;
                        optScrolls[i]!.handle_message(SCROLL_SET_POS, FloatArg(applied * 100.0f), 0);
                    }
                    optScrolls[i]!.show();
                    optTexts[i]!.set_width(0.185f);
                    optTexts[i]!.set_font("PageHeader");
                    break;
                default:
                    if (callback == null)
                    {
                        optTexts[i]!.hide();
                        SetTextResource(optTexts[i], (uint)option.ids);
                        optTexts[i]!.show();
                    }
                    break;
            }
        }
    }

    public void set_slider_option(int ids, int value, int row)
    {
        if (ids == IDS_OPTION_GAMMA)
        {
            uint ability = 0;
            ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        else if (ids == IDS_OPTION_ENVIRONMENT_MAPS)
        {
            uint ability = 0;
            ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
            if (ability == 0)
            {
                return;
            }
        }

        PerfOptions.CallbackClass? option = PerfOptions.FindCallback(ids);
        if (option != null && ids != IDS_OPTION_DIFFICULTY)
        {
            float percent = (float)(value * 0.01);
            option.set_value(percent);
            option.update();
            if (ids == IDS_OPTION_SFX_VOLUME)
            {
                option = PerfOptions.FindCallback(IDS_OPTION_INTERFACE_VOLUME);
                option!.set_value(percent);
                option.update();
            }
            else if (ids == IDS_OPTION_MUSIC_VOLUME)
            {
                option = PerfOptions.FindCallback(IDS_OPTION_AMBIENT_VOLUME);
                option!.set_value(percent);
                option.update();
            }
            else if (ids == IDS_OPTION_ASTEROIDS)
            {
                option = PerfOptions.FindCallback(IDS_OPTION_NEBULA);
                option!.set_value(percent);
                option.update();
                option = PerfOptions.FindCallback(IDS_OPTION_SUN_EFFECT);
                option!.set_value(percent);
                option.update();
            }
        }

        string text = "";
        switch (ids)
        {
            case IDS_OPTION_DIFFICULTY:
                {
                    float scale = (float)(value * 0.5);
                    if (PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.DIFFICULTY_SCALE) != scale)
                    {
                        option!.set_value(scale);
                        option.update();
                        if (Globals.g_pServer != null && clientID != 0)
                        {
                            Globals.g_pServer.ReqDifficultyScale(scale, clientID);
                        }
                    }
                    if (row >= 0)
                    {
                        if (value >= 0 && value < 4)
                        {
                            LoadResourceString(IDS_DIFFICULTY[value], ref text, 64);
                        }
                        SetText(optSmallTexts[row], text);
                    }
                }
                break;
            case IDS_OPTION_SFX_VOLUME:
                if (row >= 0)
                {
                    InterfaceSound_PlayLooped(INTERFACE_SOUND_EFFECTS_TEST);
                }
                break;
            case IDS_OPTION_MUSIC_VOLUME:
                if (row >= 0)
                {
                    Sound.Source? music = null;
                    if (!Sound_GetMusic(ref music))
                    {
                        InterfaceSound_PlayLooped(INTERFACE_SOUND_MUSIC_TEST);
                    }
                    else
                    {
                        music!.Release();
                    }
                }
                break;
            case IDS_OPTION_RESOLUTION:
                {
                    if (value < 0)
                    {
                        return;
                    }
                    int index = 0;
                    for (int i = 0; i < 10; i++)
                    {
                        if (offeredIndex[i] == value)
                        {
                            index = i;
                        }
                    }
                    ref PreferenceResolution mode = ref resolutions[index];
                    chosenWidth = mode.width;
                    if (deepModes)
                    {
                        chosenDeep = mode.depth == 32;
                    }
                    FormatResolution(ref text, 64, mode.width, mode.height, deepModes, chosenDeep);
                    if (row >= 0)
                    {
                        SetText(videoMode[3], text);
                        layout_rows(IDS_OPTION_APPLY_DISPLAY);
                    }
                }
                break;
            case IDS_OPTION_GAMMA:
                if (row >= 0)
                {
                    text = Text.Fit(CFormat.Sprintf("%3.2f", value * 0.01f), 63);
                    SetText(optSmallTexts[row], text);
                }
                break;
            case IDS_OPTION_VOICE_VOLUME:
                if (row >= 0)
                {
                    InterfaceSound_PlayLooped(INTERFACE_SOUND_VOICE_TEST);
                }
                break;
            case IDS_OPTION_AMBIENT_VOLUME:
                if (row >= 0)
                {
                    InterfaceSound_PlayLooped(INTERFACE_SOUND_AMBIANCE_TEST);
                }
                break;
            case IDS_OPTION_INTERFACE_VOLUME:
                if (row >= 0)
                {
                    InterfaceSound_PlayLooped(INTERFACE_SOUND_INTERFACE_TEST);
                }
                break;
            case IDS_OPTION_MAX_SOUNDS:
                if (row >= 0)
                {
                    text = Text.Fit(CFormat.Sprintf("%d", value), 63);
                    SetText(optSmallTexts[row], text);
                }
                break;
            case IDS_OPTION_GRAPHICS_DETAIL:
                {
                    for (int i = 0; i < videoOptions.size(); i++)
                    {
                        if (videoOptions[i].detailFrom == -1 || videoOptions[i].ids == IDS_OPTION_GRAPHICS_DETAIL)
                        {
                            continue;
                        }
                        int start = videoOptions[i].detailFrom;
                        int end = videoOptions[i].detailTo;
                        if (videoOptions[i].slider)
                        {
                            if (value <= start)
                            {
                                set_slider_option(videoOptions[i].ids, 0, -1);
                            }
                            else if (value >= end)
                            {
                                set_slider_option(videoOptions[i].ids, 100, -1);
                            }
                            else
                            {
                                set_slider_option(videoOptions[i].ids,
                                    DoubleToInt((100.0 / (end - start)) * (float)(value - start)), -1);
                            }
                        }
                        else if (value >= start && value <= end)
                        {
                            set_check_option(videoOptions[i].ids, 1, -1);
                        }
                        else
                        {
                            set_check_option(videoOptions[i].ids, 0, -1);
                        }
                    }
                    PerfOptions.CallbackClass? detail = PerfOptions.FindCallback("general_graphics");
                    detail!.set_value((float)(value * 0.01));
                    detail.update();
                    if (apply)
                    {
                        layout_rows(IDS_OPTION_GRAPHICS_DETAIL);
                    }
                    else
                    {
                        spreadingDetail = true;
                        layout_rows(-1);
                        spreadingDetail = false;
                    }
                }
                break;
        }
        update_changed(-1, -1.0f);
    }

    public bool set_resolution(uint width, bool deep)
    {
        DisplayMode mode = clientConfig.display.Clone();
        displayWidth = mode.width;
        displayDeep = mode.color_bpp == 32;
        int depth = deep ? 32 : 16;
        mode.width = 0;
        mode.height = 0;
        mode.color_bpp = depth;
        for (int i = 0; i < 10; i++)
        {
            if (available[i] && width == resolutions[i].width && depth == resolutions[i].depth)
            {
                find_display_mode(mode, resolutions[i].width, resolutions[i].height, -1);
                if (!inGame)
                {
                    Support_RefreshView((int)resolutions[i].width, (int)resolutions[i].height);
                }
            }
        }
        if (mode.width > 0 && mode.height > 0)
        {
            RenderMgr_SetDisplayMode(mainWindow, mode);
            confirmTime = CONFIRM_TIME;
            return true;
        }
        return false;
    }

    public void set_check_option(int ids, int value, int row)
    {
        if (ids == IDS_OPTION_GAMMA)
        {
            uint ability = 0;
            ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        else if (ids == IDS_OPTION_ENVIRONMENT_MAPS)
        {
            uint ability = 0;
            ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        value = value > 0.999 ? 1 : 0;
        PerfOptions.CallbackClass? option = PerfOptions.FindCallback(ids);
        if (option != null)
        {
            option.set_value((float)value);
            option.update();
            if (!apply && row >= 0)
            {
                SetTextResource(optToggleTexts[row], value != 0 ? IDS_ENABLED : IDS_DISABLED);
            }
        }

        if (ids == IDS_OPTION_APPLY_DISPLAY)
        {
            if (set_resolution(chosenWidth, chosenDeep))
            {
                confirmingDisplay = true;
                string text = "";
                LoadResourceString(IDS_KEEP_SETTINGS, ref text, 64);
                setKeyText1!.set_text(text);
                LoadResourceString(IDS_REVERTING_IN, ref text, 64);
                setKeyText2!.set_text(text);
                show_prompt();
                for (int i = 0; i < OPTION_ROWS; i++)
                {
                    SetClickable(optTexts[i], false);
                }
            }
            else
            {
                layout_rows(-1);
            }
        }
        update_changed(ids, (float)value);
    }

    public void update_changed(int ids, float value)
    {
        if (apply)
        {
            return;
        }
        bool changed = displayWidth != chosenWidth || displayDeep != chosenDeep;
        int count = rowValues.size();
        for (int k = 0; k < count && !changed; k++)
        {
            int i = k - firstOption;
            PreferenceOption option = GetPageOption(this, i);
            if (option.single)
            {
                continue;
            }
            if (i < 0 || i >= OPTION_ROWS)
            {
                if (option.ids != IDS_OPTION_RESOLUTION && GetOptionRowValue(option) != rowValues[k])
                {
                    changed = true;
                }
                continue;
            }
            if (option.slider)
            {
                if (option.ids == IDS_OPTION_RESOLUTION)
                {
                    continue;
                }
                float position = (float)(uint)GetScrollPos(optScrolls[i]);
                if (FloatToInt(rowValues[k]) != FloatToInt(position))
                {
                    changed = true;
                }
            }
            else
            {
                if (!optToggles[i]!.visible)
                {
                    continue;
                }
                if (option.ids == ids)
                {
                    if (rowValues[k] == value)
                    {
                        changed = true;
                    }
                }
                else
                {
                    int on = GetToggleState(optToggles[i]) > 0.999 ? 1 : 0;
                    if ((float)on != rowValues[k])
                    {
                        changed = true;
                    }
                }
            }
        }
        set_changed(changed);
    }

    public void set_changed(bool changed)
    {
        pageChanged = changed;
        cancelText!.color = changed ? colorLightBlue : colorGrey;
        cancelButton!.hasColor = !changed;
        cancelButton.enabled = changed;
    }

    public void show_row_tip(int row)
    {
        if (page == PAGE_KEYS)
        {
            int first = GetScrollPos(keymapScroll);
            int info = 0;
            if (group >= 0 && group < 3)
            {
                info = keyGroups[group][first + row].info;
            }
            if (info > 0)
            {
                ShowTip(info);
            }
            return;
        }
        if (page != PAGE_INTERFACE && page != PAGE_VIDEO && page != PAGE_AUDIO)
        {
            return;
        }
        PreferenceOption option = GetPageOption(this, row);
        if (option.toolTip > 0 && !awaitingKey && !confirmingDisplay)
        {
            ShowTip(option.toolTip);
        }
    }

    public void find_resolutions()
    {
        uint ability = 0;
        DisplayMode mode = clientConfig.display.Clone();
        mode.width = 0;
        mode.height = 0;
        ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.Ability3, out ability);
        ability >>= 20;
        deepModes = ability >= 17;
        offered = 0;
        for (int i = 0; i < 10; i++)
        {
            offeredIndex[i] = -1;
            available[i] = find_display_mode(mode, resolutions[i].width, resolutions[i].height, resolutions[i].depth);
            if (available[i])
            {
                if (!deepModes && resolutions[i].depth != 16)
                {
                    available[i] = false;
                }
                else
                {
                    offeredIndex[i] = offered++;
                }
            }
        }
    }

    public void show_question(bool show)
    {
        if (settingUp)
        {
            return;
        }
        questionShown = show;
        if (!show)
        {
            HidePrompt(this);
            hide_rows(false);
            return;
        }

        if (displayWidth != chosenWidth || displayDeep != chosenDeep)
        {
            if (set_resolution(chosenWidth, chosenDeep))
            {
                confirmingDisplay = true;
                string text = "";
                LoadResourceString(IDS_REVERTING_IN, ref text, 64);
                setKeyText2!.set_text(text);
                creditsMessage!.hide();
            }
            else
            {
                layout_rows(IDS_OPTION_RESOLUTION);
            }
        }
        string title = "";
        LoadResourceString(IDS_KEEP_SETTINGS, ref title, 64);
        setKeyText1!.set_text(title);
        show_prompt();
        SetTextResource(setKeyOverwriteText, IDS_YES);
        SetTextResource(setKeyCancelText, IDS_NO);
    }

    public void cancel()
    {
        if (page == PAGE_KEYS)
        {
            if (KeyMap_LoadUser(KeyMap_GetUserPath()) == 0)
            {
                KeyMap_LoadUser(KeyMap_GetDefaultPath());
            }
            read_key_groups(KEYS_FILE);
            fill_key_rows(GetScrollPos(keymapScroll));
        }
        else
        {
            if (confirmingDisplay)
            {
                set_resolution(displayWidth, displayDeep);
                confirmingDisplay = false;
                chosenWidth = displayWidth;
                chosenDeep = displayDeep;
                layout_rows(IDS_OPTION_RESOLUTION);
            }
            restore_row_values(true);
        }
        set_changed(false);
        show_question(false);
        HideShownPage(this);
        if (!pageChanged)
        {
            press_button();
        }
    }
}

public static partial class Globals
{

    public static bool NN_Preferences_ApplyDefaults()
    {
        NN_Preferences window = new NN_Preferences();
        window.apply = true;
        window.read_options(OPTIONS_FILE);

        float detail = GetDefaultDetail();
        if (detail < 0.0f)
        {
            window.Delete();
            return false;
        }

        PerfOptions.CallbackClass? option = PerfOptions.FindCallback("default_graphics");
        if (option != null)
        {
            option.set_value(detail);
            option.update();
        }
        option = PerfOptions.FindCallback("general_graphics");
        if (option != null)
        {
            option.set_value(detail);
            option.update();
        }
        option = PerfOptions.FindCallback("advanced_graphics");
        if (option != null)
        {
            option.set_value(0.0f);
            option.update();
        }

        window.show_options(FloatToInt(detail * 100.0f));
        window.Delete();
        return true;
    }

    public static void CensusPreferences(CensusWriter census)
    {
        NN_Preferences window = new NN_Preferences();
        window.apply = false;
        bool read = window.read_options(OPTIONS_FILE);
        window.read_key_groups(KEYS_FILE);

        census.section("client.preferences");
        census.flag("option.read", read);
        (string name, StdVector<PreferenceOption> options)[] PAGES = new (string name, StdVector<PreferenceOption> options)[]
        {
            ("interface", window.interfaceOptions),
            ("audio", window.audioOptions),
            ("video", window.videoOptions),
        };
        foreach ((string name, StdVector<PreferenceOption> options) page in PAGES)
        {
            for (int i = 0; i < page.options.size(); i++)
            {
                PreferenceOption option = page.options[i];
                using CensusScope scope = new CensusScope(census, "option.%s[%u]", page.name, (uint)i);
                census.integer("ids", option.ids);
                census.integer("tool_tip", option.toolTip);
                census.integer("percent", option.percent);
                census.integer("detail_from", option.detailFrom);
                census.integer("detail_to", option.detailTo);
                census.flag("slider", option.slider);
                census.flag("grey_in_game", option.greyInGame);
                census.flag("single", option.single);
            }
            using CensusScope scope2 = new CensusScope(census, "option.%s", page.name);
            census.integer("count", page.options.size());
        }

        for (int group = 0; group < 3; group++)
        {
            using CensusScope scope = new CensusScope(census, "key_group[%d]", group);
            census.integer("name", window.groupNames[group]);
            StdVector<PreferenceKey> keys = window.keyGroups[group];
            for (int i = 0; i < keys.size(); i++)
            {
                PreferenceKey key = keys[i];
                using CensusScope row = new CensusScope(census, "key[%u]", (uint)i);
                census.integer("first.id", key.first.id);
                census.integer("first.key", key.first.key);
                census.hex("first.modifiers", (uint)key.first.modifiers);
                census.integer("second.id", key.second.id);
                census.integer("second.key", key.second.key);
                census.hex("second.modifiers", (uint)key.second.modifiers);
                census.integer("ids", key.ids);
                census.integer("info", key.info);
                census.integer("id", key.id);
                census.integer("kind", key.kind);
                census.flag("changeable", key.changeable);
            }
            census.integer("key.count", keys.size());
        }
        window.Delete();
    }
}

internal static partial class NN_Preferences_cpp
{
    public const int PAGE_KEYS = 0;
    public const int PAGE_INTERFACE = 1;
    public const int PAGE_VIDEO = 2;
    public const int PAGE_AUDIO = 3;
    public const int PAGE_CREDITS = 4;
    public const int BUTTON_ACCEPT = 5;
    public const int BUTTON_CLOSE = 6;
    public const int IDS_OPTION_GAMMA = 1332;
    public const int IDS_OPTION_RESOLUTION = 1334;
    public const int IDS_OPTION_SFX_VOLUME = 1336;
    public const int IDS_OPTION_MUSIC_VOLUME = 1337;
    public const int IDS_OPTION_ASTEROIDS = 1404;
    public const int IDS_OPTION_NEBULA = 1405;
    public const int IDS_OPTION_APPLY_DISPLAY = 1406;
    public const int IDS_OPTION_DIFFICULTY = 1407;
    public const int IDS_OPTION_VOICE_VOLUME = 1409;
    public const int IDS_OPTION_INTERFACE_VOLUME = 1411;
    public const int IDS_OPTION_AMBIENT_VOLUME = 1412;
    public const int IDS_OPTION_SUN_EFFECT = 1482;
    public const int IDS_OPTION_ENVIRONMENT_MAPS = 1623;
    public const int IDS_OPTION_DITHER = 1663;
    public const int IDS_OPTION_MAX_SOUNDS = 1671;
    public const int IDS_OPTION_GRAPHICS_DETAIL = 1895;
    internal static WINFACTORY<NN_Preferences> factory;
    internal static readonly string? OPTIONS_FILE = "../Data/interface/optlist.ini";
    internal static readonly string? KEYS_FILE = "../Data/interface/keylist.ini";
    internal static readonly string? PERF_OPTIONS_FILE = "PerfOptions.ini";
    internal const int OPTION_ROWS = 14;
    internal const int KEY_ROWS = 13;
    internal const uint IDS_OPTIONS = 0x4F8;
    internal const uint IDS_GENERAL = 0x52E;
    internal const uint IDS_CONTROLS = 0x52F;
    internal const uint IDS_PERFORMANCE = 0x5E2;
    internal const uint IDS_AUDIO = 0x5E3;
    internal const uint IDS_CREDITS = 0x532;
    internal const uint IDS_MAIN_MENU = 0x533;
    internal const uint IDS_CONTROL_OPTIONS = 0x691;
    internal const uint IDS_GENERAL_OPTIONS = 0x68E;
    internal const uint IDS_PERFORMANCE_OPTIONS = 0x68D;
    internal const uint IDS_AUDIO_OPTIONS = 0x68F;
    internal const uint IDS_ENABLED = 0x65F;
    internal const uint IDS_DISABLED = 0x67A;
    internal const uint IDS_DEFAULT = 0x5E4;
    internal const uint IDS_REPLAY = 0x765;
    internal const uint IDS_APPLY = 0x60B;
    internal static readonly uint[] IDS_DIFFICULTY = new uint[] { 0x702, 0x703, 0x704, 0x705 };
    internal const uint IDS_SHIP_CONTROLS = 0x76E;
    internal const uint IDS_USER_INTERFACE = 0x76F;
    internal const uint IDS_MULTIPLAYER = 0x770;
    internal const uint IDS_PRIMARY = 0x763;
    internal const uint IDS_SECONDARY = 0x764;
    internal const uint IDS_KEY_ASSIGNMENT_TIP = 0x68C;
    internal const uint IDS_SELECT_MOVE = 0xC2E;
    internal const uint IDS_SELECT_MOVE_INFO = 0xCF7;
    internal const uint IDS_PRESS_NEW_KEY_FOR = 0x5E6;
    internal const uint IDS_ALREADY_MAPPED_TO = 0x5EB;
    internal const uint IDS_CONTINUE = 0x5E8;
    internal const uint IDS_CLEAR = 0x698;
    internal const uint IDS_KEEP_SETTINGS = 0x778;
    internal const uint IDS_REVERTING_IN = 0x779;
    internal const uint IDS_CREDITS_FIRST = 0x6003F;
    internal const uint IDS_CREDITS_LAST = 0x60048;
    internal static readonly uint[] RESOLUTION_WIDTHS = new uint[] { 800, 1024, 1152, 1280, 1600 };
    internal static readonly uint[] RESOLUTION_HEIGHTS = new uint[] { 600, 768, 864, 960, 1200 };
    internal const double CONFIRM_TIME = 10.0;

    internal static bool IsControl(MsgArg arg, object? control)
    {
        return arg == MsgArg.Of(control);
    }

    internal static void SetText(WinControl? control, string? text)
    {
        control!.handle_message(TEXT_SET_TEXT, text, 0);
    }

    internal static void SetTextResource(WinControl? control, uint ids)
    {
        string text = "";
        LoadResourceString(ids, ref text, 64);
        SetText(control, text);
    }

    internal static void SetClickable(WinControl? control, bool clickable)
    {
        control!.handle_message(TEXT_SET_CLICKABLE, clickable ? 1 : 0, 0);
    }

    internal static int GetScrollPos(WinControl? scroll)
    {
        return scroll!.handle_message(SCROLL_GET_POS, 0, 0);
    }

    internal static uint FloatArg(double value)
    {
        return (uint)DoubleToInt(value);
    }

    internal static uint GetToggleState(ButtonControl? toggle)
    {
        global::System.Runtime.CompilerServices.StrongBox<int> state = new global::System.Runtime.CompilerServices.StrongBox<int>();
        toggle!.handle_message(TOGGLE_GET_STATE, MsgArg.Of(state), 0);
        return (uint)state.Value;
    }

    internal static void MakeDiscrete(UIScroll? scroll)
    {
        scroll!.discrete = true;
        scroll.page = 1.0f;
    }

    internal static void FormatResolution(ref string text, int size, uint width, uint height, bool showDepth, bool deep)
    {
        if (!showDepth)
        {
            text = Text.Fit(CFormat.Sprintf("%d x %d", width, height), size - 1);
        }
        else if (deep)
        {
            text = Text.Fit(CFormat.Sprintf("%d x %d x 32", width, height), size - 1);
        }
        else
        {
            text = Text.Fit(CFormat.Sprintf("%d x %d x 16", width, height), size - 1);
        }
    }

    internal static void ShowTip(int ids)
    {
        using ToolTipInfo tip = new();
        tip.id = ids;
        tip.ids = (uint)ids;
        Rollover_ShowTipAt(tip, 0.0f, 0.2f);
    }

    internal static void StopTestSounds()
    {
        InterfaceSound_Stop(INTERFACE_SOUND_VOICE_TEST);
        InterfaceSound_Stop(INTERFACE_SOUND_EFFECTS_TEST);
        InterfaceSound_Stop(INTERFACE_SOUND_MUSIC_TEST);
    }

    internal static PreferenceOption GetPageOption(NN_Preferences window, int row)
    {
        StdVector<PreferenceOption>? options = window.page_options();
        int index = window.firstOption + row;
        if (options == null || index < 0 || index >= options.size())
        {
            return new PreferenceOption();
        }
        return options[index].Clone();
    }

    internal static float GetOptionRowValue(PreferenceOption option)
    {
        PerfOptions.CallbackClass? callback = PerfOptions.FindCallback(option.ids);
        if (option.single || callback == null)
        {
            return -1.0f;
        }
        if (option.slider)
        {
            return (float)(uint)FloatToLong(callback.applied * 100.0f);
        }
        return callback.applied > 0.999f ? 1.0f : 0.0f;
    }

    internal static int FindInterfaceRow(NN_Preferences window, int ids)
    {
        for (int i = 0; i < OPTION_ROWS; i++)
        {
            if (window.interfaceOptions[i].ids == ids)
            {
                return i;
            }
        }
        return -1;
    }

    internal static float GetDefaultDetail()
    {
        float device = 1.0f;
        uint geometry = 0;
        if (ClientDALib.Pipeline!.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry) >= global::Liberty.Graphics.GraphicsResult.Ok && geometry == 0)
        {
            device = 0.75f;
            uint ability = 0;
            if (ClientDALib.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.Ability3, out ability) >= global::Liberty.Graphics.GraphicsResult.Ok &&
                (ability & 0xFFF00000) < 0x01100000)
            {
                device = 0.5f;
            }
        }

        float speed = 1.0f;
        int mhz = Timing.GetMachineSpeed();
        if (mhz <= 1000)
        {
            speed = geometry != 0 ? 0.75f : 0.6f;
            if (mhz < 800)
            {
                speed = 0.6f;
                if (mhz < 700)
                {
                    speed = 0.25f;
                }
            }
        }
        return device < speed ? device : speed;
    }

    internal static void HidePrompt(NN_Preferences window)
    {
        window.setKeyText1!.hide();
        window.setKeyText2!.hide();
        window.setKeyText3!.hide();
        window.setKeyOverwriteText!.hide();
        window.setKeyCancelText!.hide();
        window.setKeyOverwriteButton!.hide();
        window.setKeyCancelButton!.hide();
        window.setKeyFrame!.hide();
    }

    internal static void EndKeyWait(NN_Preferences window)
    {
        window.awaitingKey = false;
        Win3D_ReleaseCapture(window);
        HidePrompt(window);
        window.hide_rows(false);
        for (int i = 0; i < KEY_ROWS; i++)
        {
            window.keyButtons[i]!.show();
            window.altKeyButtons[i]!.show();
            window.rowFrames[i]!.show();
        }
    }

    internal static void HideCredits(NN_Preferences window)
    {
        window.creditsMessage!.hide();
        window.creditsText!.color = colorLightBlue;
        SetTextResource(window.defaultsText, IDS_DEFAULT);
        window.defaultsButton!.hide();
        window.defaultsText!.hide();
        window.screenTitle!.hide();
    }

    internal static void HideShownPage(NN_Preferences window)
    {
        switch (window.page)
        {
            case PAGE_KEYS:
                window.hide_page0();
                break;
            case PAGE_INTERFACE:
                window.hide_page1();
                break;
            case PAGE_VIDEO:
                window.hide_page2();
                break;
            case PAGE_AUDIO:
                window.hide_page3();
                break;
            case PAGE_CREDITS:
                HideCredits(window);
                break;
        }
    }

    internal static void ShowChosenPage(NN_Preferences window)
    {
        switch (window.page)
        {
            case PAGE_KEYS:
                window.show_page0();
                break;
            case PAGE_INTERFACE:
                window.show_page1();
                break;
            case PAGE_VIDEO:
                window.show_page2();
                break;
            case PAGE_AUDIO:
                window.show_page3();
                break;
            case PAGE_CREDITS:
                window.show_page4();
                break;
        }
    }

    internal static void Press(NN_Preferences window, int button)
    {
        if (window.page != button)
        {
            window.button = button;
            HideShownPage(window);
            if (!window.pageChanged)
            {
                window.press_button();
            }
        }
    }
}
