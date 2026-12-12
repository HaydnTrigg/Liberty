using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class NeuroNetPreferences : WindowControl
{
    public new bool Closed;
    public bool InGame;
    public bool ApplyOptionsWhenRead;
    public uint ChosenWidth;
    public bool ChosenIs32Bit;
    public StaticControl? Box;
    public TextControl? ScreenTitle;
    public Window3D? CloseButton;
    public ButtonControl? KeymapButton;
    public ButtonControl? InterfaceButton;
    public ButtonControl? VideoButton;
    public ButtonControl? AudioButton;
    public Window3D? CreditsButton;
    public ButtonControl? MainMenuButton;
    public TextControl?[] TabTexts = new TextControl?[4];
    public TextControl? CreditsText;
    public TextControl? MainMenuText;
    public TextControl?[] CommandTexts = new TextControl?[13];
    public TextControl?[] KeyTexts = new TextControl?[13];
    public TextControl?[] SecondKeyTexts = new TextControl?[13];
    public WireStaticControl?[] RowFrames = new WireStaticControl?[14];
    public WireButtonControl?[] KeyButtons = new WireButtonControl?[13];
    public WireButtonControl?[] SecondKeyButtons = new WireButtonControl?[13];
    public UIScroll? KeymapScroll;
    public Window3D? KeymapPrimaryHeading;
    public Window3D? KeymapSecondaryHeading;
    public WireButtonControl?[] GroupButtons = new WireButtonControl?[3];
    public TextControl?[] GroupTexts = new TextControl?[3];
    public Window3D? SetKeyFrame;
    public TextControl? SetKeyTopText;
    public TextControl? SetKeyMiddleText;
    public TextControl? SetKeyBottomText;
    public WireButtonControl? SetKeyOverwriteButton;
    public WireButtonControl? SetKeyCancelButton;
    public WindowControl? SetKeyOverwriteText;
    public WindowControl? SetKeyCancelText;
    public List<PreferenceOption> InterfaceOptions = [];
    public List<PreferenceOption> AudioOptions = [];
    public List<PreferenceOption> VideoOptions = [];
    public WindowControl?[] DisplayModeControls = new WindowControl?[4];
    public TextControl?[] OptionTitleTexts = new TextControl?[14];
    public TextControl?[] OptionTexts = new TextControl?[14];
    public ToggleButtonControl?[] OptionToggles = new ToggleButtonControl?[14];
    public TextControl?[] OptionToggleTexts = new TextControl?[14];
    public UIScroll?[] OptionScrolls = new UIScroll?[14];
    public TextControl?[] OptionScrollTextsLeft = new TextControl?[14];
    public TextControl?[] OptionScrollTextsRight = new TextControl?[14];
    public TextControl?[] OptionSmallTexts = new TextControl?[14];
    public WireButtonControl?[] OptionSmallButtons = new WireButtonControl?[14];
    public TextControl?[] OptionSmallButtonTexts = new TextControl?[14];
    public Window3D? OptionStaticBar;
    public WireButtonControl? CancelButton;
    public TextControl? CancelText;
    public WireButtonControl? DefaultsButton;
    public TextControl? DefaultsText;
    public float[] OptionValuesWhenShown = [];
    public UIScroll? OptionsScroll;
    public int FirstShownOption;
    public BaseRichTextWindow? CreditsMessage;
    public int ShownPage;
    public int PressedButton;
    public List<PreferenceKey>[] KeyGroups = [[], [], []];
    public int ShownGroup;
    public double TabSlide;
    public bool PageChanged;
    public bool SettingUp;
    public bool QuestionShown;
    public bool MouseShownBeforePause;
    public bool AwaitingKey;
    public bool ConfirmingDisplay;
    public PreferenceKey AwaitedKeyRow = new();
    public bool AwaitingSecondKey;
    public bool FoundSecondKey;
    public bool KeyFound;
    public int FoundRow;
    public int FoundGroup;
    public int FoundCommand;
    public double ModelTurnDegrees;
    public bool PageChosen;
    public bool TurnedOver;
    public bool SlidingOut;
    public double CreditsScrollPosition;
    public uint DisplayWidth;
    public bool DisplayIs32Bit;
    public double ConfirmSecondsLeft;
    public bool SpreadingDetail;
    public PreferenceResolution[] Resolutions = new PreferenceResolution[10];
    public bool[] ResolutionAvailable = new bool[10];
    public int OfferedCount;
    public int[] OfferedIndex = new int[10];
    public bool Offers32BitModes;

    public override bool Setup(Window3D? parent, object? argument)
    {
        SettingUp = true;
        ApplyOptionsWhenRead = false;
        ModelTurnDegrees = 0.0;
        PageChosen = false;
        TurnedOver = false;
        SlidingOut = false;
        TabSlide = -2.0;
        Offers32BitModes = false;
        AwaitingKey = false;
        ConfirmingDisplay = false;
        Closed = false;
        SpreadingDetail = false;
        PageChanged = false;
        KeyFound = false;
        QuestionShown = false;
        Box = null;
        CloseButton = null;
        CreditsButton = null;
        CreditsText = null;

        int index, buttonIndex;
        for (index = 0; index < 5; index++)
        {
            Resolutions[index].Width = s_resolutionWidths[index];
            Resolutions[index].Height = s_resolutionHeights[index];
            Resolutions[index].BitsPerPixel = 16;
            Resolutions[index + 5].Width = s_resolutionWidths[index];
            Resolutions[index + 5].Height = s_resolutionHeights[index];
            Resolutions[index + 5].BitsPerPixel = 32;
        }
        for (index = 0; index < 10; index++)
        {
            ResolutionAvailable[index] = false;
            OfferedIndex[index] = -1;
        }
        OfferedCount = 0;
        FindResolutions();

        ShownGroup = 0;
        WindowManager.NeuroNetDialogOpen = true;
        InGame = (int)argument! == 0;
        if (InGame)
        {
            MouseShownBeforePause = NeuroNetPause.Suspend();
        }
        ShownPage = PageKeys;

        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        if (InGame)
        {
            CreateStatic("Options_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
                null, zero, false, false, false, true, true, false, 0);
            CreateStatic("OptionsBox", "Interface\\NeuroNet\\Inventory\\FRONT_options_box2.cmp",
                new Vector(0.0f, -0.075f, -1.0f), null, zero, false, false, false, true, true, false, 0);
        }
        else
        {
            Box = CreateStatic("big box", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box2.cmp",
                new Vector(0.15f, -0.051f, -1.0f), null, zero, false, false, false, true, true, false, 0);
        }

        ChosenWidth = 0;
        DisplayWidth = 0;
        DisplayIs32Bit = ClientConfig.Current.Display.ColorBpp == 32;
        ChosenIs32Bit = DisplayIs32Bit;
        if (!Offers32BitModes && DisplayIs32Bit)
        {
            DisplayIs32Bit = false;
            ChosenIs32Bit = false;
        }

        if (InGame)
        {
            CloseButton = CreateButtonControl("PreferencesCloseButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.43f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);
            ScreenTitle = CreateText("Screen Title", "PageHeader", new Vector(-0.09f, 0.247f, 0.0f), null, 0.481f, 0.06f,
                (int)IdsOptions, 1, 0, true);
        }
        else
        {
            ScreenTitle = CreateText("Screen Title", "PageHeader", new Vector(-0.09f, 0.279f, 0.0f), null, 0.481f, 0.06f,
                (int)IdsOptions, 1, 0, true);
        }
        ScreenTitle!.Color = InterfaceColors.LightBlue;

        float tabX = -0.3f;
        float top = 0.205f;
        float step = 0.077f;
        if (!InGame)
        {
            tabX = -0.33f;
            top = 0.21f;
            step = 0.085f;
        }
        const string ButtonModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
        InterfaceButton = CreateButtonControl("interfaceButton", ButtonModel, null, "ui_select_item", null,
            new Vector(tabX, top, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, 0, 0, 0);
        KeymapButton = CreateButtonControl("keymapButton", ButtonModel, null, "ui_select_item", null,
            new Vector(tabX, top - step, 0.0f), null, new Vector(0.13f, 0.025f, 0.0f), false, false, 0, 0, 0);
        VideoButton = CreateButtonControl("VideoButton", ButtonModel, null, "ui_select_item", null,
            new Vector(tabX, top - step * 2, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, 0, 0, 0);
        AudioButton = CreateButtonControl("AudioButton", ButtonModel, null, "ui_select_item", null,
            new Vector(tabX, top - step * 3, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, 0, 0, 0);
        if (!InGame)
        {
            CreditsButton = CreateButtonControl("CreditsButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top - step * 4, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, 0, 0, 0);
        }
        MainMenuButton = CreateButtonControl("MainMenuButton", ButtonModel, null, "ui_select_item", null,
            new Vector(tabX, top - step * 6, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, 0, 0, 0);

        tabX = (float)(tabX - 0.13);
        TabTexts[1] = CreateText("InterfaceText", "ButtonText", new Vector(tabX, (float)(top + 0.015), 0.0f), null, 0.258f, 0.03f, (int)IdsGeneral, 1, 0, true);
        TabTexts[1]!.SetClickable(true);
        TabTexts[0] = CreateText("keymapText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step), 0.0f), null, 0.258f, 0.03f,
            (int)IdsControls, 1, 0, true);
        TabTexts[0]!.SetClickable(true);
        TabTexts[2] = CreateText("VideoText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 2), 0.0f), null, 0.258f, 0.03f,
            (int)IdsPerformance, 1, 0, true);
        TabTexts[2]!.SetClickable(true);
        TabTexts[3] = CreateText("AudioText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 3), 0.0f), null, 0.258f, 0.03f,
            (int)IdsAudio, 1, 0, true);
        TabTexts[3]!.SetClickable(true);
        if (!InGame)
        {
            CreditsText = CreateText("CreditsText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 4), 0.0f), null, 0.258f,
                0.03f, (int)IdsCredits, 1, 0, true);
            CreditsText!.SetClickable(true);
            MainMenuText = CreateText("mainMenuText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 6), 0.0f), null, 0.258f,
                0.03f, (int)IdsMainMenu, 1, 0, true);
        }
        else
        {
            MainMenuText = CreateText("mainMenuText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 6), 0.0f), null, 0.258f,
                0.03f, (int)ResourceStrings.IdsReturnToGame, 1, 0, true);
        }
        MainMenuText!.SetClickable(true);
        MainMenuText!.Color = InterfaceColors.LightBlue;

        top = 0.195f;
        if (!InGame)
        {
            top = 0.205f;
        }
        ReadOptions(s_optionsFile);
        string name;
        for (index = 0; index < OptionRowCount; index++)
        {
            float rowY = top - index * 0.035f;
            name = $"opt_titleText {index}";
            OptionTitleTexts[index] = CreateText(name, "PageHeader", new Vector(-0.03f, rowY, 0.0f), null, 0.215f, 0.03f, 0,
                0, 0, false);
            name = $"opt_text {index}";
            OptionTexts[index] = CreateText(name, "SubHeader", new Vector(0.0f, rowY, 0.0f), null, 0.215f, 0.03f, 0, 0, 0,
                false);
            OptionTexts[index]!.SetClickable(true);
            OptionTexts[index]!.MouseBlink = false;
            name = $"opt_toggle {index}";
            OptionToggles[index] = CreateToggleButton(name, "Interface\\NeuroNet\\Inventory\\check.3db",
                "Interface\\NeuroNet\\Inventory\\repairblackbox.3db", "ui_shipview_select", null,
                new Vector(0.415f, rowY, 0.0f), null, new Vector(0.015f, 0.015f, 0.0f), false, false, (int)IdsEnabled,
                (int)IdsDisabled);
            OptionToggles[index]!.SetDrawWire(true);
            OptionToggles[index]!.CustomColor = InterfaceColors.Gray;
            name = $"opt_toggleText {index}";
            OptionToggleTexts[index] = CreateText(name, "SubHeader", new Vector(0.28f, rowY - 0.003f, 0.0f), null, 0.22f, 0.03f, 0, 2, 0, false);
            name = $"opt_scroll {index}";
            OptionScrolls[index] = CreateScroll(name, new Vector(0.19f, top + 0.007f - index * 0.035f, -1.0f), 0.24f, 0.014f, 0, 100, 1,
                true);
            OptionScrolls[index]!.SetScrollRange(0, 100);
            MakeDiscrete(OptionScrolls[index]);
            name = $"opt_smallText {index}";
            OptionSmallTexts[index] = CreateText(name, "HudSmall", new Vector(0.133f, rowY, 0.0f), null, 0.11f, 0.02f, 0, 2, 0,
                false);
            name = $"opt_scrollTextLeft {index}";
            OptionScrollTextsLeft[index] = CreateText(name, "ToolTip", new Vector(0.26f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, 0,
                0, 0, false);
            name = $"opt_scrollTextRight {index}";
            OptionScrollTextsRight[index] = CreateText(name, "ToolTip", new Vector(0.359f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, 0, 2, 0, false);
            name = $"opt_smallBtn {index}";
            OptionSmallButtons[index] = CreateButton(name, "ui_select_item", new Vector(0.32f, rowY, 0.0f), new Vector(0.09f, 0.011f, 0.0f),
                false, 0, 0, 0);
            OptionSmallButtons[index]!.Color = InterfaceColors.Gray;
            OptionSmallButtons[index]!.Flush = true;
            name = $"opt_smallBtnText {index}";
            OptionSmallButtonTexts[index] = CreateText(name, "ItemName", new Vector(0.32f, rowY - 0.003f, 0.0f), null, 0.18f, 0.03f, 0, 1, 0, false);
        }

        FirstShownOption = 0;
        OptionsScroll = CreateScroll("opt_rows_scroll", new Vector(0.445f, top + 0.015f, -1.0f), 0.015f,
            OptionRowCount * 0.035f - 0.005f, 0, OptionRowCount - 1, OptionRowCount, false);
        OptionsScroll!.Hide();

        OptionStaticBar = CreateWireStatic("opt_static_bar", new Vector(0.31f, 0.31f, -1.0f), new Vector(0.53f, 0.0295f, 0.0f), false,
            0, WireControls.Top);
        CancelButton = CreateButton("opt_cancel_btn", "ui_select_item", new Vector(0.301f, -0.295f, 0.0f),
            new Vector(0.07f, 0.015f, 0.0f), false, 0, 0, 0);
        DefaultsButton = CreateButton("opt_set_defaults_btn", "ui_select_item", new Vector(-0.015f, -0.295f, 0.0f),
            new Vector(0.07f, 0.015f, 0.0f), false, 0, 0, 0);
        CancelButton!.Color = InterfaceColors.Gray;
        DefaultsButton!.Color = InterfaceColors.Gray;
        CancelText = CreateText("opt_cancel_txt", "ItemName", new Vector(0.301f, -0.297f, 0.0f), null, 0.27f, 0.03f, (int)ResourceStrings.IdsCancel, 1, 0, false);
        DefaultsText = CreateText("opt_set_defaults_txt", "ItemName", new Vector(-0.015f, -0.297f, 0.0f), null, 0.27f,
            0.03f, (int)IdsDefault, 1, 0, false);
        UICycle? cycle = CreateCycle("video_mode_cycle", new Vector(0.415f, 0.219f, -1.0f), 0.012f, 0.025f, 0, 0, 0, false);
        DisplayModeControls[0] = cycle;
        DisplayModeControls[1] = CreateWireStatic("video_mode_box", new Vector(0.604f, 0.412f, -1.0f), new Vector(0.22f, 0.025f, 0.0f),
            false, 0, WireControls.AllSides);
        DisplayModeControls[2] = CreateWireStatic("video_mode_box2", new Vector(0.842f, 0.412f, -1.0f), new Vector(0.013f, 0.025f, 0.0f),
            false, 0, WireControls.AllSides);
        DisplayModeControls[3] = CreateText("video_mode_text", "ItemName", new Vector(0.301f, 0.202f, 0.0f), null, 0.219f, 0.03f,
            0, 1, 0, false);
        MakeDiscrete(cycle);
        DisplayModeControls[3]!.SetClickable(true);
        SetChanged(false);
        HideAudioPage();
        HideVideoPage();

        ReadKeyGroups(s_keysFile);
        KeymapScroll = CreateScroll("keymap_scroll", new Vector(0.415f, 0.135f, -1.0f), 0.015f, 0.39f, 0,
            KeyGroups[0].Count, KeyRowCount, false);
        for (buttonIndex = 0; buttonIndex < 3; buttonIndex++)
        {
            name = $"IGroup_Btn_Row{buttonIndex}";
            GroupButtons[buttonIndex] = CreateButton(name, "ui_select_item", new Vector((float)(buttonIndex * 0.175 - 0.03), 0.19f, 0.0f),
                new Vector(0.07f, 0.015f, 0.0f), false, 0, 0, WireControls.AllSides);
            GroupButtons[buttonIndex]!.BlinkOver = false;
        }
        GroupTexts[0] = CreateText("IGroup_Txt_Row1", "ItemName", new Vector(-0.028f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            (int)IdsShipControls, 1, 0, false);
        GroupTexts[1] = CreateText("IGroup_Txt_Row2", "ItemName", new Vector(0.148f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            (int)IdsUserInterface, 1, 0, false);
        GroupTexts[2] = CreateText("IGroup_Txt_Row3", "ItemName", new Vector(0.324f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
            (int)IdsMultiplayer, 1, 0, false);
        for (index = 0; index < 3; index++)
        {
            GroupTexts[index]!.SetClickable(true);
        }
        for (buttonIndex = 0; buttonIndex < KeyRowCount; buttonIndex++)
        {
            name = $"IBtn_Row{buttonIndex}";
            KeyButtons[buttonIndex] = CreateButton(name, "ui_select_item", new Vector(0.34f, (float)(0.1745 - (buttonIndex - 1) * 0.059), -1.0f),
                new Vector(0.15f, 0.0295f, 0.0f), false, 0, 0, WireControls.Right | WireControls.Left);
            KeyButtons[buttonIndex]!.BlinkOver = false;
            name = $"IBtn_alt_Row{buttonIndex}";
            SecondKeyButtons[buttonIndex] = CreateButton(name, "ui_select_item", new Vector(0.64f, (float)(0.1745 - (buttonIndex - 1) * 0.059), -1.0f),
                new Vector(0.15f, 0.0295f, 0.0f), false, 0, 0, 0);
            SecondKeyButtons[buttonIndex]!.Sides = 0;
            name = $"ICommand_Row{buttonIndex}";
            CommandTexts[buttonIndex] = CreateText(name, "ItemName", new Vector(-0.014f, (float)(0.128f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                0.196f, 0.03f, 0, 0, 0, false);
            CommandTexts[buttonIndex]!.SetClickable(true);
            CommandTexts[buttonIndex]!.MouseBlink = false;
            name = $"IKey_Row{buttonIndex}";
            KeyTexts[buttonIndex] = CreateText(name, "ItemName", new Vector(0.17f, (float)(0.133f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                0.145f, 0.017f, 0, 1, 0, false);
            name = $"IKey_alt_Row{buttonIndex}";
            SecondKeyTexts[buttonIndex] = CreateText(name, "ItemName", new Vector(0.316f, (float)(0.133f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                0.145f, 0.017f, 0, 1, 0, false);
            KeyTexts[buttonIndex]!.SetClickable(true);
            SecondKeyTexts[buttonIndex]!.SetClickable(true);
        }
        KeymapPrimaryHeading = CreateText("keymap_col1", "ItemName", new Vector(0.17f, 0.153f, 0.0f), null, 0.145f, 0.017f, (int)IdsPrimary, 1, 0, false);
        KeymapSecondaryHeading = CreateText("keymap_col2", "ItemName", new Vector(0.316f, 0.153f, 0.0f), null, 0.145f, 0.017f, (int)IdsSecondary, 1, 0, false);
        for (index = 0; index < OptionRowCount; index++)
        {
            name = $"Istatics_Row{index}";
            RowFrames[index] = CreateWireStatic(name, new Vector(0.287f, (float)(0.1745 - (index - 1) * 0.059), -1.0f),
                new Vector(0.53f, 0.0295f, 0.0f), false, 0, WireControls.Top);
        }
        RowFrames[13]!.Flush = true;
        FillKeyRows(0);
        HideKeyMapPage();

        RichTextWindow? credits = CreateRichText("CreditsMessageText", 0.5f, 0.44f, new Vector(-0.113f, 0.208f, -1.0f), false);
        CreditsMessage = credits;
        credits!.Clear();
        RenderDisplayList infocards = new RenderDisplayList();
        for (index = 0; index < 20; index++)
        {
            credits.Append(new ParagraphNode());
        }
        for (uint ids = IdsCreditsFirst; ids <= IdsCreditsLast; ids++)
        {
            RichText.ReadInfocard(ids, infocards);
        }
        credits.Append(infocards);
        infocards.Delete();
        if (!InGame)
        {
            HideCredits(this);
        }

        SetKeyFrame = CreateStatic("SetKeyFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
            new Vector(0.0f, 0.0f, -1.0f), null, zero, false, false, false, true, true, false, 0);
        SetKeyTopText = CreateText("SetKeyFrameText1", "ConfirmText", new Vector(-0.011f, 0.08f, 0.0f), null, 0.27f, 0.03f,
            (int)IdsPressNewKeyFor, 1, 0, false);
        SetKeyMiddleText = CreateText("SetKeyFrameText2", "ConfirmText", new Vector(-0.011f, 0.04f, 0.0f), null, 0.27f, 0.03f,
            0, 1, 0, false);
        SetKeyBottomText = CreateText("SetKeyFrameText3", "ConfirmText", new Vector(-0.011f, -0.006f, 0.0f), null, 0.27f, 0.03f,
            0, 1, 0, false);
        SetKeyOverwriteButton = CreateButton("SetKeyOverwriteBtn", "ui_select_item", new Vector(-0.112f, -0.07f, 0.0f),
            new Vector(0.1f, 0.021f, 0.0f), false, 0, 0, 0);
        SetKeyCancelButton = CreateButton("SetKeyCancelBtn", "ui_select_item", new Vector(0.112f, -0.07f, 0.0f),
            new Vector(0.1f, 0.021f, 0.0f), false, 0, 0, 0);
        SetKeyCancelButton!.Flush = true;
        SetKeyOverwriteText = CreateText("keymap_keyBtnText1", "ButtonText", new Vector(-0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
            (int)IdsContinue, 1, 0, false);
        SetKeyCancelText = CreateText("keymap_keyBtnText2", "ButtonText", new Vector(0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
            (int)ResourceStrings.IdsCancel, 1, 0, false);
        HidePrompt(this);

        HideRows(false);
        HideRows(true);
        HideInterfacePage();
        if (InGame)
        {
            ShowInterfacePage();
        }
        SetOffset(new Vector(0.0f, 0.0f, -1.0f));
        MoveTo(Transform.Translation);
        ZOrder = 100;
        Layer = 6;
        SettingUp = false;
        if (!base.Setup(parent, argument))
        {
            Closed = true;
            return false;
        }
        return true;
    }

    public override void Update()
    {
        base.Update();
        double delta = FrameTiming.GetDelta();

        Window3D?[] tabButtons = new Window3D?[] { InterfaceButton, KeymapButton, VideoButton, AudioButton, CreditsButton, MainMenuButton };
        Window3D?[] tabTexts = new Window3D?[] { TabTexts[1], TabTexts[0], TabTexts[2], TabTexts[3], CreditsText, MainMenuText };
        void SlideTabs()
        {
            for (int tabIndex = 0; tabIndex < 6; tabIndex++)
            {
                double offsetX = (6 - tabIndex) * 0.1 + TabSlide;
                if (offsetX > 0.0)
                {
                    tabButtons[tabIndex]!.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                    tabTexts[tabIndex]!.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    tabButtons[tabIndex]!.MoveTo(new Vector((float)offsetX, 0.0f, 0.0f));
                    tabTexts[tabIndex]!.MoveTo(new Vector((float)offsetX, 0.0f, 0.0f));
                }
            }
        }
        if (delta > 0.2)
        {
            delta = 0.2;
        }
        if (TabSlide < 1.0 && !InGame && !SlidingOut)
        {
            TabSlide += delta * 1.5;
            SlideTabs();
            if (TabSlide > 0.0)
            {
                ShowInterfacePage();
                ShowInterfacePage();
                PageChosen = false;
                Box!.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                TabSlide = 1.0;
            }
            else
            {
                Box!.MoveTo(new Vector((float)(TabSlide * -1.2), 0.0f, 0.0f));
            }
            if (TabSlide > -0.8 && TabSlide < -0.1)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
        }
        else if (SlidingOut && !InGame)
        {
            if (delta > 0.03)
            {
                delta = 0.03;
            }
            TabSlide -= delta * 1.5;
            SlideTabs();
            if (TabSlide + 0.6 > 0.0)
            {
                InterfaceSound.Play(InterfaceSound.MotionSwish);
            }
            if (TabSlide < -1.0)
            {
                for (int tabIndex = 0; tabIndex < 6; tabIndex++)
                {
                    tabButtons[tabIndex]!.Hide();
                    tabTexts[tabIndex]!.Hide();
                }
                Closed = true;
                WindowManager.NeuroNetDialogOpen = false;
                return;
            }
            Box!.MoveTo(new Vector((float)(TabSlide * -1.2), 0.0f, 0.0f));
        }

        if (!InGame)
        {
            if (PageChosen)
            {
                if (delta > 0.03)
                {
                    delta = 0.03;
                }
                ModelTurnDegrees += delta * TurnDegreesPerSecond;
                if (ModelTurnDegrees >= 180.0)
                {
                    ModelTurnDegrees = 0.0;
                    ShowChosenPage(this);
                    TurnedOver = !TurnedOver;
                    PageChosen = false;
                }
                Matrix3 orientation = OrientationMatrices.FromYawPitchRoll(new Vector((float)(TurnedOver ? ModelTurnDegrees + 180.0 : ModelTurnDegrees), 0.0f, 0.0f));
                EngineHost.Engine.SetOrientation(Box!.Object.GetInstance(), orientation);
                EngineHost.Engine.UpdateInstance(Box.Object.GetInstance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
            }
        }
        else
        {
            ShowChosenPage(this);
            PageChosen = false;
        }

        if (ShownPage == PageCredits && !PageChosen)
        {
            CreditsScrollPosition += delta * CreditsScrollSpeed;
            CreditsMessage!.SetScroll(0, DoubleToInt(CreditsScrollPosition));
        }

        if (ConfirmingDisplay)
        {
            ConfirmSecondsLeft -= delta;
            if (ConfirmSecondsLeft <= 0.0)
            {
                Cancel();
                return;
            }
            string text = ConfirmSecondsLeft.ToString("F0", CultureInfo.InvariantCulture);
            SetKeyBottomText!.ReplaceText(text);
        }
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (window.Visible)
            {
                if (window.AsControl() == SetKeyFrame)
                {
                    NeuroNet.FlushControls();
                }
                window.Draw();
            }
        }
    }

    public void HideRows(bool hide)
    {
        if (ShownPage == PageKeys)
        {
            for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
            {
                if (hide)
                {
                    KeyButtons[rowIndex]!.Hide();
                    SecondKeyButtons[rowIndex]!.Hide();
                    KeyTexts[rowIndex]!.SetClickable(false);
                    SecondKeyTexts[rowIndex]!.SetClickable(false);
                    CommandTexts[rowIndex]!.Hide();
                    KeyTexts[rowIndex]!.Hide();
                    SecondKeyTexts[rowIndex]!.Hide();
                    RowFrames[rowIndex]!.Hide();
                }
                else
                {
                    KeyButtons[rowIndex]!.Show();
                    SecondKeyButtons[rowIndex]!.Show();
                    CommandTexts[rowIndex]!.Show();
                    KeyTexts[rowIndex]!.Show();
                    SecondKeyTexts[rowIndex]!.Show();
                    RowFrames[rowIndex]!.Show();
                    KeyTexts[rowIndex]!.SetClickable(true);
                    SecondKeyTexts[rowIndex]!.SetClickable(true);
                }
            }
            if (!hide)
            {
                KeymapScroll!.Show();
                RowFrames[13]!.Show();
                return;
            }
            KeymapScroll!.Hide();
            RowFrames[13]!.Hide();
        }
        else if (ShownPage == PageInterface || ShownPage == PageAudio || ShownPage == PageVideo)
        {
            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
            {
                if (hide)
                {
                    OptionToggles[rowIndex]!.Hide();
                    OptionScrolls[rowIndex]!.Hide();
                    OptionSmallButtons[rowIndex]!.Hide();
                    OptionSmallButtonTexts[rowIndex]!.Hide();
                    OptionTexts[rowIndex]!.SetClickable(false);
                }
                else
                {
                    OptionTexts[rowIndex]!.SetClickable(true);
                }
            }
            if (!hide)
            {
                ScrollOptions(FirstShownOption);
                return;
            }
            OptionsScroll!.Hide();
        }
        if (hide)
        {
            CreditsMessage!.Hide();
        }
    }

    public void ShowPrompt()
    {
        SetTextResource(SetKeyOverwriteText, IdsContinue);
        SetTextResource(SetKeyCancelText, ResourceStrings.IdsCancel);
        SetKeyFrame!.Show();
        HideRows(true);
        SetKeyOverwriteButton!.Show();
        SetKeyCancelButton!.Show();
        SetKeyOverwriteText!.Show();
        SetKeyCancelText!.Show();
        SetKeyTopText!.Show();
        if (ConfirmingDisplay || AwaitingKey)
        {
            SetKeyMiddleText!.Show();
            SetKeyBottomText!.Show();
        }
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.TextMouseOver || message == ControlNotification.MouseOver)
        {
            if (ShownPage != PageKeys)
            {
                if (ShownPage == PageInterface && (sender == DisplayModeControls[0] || sender == DisplayModeControls[3]))
                {
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        if (InterfaceOptions[rowIndex].Ids == IdsOptionResolution)
                        {
                            ShowRowTip(rowIndex);
                        }
                    }
                }
                else
                {
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        if (sender == OptionTexts[rowIndex] || sender == OptionToggles[rowIndex] ||
                            sender == OptionToggleTexts[rowIndex] || sender == OptionScrolls[rowIndex] ||
                            sender == OptionSmallTexts[rowIndex] || sender == OptionSmallButtons[rowIndex] ||
                            sender == OptionSmallButtonTexts[rowIndex])
                        {
                            ShowRowTip(rowIndex);
                        }
                    }
                }
            }
            else
            {
                for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
                {
                    if (sender == KeyTexts[rowIndex] || sender == SecondKeyTexts[rowIndex])
                    {
                        Rollover.ShowAt(IdsKeyAssignmentTip, 0.0f, 0.2f);
                    }
                    else if (sender == CommandTexts[rowIndex])
                    {
                        ShowRowTip(rowIndex);
                    }
                }
            }
        }
        if (message == ControlNotification.HandlesToolTip && TabSlide < 0.0)
        {
            return true;
        }
        if (PageChosen)
        {
            return false;
        }

        if (QuestionShown)
        {
            if (message == ControlNotification.Clicked)
            {
                if (sender == SetKeyOverwriteButton)
                {
                    if (ShownPage == PageKeys)
                    {
                        KeyMap.SaveUser(KeyMap.GetUserPath());
                    }
                    else
                    {
                        if (ConfirmingDisplay)
                        {
                            ConfirmingDisplay = false;
                            DisplayWidth = ChosenWidth;
                            DisplayIs32Bit = ChosenIs32Bit;
                            LayoutRows(IdsOptionResolution);
                        }
                        ReadRowValues();
                    }
                    SetChanged(false);
                    ShowQuestion(false);
                    HideShownPage(this);
                    if (!PageChanged)
                    {
                        PressButton();
                    }
                    PerformanceOptions.Save(s_perfOptionsFile);
                    return true;
                }
                if (sender == SetKeyCancelButton)
                {
                    Cancel();
                    return true;
                }
            }
        }
        else if (ConfirmingDisplay)
        {
            if (message == ControlNotification.Clicked)
            {
                if (sender == SetKeyOverwriteButton)
                {
                    ConfirmingDisplay = false;
                    HidePrompt(this);
                    HideRows(false);
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        OptionTexts[rowIndex]!.SetClickable(true);
                    }
                    DisplayWidth = ChosenWidth;
                    DisplayIs32Bit = ChosenIs32Bit;
                    LayoutRows(IdsOptionResolution);
                    UpdateChanged(-1, -1.0f);
                    return true;
                }
                if (sender == SetKeyCancelButton)
                {
                    SetResolution(DisplayWidth, DisplayIs32Bit);
                    ConfirmingDisplay = false;
                    HidePrompt(this);
                    HideRows(false);
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        OptionTexts[rowIndex]!.SetClickable(true);
                    }
                    ChosenWidth = DisplayWidth;
                    ChosenIs32Bit = DisplayIs32Bit;
                    LayoutRows(IdsOptionResolution);
                    UpdateChanged(-1, -1.0f);
                    return true;
                }
            }
        }
        else if (AwaitingKey)
        {
            if (message == ControlNotification.Clicked)
            {
                if (sender == SetKeyOverwriteButton)
                {
                    KeyBinding replacedKey = AwaitingSecondKey ? AwaitedKeyRow.SecondKey : AwaitedKeyRow.FirstKey;
                    if (KeyFound)
                    {
                        List<PreferenceKey> others = GetGroupKeys(FoundGroup);
                        PreferenceKey other = others[FoundRow];
                        KeyBinding taken = FoundSecondKey ? other.SecondKey : other.FirstKey;
                        KeyMap.SetKey(AwaitedKeyRow.CommandId, taken.Key, taken.Modifiers, replacedKey.Key, replacedKey.Modifiers);
                        KeyMap.SetKey(FoundCommand, 0, 0, taken.Key, taken.Modifiers);
                        EndKeyWait(this);
                        SetChanged(true);
                        ReadKeyGroups(s_keysFile);
                        FillKeyRows(KeymapScroll!.GetScrollPosition());
                        KeyFound = false;
                        return true;
                    }
                    KeyMap.SetKey(AwaitedKeyRow.CommandId, 0, 0, replacedKey.Key, replacedKey.Modifiers);
                    SetChanged(true);
                    ReadKeyGroups(s_keysFile);
                    FillKeyRows(KeymapScroll!.GetScrollPosition());
                    EndKeyWait(this);
                    return true;
                }
                if (sender == SetKeyCancelButton)
                {
                    EndKeyWait(this);
                    return true;
                }
            }
        }
        else
        {
            switch (message)
            {
                case ControlNotification.Clicked:
                    switch (ShownPage)
                    {
                        case PageKeys:
                            {
                                for (int groupIndex = 0; groupIndex < 3; groupIndex++)
                                {
                                    if (sender == GroupButtons[groupIndex])
                                    {
                                        ChooseKeyGroup(groupIndex);
                                    }
                                }
                                string? userPath = KeyMap.GetUserPath();
                                string? defaultPath = KeyMap.GetDefaultPath();
                                if (sender == DefaultsButton)
                                {
                                    KeyMap.LoadUser(defaultPath);
                                    SetChanged(true);
                                    ReadKeyGroups(s_keysFile);
                                    FillKeyRows(KeymapScroll!.GetScrollPosition());
                                }
                                else if (sender == CancelButton)
                                {
                                    if (KeyMap.LoadUser(userPath) == 0)
                                    {
                                        KeyMap.LoadUser(defaultPath);
                                    }
                                    SetChanged(false);
                                    ReadKeyGroups(s_keysFile);
                                    FillKeyRows(KeymapScroll!.GetScrollPosition());
                                }
                                else
                                {
                                    for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
                                    {
                                        if (sender == KeyButtons[rowIndex])
                                        {
                                            AwaitKey(KeymapScroll!.GetScrollPosition() + rowIndex, false);
                                        }
                                        else if (sender == SecondKeyButtons[rowIndex])
                                        {
                                            AwaitKey(KeymapScroll!.GetScrollPosition() + rowIndex, true);
                                        }
                                    }
                                }
                            }
                            break;
                        case PageInterface:
                        case PageAudio:
                        case PageVideo:
                            {
                                List<PreferenceOption> options = ShownPage == PageInterface ? InterfaceOptions :
                                    ShownPage == PageAudio ? AudioOptions : VideoOptions;
                                if (sender == CancelButton)
                                {
                                    RestoreRowValues();
                                    SetChanged(false);
                                }
                                else if (sender == DefaultsButton)
                                {
                                    for (int optionIndex = 0; optionIndex < options.Count; optionIndex++)
                                    {
                                        PreferenceOption option = options[optionIndex].Clone();
                                        if (option.NameOnly || option.DefaultPercent == -1)
                                        {
                                            continue;
                                        }
                                        if (option.IsSlider)
                                        {
                                            SetSliderOption(option.Ids, option.DefaultPercent, -1);
                                        }
                                        else
                                        {
                                            SetCheckOption(option.Ids, option.DefaultPercent, -1);
                                        }
                                    }
                                    PerformanceOptions.CallbackClass? detail = PerformanceOptions.FindCallback("default_graphics");
                                    SetSliderOption(IdsOptionGraphicsDetail, FloatToInt(detail!.Applied * 100.0f), -1);
                                    if (ShownPage == PageInterface)
                                    {
                                        uint geometry = 0;
                                        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry);
                                        uint ability = 0;
                                        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability);
                                        ability >>= 20;
                                        LayoutRows(-1);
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
                                        ChosenWidth = width;
                                        int position = -1;
                                        for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
                                        {
                                            if (ResolutionAvailable[resolutionIndex] && Resolutions[resolutionIndex].Width == width && Resolutions[resolutionIndex].BitsPerPixel == depth)
                                            {
                                                position = OfferedIndex[resolutionIndex];
                                                break;
                                            }
                                        }
                                        if (position == -1)
                                        {
                                            position = 0;
                                        }
                                        int row = FindInterfaceRow(this, IdsOptionResolution);
                                        if (row >= 0)
                                        {
                                            DisplayModeControls[0]!.SetScrollRange(0, OfferedCount - 1);
                                            DisplayModeControls[0]!.SetScrollPosition(position);
                                            SetSliderOption(IdsOptionResolution, position, row);
                                        }
                                    }
                                    else
                                    {
                                        LayoutRows(-1);
                                    }
                                    UpdateChanged(-1, -1.0f);
                                }
                                else
                                {
                                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                                    {
                                        if (sender == OptionToggles[rowIndex])
                                        {
                                            SetCheckOption(GetPageOption(this, rowIndex).Ids, OptionToggles[rowIndex]!.State ? 1 : 0, rowIndex);
                                        }
                                        else if (ShownPage == PageInterface && sender == OptionSmallButtons[rowIndex])
                                        {
                                            SetCheckOption(GetPageOption(this, rowIndex).Ids, 0, rowIndex);
                                        }
                                    }
                                }
                            }
                            break;
                        case PageCredits:
                            if (sender == DefaultsButton)
                            {
                                CreditsScrollPosition = 0.0;
                            }
                            break;
                    }

                    if (sender == KeymapButton)
                    {
                        Press(this, PageKeys);
                    }
                    else if (sender == InterfaceButton)
                    {
                        Press(this, PageInterface);
                    }
                    else if (sender == AudioButton)
                    {
                        Press(this, PageAudio);
                    }
                    else if (sender == VideoButton)
                    {
                        Press(this, PageVideo);
                    }
                    else if (sender == CreditsButton)
                    {
                        Press(this, PageCredits);
                    }
                    if (sender == CloseButton || sender == MainMenuButton)
                    {
                        Press(this, ButtonAccept);
                    }
                    break;

                case ControlNotification.ReleasedOutside:
                    if (ShownPage == PageAudio)
                    {
                        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                        {
                            if (sender == OptionScrolls[rowIndex])
                            {
                                int ids = GetPageOption(this, rowIndex).Ids;
                                if (ids == IdsOptionVoiceVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSound.VoiceTest);
                                }
                                if (ids == IdsOptionSoundEffectsVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSound.EffectsTest);
                                }
                                if (ids == IdsOptionMusicVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSound.MusicTest);
                                }
                            }
                        }
                    }
                    break;

                case ControlNotification.ScrollChanged:
                    if (sender == OptionsScroll)
                    {
                        if (value != FirstShownOption)
                        {
                            ScrollOptions(value);
                        }
                        break;
                    }
                    switch (ShownPage)
                    {
                        case PageKeys:
                            if (sender == KeymapScroll)
                            {
                                FillKeyRows(value);
                            }
                            break;
                        case PageInterface:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == OptionScrolls[rowIndex])
                                {
                                    SetSliderOption(GetPageOption(this, rowIndex).Ids, value, rowIndex);
                                }
                            }
                            if (sender == DisplayModeControls[0])
                            {
                                SetSliderOption(IdsOptionResolution, value, FindInterfaceRow(this, IdsOptionResolution));
                            }
                            break;
                        case PageAudio:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == OptionScrolls[rowIndex])
                                {
                                    SetSliderOption(GetPageOption(this, rowIndex).Ids, value, rowIndex);
                                }
                            }
                            break;
                        case PageVideo:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == OptionScrolls[rowIndex])
                                {
                                    SetSliderOption(GetPageOption(this, rowIndex).Ids, value, rowIndex);
                                }
                            }
                            break;
                    }
                    break;
            }
        }
        return false;
    }

    private static readonly int[] s_reservedKeys = new int[] { VirtualKeys.Shift, VirtualKeys.Control, VirtualKeys.Menu, VirtualKeys.Escape, VirtualKeys.F1, KeyMap.KeyButton0, VirtualKeys.LeftWindows, VirtualKeys.RightWindows };

    public bool TakeKey(int key, KeyModifiers modifiers)
    {
        foreach (int reservedKey in s_reservedKeys)
        {
            if (key == reservedKey)
            {
                return false;
            }
        }

        FoundRow = -1;
        FoundSecondKey = false;
        for (int groupIndex = 0; groupIndex < 4 && FoundRow == -1; groupIndex++)
        {
            List<PreferenceKey> keys = GetGroupKeys(groupIndex);
            for (int keyIndex = 0; keyIndex < keys.Count && FoundRow == -1; keyIndex++)
            {
                if (key == keys[keyIndex].FirstKey.Key && keys[keyIndex].FirstKey.Modifiers == modifiers)
                {
                    FoundRow = keyIndex;
                    FoundGroup = groupIndex;
                    FoundCommand = keys[keyIndex].CommandId;
                    FoundSecondKey = false;
                    KeyFound = true;
                }
                else if (key == keys[keyIndex].SecondKey.Key && keys[keyIndex].SecondKey.Modifiers == modifiers)
                {
                    FoundRow = keyIndex;
                    FoundGroup = groupIndex;
                    FoundCommand = keys[keyIndex].CommandId;
                    FoundSecondKey = true;
                    KeyFound = true;
                }
            }
        }

        if (FoundRow < 0)
        {
            KeyBinding replacedKey = AwaitingSecondKey ? AwaitedKeyRow.SecondKey : AwaitedKeyRow.FirstKey;
            KeyMap.SetKey(AwaitedKeyRow.CommandId, key, modifiers, replacedKey.Key, replacedKey.Modifiers);
            SetChanged(true);
            ReadKeyGroups(s_keysFile);
            FillKeyRows(KeymapScroll!.GetScrollPosition());
            EndKeyWait(this);
            return true;
        }

        for (int keyRowIndex = 0; keyRowIndex < KeyRowCount; keyRowIndex++)
        {
            KeyButtons[keyRowIndex]!.Hide();
            SecondKeyButtons[keyRowIndex]!.Hide();
            RowFrames[keyRowIndex]!.Hide();
        }
        string name = "";
        PreferenceKey other = GetGroupKeys(FoundGroup)[FoundRow];
        KeyMap.GetKeyName(FoundSecondKey ? other.SecondKey : other.FirstKey, ref name, 256);
        SetKeyTopText!.SetText(name);
        SetTextResource(SetKeyMiddleText, IdsAlreadyMappedTo);
        SetTextResource(SetKeyBottomText, (uint)other.NameIds);
        SetTextResource(SetKeyOverwriteText, IdsContinue);
        ShowPrompt();
        return true;
    }

    public override bool HandleCommand(int message, WindowControl? sender, int value)
    {
        return false;
    }

    public override bool OnMouseButton(WindowEvent? @event)
    {
        if (AwaitingKey)
        {
            if (@event!.Key == KeyMap.KeyButton0)
            {
                return true;
            }
            if (@event.Type != WindowEvent.Pressed || TakeKey(@event.Key, 0))
            {
                return true;
            }
        }
        return false;
    }

    public override bool OnKey(int key, in WindowKey state)
    {
        if (AwaitingKey)
        {
            if (!state.Down)
            {
                return false;
            }
            KeyModifiers held = KeyMap.GetModifiers();
            if (key == VirtualKeys.F4)
            {
                if (held == KeyModifiers.Alt)
                {
                    return false;
                }
            }
            else if (key == VirtualKeys.Print)
            {
                return false;
            }
            else if (key == VirtualKeys.Escape)
            {
                EndKeyWait(this);
                return true;
            }
            KeyModifiers modifiers = KeyModifiers.None;
            if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Shift) & 0x8000) != 0)
            {
                modifiers = KeyModifiers.Shift;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Control) & 0x8000) != 0)
            {
                modifiers = KeyModifiers.Control;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Menu) & 0x8000) != 0)
            {
                modifiers = KeyModifiers.Alt;
            }
            TakeKey(key, modifiers);
            return true;
        }

        if (!state.Down || key != VirtualKeys.Escape)
        {
            return false;
        }
        if (QuestionShown)
        {
            Cancel();
            return true;
        }
        Press(this, ButtonClose);
        StopTestSounds();
        return true;
    }

    public List<PreferenceKey> GetGroupKeys(int group)
    {
        if (group >= 0 && group < 3)
        {
            return [.. KeyGroups[group].Select(key => key.Clone())];
        }
        return [];
    }

    public List<PreferenceKey> GetShownGroupKeys()
    {
        return GetGroupKeys(ShownGroup);
    }

    public void ChooseKeyGroup(int index)
    {
        ShownGroup = index;
        int count = GetShownGroupKeys().Count;
        KeymapScroll!.SetScrollPosition(0);
        KeymapScroll.SetScrollRange(0, count - 1);
        for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
        {
            if (rowIndex < count)
            {
                KeyButtons[rowIndex]!.Enabled = true;
                SecondKeyButtons[rowIndex]!.Enabled = true;
                CommandTexts[rowIndex]!.Show();
                KeyTexts[rowIndex]!.Show();
                SecondKeyTexts[rowIndex]!.Show();
            }
            else
            {
                KeyButtons[rowIndex]!.Enabled = false;
                SecondKeyButtons[rowIndex]!.Enabled = false;
                CommandTexts[rowIndex]!.Hide();
                KeyTexts[rowIndex]!.Hide();
                SecondKeyTexts[rowIndex]!.Hide();
            }
        }
        FillKeyRows(0);
        if (count <= KeyRowCount)
        {
            KeymapScroll.Hide();
        }
        else
        {
            KeymapScroll.Show();
        }
        for (int groupIndex = 0; groupIndex < 3; groupIndex++)
        {
            if (groupIndex != index)
            {
                GroupTexts[groupIndex]!.Color = InterfaceColors.LightBlue;
            }
        }
        GroupTexts[index]!.Color = InterfaceColors.Yellow;
    }

    public void ShowKeyMapPage()
    {
        if (ShownPage == PageKeys && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PageKeys;
            PageChosen = true;
            TabTexts[0]!.Color = InterfaceColors.Yellow;
            return;
        }
        ChooseKeyGroup(0);
        int index;
        for (index = 0; index < KeyRowCount; index++)
        {
            CommandTexts[index]!.Show();
            KeyTexts[index]!.Show();
            KeyButtons[index]!.Show();
            SecondKeyTexts[index]!.Show();
            SecondKeyButtons[index]!.Show();
        }
        for (index = 0; index < OptionRowCount; index++)
        {
            RowFrames[index]!.Show();
        }
        for (index = 0; index < 3; index++)
        {
            GroupTexts[index]!.Show();
            GroupButtons[index]!.Show();
        }
        KeymapPrimaryHeading!.Show();
        KeymapSecondaryHeading!.Show();
        CancelButton!.Show();
        CancelText!.Show();
        DefaultsButton!.Show();
        DefaultsText!.Show();
        ScreenTitle!.Show();
        SetTextResource(ScreenTitle, IdsControlOptions);
        HideRows(false);
        CreditsMessage!.Hide();
    }

    public void ShowInterfacePage()
    {
        if (ShownPage == PageInterface && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PageInterface;
            PageChosen = true;
            TabTexts[1]!.Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        CancelButton!.Show();
        CancelText!.Show();
        DefaultsButton!.Show();
        DefaultsText!.Show();
        ScreenTitle!.Show();
        SetTextResource(ScreenTitle, IdsGeneralOptions);
        HideRows(false);
        FindResolutions();
    }

    public void ShowVideoPage()
    {
        if (ShownPage == PageVideo && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PageVideo;
            PageChosen = true;
            TabTexts[2]!.Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        CancelButton!.Show();
        CancelText!.Show();
        DefaultsButton!.Show();
        DefaultsText!.Show();
        ScreenTitle!.Show();
        OptionStaticBar!.Show();
        SetTextResource(ScreenTitle, IdsPerformanceOptions);
        HideRows(false);
    }

    public void ShowAudioPage()
    {
        if (ShownPage == PageAudio && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PageAudio;
            PageChosen = true;
            TabTexts[3]!.Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        CancelButton!.Show();
        CancelText!.Show();
        DefaultsButton!.Show();
        DefaultsText!.Show();
        ScreenTitle!.Show();
        SetTextResource(ScreenTitle, IdsAudioOptions);
        HideRows(false);
    }

    public void ShowCreditsPage()
    {
        if (ShownPage == PageCredits && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PageCredits;
            PageChosen = true;
            CreditsText!.Color = InterfaceColors.Yellow;
            return;
        }
        SetTextResource(DefaultsText, IdsReplay);
        CreditsScrollPosition = 0.0;
        CreditsMessage!.Show();
        DefaultsButton!.Show();
        DefaultsText!.Show();
        ScreenTitle!.Show();
        SetTextResource(ScreenTitle, IdsCredits);
        HideRows(false);
    }

    public void HideKeyMapPage()
    {
        if (PageChanged)
        {
            ShowQuestion(true);
            return;
        }
        int index;
        for (index = 0; index < KeyRowCount; index++)
        {
            CommandTexts[index]!.Hide();
            KeyTexts[index]!.Hide();
            SecondKeyTexts[index]!.Hide();
            KeyButtons[index]!.Hide();
            SecondKeyButtons[index]!.Hide();
        }
        for (index = 0; index < OptionRowCount; index++)
        {
            RowFrames[index]!.Hide();
        }
        for (index = 0; index < 3; index++)
        {
            GroupTexts[index]!.Hide();
            GroupButtons[index]!.Hide();
        }
        KeymapPrimaryHeading!.Hide();
        KeymapSecondaryHeading!.Hide();
        KeymapScroll!.Hide();
        CancelButton!.Hide();
        CancelText!.Hide();
        DefaultsButton!.Hide();
        DefaultsText!.Hide();
        ScreenTitle!.Hide();
        TabTexts[0]!.Color = InterfaceColors.LightBlue;
    }

    public void HideInterfacePage()
    {
        if (PageChanged)
        {
            ShowQuestion(true);
            return;
        }
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            OptionTitleTexts[rowIndex]!.Hide();
            OptionTexts[rowIndex]!.Hide();
            OptionToggles[rowIndex]!.Hide();
            OptionScrolls[rowIndex]!.Hide();
            OptionSmallTexts[rowIndex]!.Hide();
            OptionScrollTextsLeft[rowIndex]!.Hide();
            OptionScrollTextsRight[rowIndex]!.Hide();
            OptionSmallButtons[rowIndex]!.Hide();
            OptionSmallButtonTexts[rowIndex]!.Hide();
            OptionToggleTexts[rowIndex]!.Hide();
            OptionToggles[rowIndex]!.Enabled = true;
        }
        DisplayModeControls[0]!.Hide();
        DisplayModeControls[1]!.Hide();
        DisplayModeControls[2]!.Hide();
        DisplayModeControls[3]!.Hide();
        OptionsScroll!.Hide();
        ScreenTitle!.Hide();
        CancelButton!.Hide();
        CancelText!.Hide();
        DefaultsButton!.Hide();
        DefaultsText!.Hide();
        TabTexts[1]!.Color = InterfaceColors.LightBlue;
    }

    public void HideVideoPage()
    {
        if (PageChanged)
        {
            ShowQuestion(true);
            return;
        }
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            OptionTitleTexts[rowIndex]!.Hide();
            OptionTexts[rowIndex]!.Hide();
            OptionToggles[rowIndex]!.Hide();
            OptionScrolls[rowIndex]!.Hide();
            OptionSmallTexts[rowIndex]!.Hide();
            OptionScrollTextsLeft[rowIndex]!.Hide();
            OptionScrollTextsRight[rowIndex]!.Hide();
            OptionSmallButtons[rowIndex]!.Hide();
            OptionSmallButtonTexts[rowIndex]!.Hide();
            OptionToggleTexts[rowIndex]!.Hide();
        }
        OptionsScroll!.Hide();
        ScreenTitle!.Hide();
        CancelButton!.Hide();
        CancelText!.Hide();
        DefaultsButton!.Hide();
        DefaultsText!.Hide();
        OptionStaticBar!.Hide();
        TabTexts[2]!.Color = InterfaceColors.LightBlue;
    }

    public void HideAudioPage()
    {
        if (PageChanged)
        {
            ShowQuestion(true);
            return;
        }
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            OptionTitleTexts[rowIndex]!.Hide();
            OptionTexts[rowIndex]!.Hide();
            OptionToggles[rowIndex]!.Hide();
            OptionScrolls[rowIndex]!.Hide();
            OptionSmallTexts[rowIndex]!.Hide();
            OptionScrollTextsLeft[rowIndex]!.Hide();
            OptionScrollTextsRight[rowIndex]!.Hide();
            OptionSmallButtons[rowIndex]!.Hide();
            OptionSmallButtonTexts[rowIndex]!.Hide();
            OptionToggleTexts[rowIndex]!.Hide();
        }
        OptionsScroll!.Hide();
        ScreenTitle!.Hide();
        CancelButton!.Hide();
        CancelText!.Hide();
        DefaultsButton!.Hide();
        DefaultsText!.Hide();
        TabTexts[3]!.Color = InterfaceColors.LightBlue;
    }

    public bool TabCenter(int tab, ref global::Liberty.Platform.Interop.Point center)
    {
        ButtonControl?[] buttons = new ButtonControl?[] { KeymapButton, InterfaceButton, VideoButton, AudioButton };
        if (tab < 0 || tab >= buttons.Length || buttons[tab] == null)
        {
            return false;
        }
        return MouseRay.WorldToPixel(buttons[tab]!.MouseAreaTransform().Translation, ref center);
    }

    public void PressButton()
    {
        if (PressedButton != ButtonAccept && PressedButton != ButtonClose)
        {
            InterfaceSound.PlayOrRestart(InterfaceSound.WindowOpen);
            InterfaceSound.PlayOrRestart(InterfaceSound.NavMapExpand);
        }
        switch (PressedButton)
        {
            case PageKeys:
                ShowKeyMapPage();
                return;
            case PageInterface:
                ShowInterfacePage();
                return;
            case PageVideo:
                ShowVideoPage();
                return;
            case PageAudio:
                ShowAudioPage();
                return;
            case PageCredits:
                ShowCreditsPage();
                return;
            case ButtonAccept:
                if (!InGame)
                {
                    SlidingOut = true;
                    TabSlide = 0.0;
                    KeymapButton!.Enabled = false;
                    InterfaceButton!.Enabled = false;
                    VideoButton!.Enabled = false;
                    AudioButton!.Enabled = false;
                    MainMenuButton!.Enabled = false;
                    HideShownPage(this);
                    PerformanceOptions.Save(s_perfOptionsFile);
                    return;
                }
                Closed = true;
                NeuroNetPause.Resume(MouseShownBeforePause);
                WindowManager.NeuroNetDialogOpen = false;
                PerformanceOptions.Save(s_perfOptionsFile);
                WindowManager.Destroy(this);
                return;
            case ButtonClose:
                Closed = true;
                WindowManager.NeuroNetDialogOpen = false;
                if (InGame)
                {
                    NeuroNetPause.Resume(MouseShownBeforePause);
                    PerformanceOptions.Save(s_perfOptionsFile);
                    WindowManager.Destroy(this);
                }
                return;
        }
    }

    public bool FindDisplayMode(DisplayMode? mode, uint width, uint height, int bitsPerPixel)
    {
        mode!.Width = 0;
        mode.Height = 0;
        uint count = 0;
        RenderHost.Pipeline.GetDisplayModeCount(out count);
        for (uint modeIndex = 0; modeIndex < count; modeIndex++)
        {
            global::Liberty.Graphics.DisplayMode displayMode;
            if (RenderHost.Pipeline.GetDisplayMode(modeIndex, out displayMode) != global::Liberty.Graphics.GraphicsResult.Ok ||
                displayMode.PixelFormat == global::Liberty.Graphics.PixelFormat.P8)
            {
                continue;
            }
            if (width != 0 && width != displayMode.Width)
            {
                continue;
            }
            if (height != 0 && height != displayMode.Height)
            {
                continue;
            }
            uint formatBits = PixelFormatDescription.Of(displayMode.PixelFormat)!.BitsPerPixel;
            if (bitsPerPixel > 0)
            {
                if ((uint)bitsPerPixel != formatBits)
                {
                    continue;
                }
            }
            else if ((uint)mode.ColorBpp != formatBits)
            {
                continue;
            }
            if (displayMode.Width * 3 == displayMode.Height * 4)
            {
                mode.Width = displayMode.Width;
                mode.Height = displayMode.Height;
                break;
            }
        }
        return mode.Width > 0 && mode.Height > 0;
    }

    public void ReadKeyGroups(string? file)
    {
        foreach (List<PreferenceKey> keys in KeyGroups)
        {
            keys.Clear();
        }
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            GameLog.Error($"Could not open {file}");
            return;
        }
        int group = -1;
        while (ini.ReadHeader())
        {
            if (ini.IsHeader("Group"))
            {
                group = -1;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("group_num"))
                    {
                        group = ini.GetValueInt(0);
                    }
                }
                if (group == 1)
                {
                    PreferenceKey key = new PreferenceKey();
                    key.FirstKey.Key = -1;
                    key.FirstKey.Modifiers = KeyModifiers.None;
                    key.CommandId = 0;
                    key.BoundKeys = 1;
                    key.NameIds = (int)IdsSelectMove;
                    key.DescriptionIds = (int)IdsSelectMoveInfo;
                    key.Changeable = false;
                    KeyGroups[1].Add(key);
                }
            }
            if (ini.IsHeader("Key"))
            {
                int commandId = -1;
                while (ini.ReadValue())
                {
                    if (ini.IsValue("id"))
                    {
                        string? name = ini.GetValueString();
                        if (LeadingNumber.Integer(name) != -1)
                        {
                            KeyCommand? command = KeyMap.FindCommand(name);
                            if (command != null)
                            {
                                commandId = command.Id;
                            }
                        }
                        else
                        {
                            commandId = -1;
                        }
                    }
                }
                AddKeyRow(commandId, group);
            }
        }
        ini.Close();
    }

    public void AddKeyRow(int commandId, int group)
    {
        if (group < 0 || group > 3)
        {
            return;
        }
        PreferenceKey key = new PreferenceKey();
        int nameIds = -1;
        int descriptionIds = -1;
        key.Changeable = true;
        if (commandId >= 0)
        {
            if (KeyMap.GetKey(commandId, key.FirstKey))
            {
                key.BoundKeys = KeyMap.GetAltKey(commandId, key.SecondKey) ? 2 : 1;
            }
            else
            {
                key.BoundKeys = 3;
            }
            KeyCommand? command = KeyMap.FindCommand(commandId);
            if (command != null)
            {
                if (command.IdsName != 0)
                {
                    nameIds = command.IdsName;
                    if (commandId == UserCommand.Pause)
                    {
                        key.Changeable = false;
                    }
                }
                if (command.IdsInfo != 0)
                {
                    descriptionIds = command.IdsInfo;
                }
            }
            key.CommandId = commandId;
        }
        else
        {
            key.BoundKeys = 0;
            key.CommandId = 0;
        }
        key.NameIds = nameIds;
        key.DescriptionIds = descriptionIds;
        if (group < 3)
        {
            KeyGroups[group].Add(key);
        }
    }

    public void FillKeyRows(int firstKey)
    {
        List<PreferenceKey> keys = GetShownGroupKeys();
        if ((nuint)(uint)firstKey > (nuint)keys.Count - (nuint)KeyRowCount)
        {
            return;
        }
        string name = "";
        for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
        {
            if ((uint)(firstKey + rowIndex) >= (uint)keys.Count)
            {
                continue;
            }
            PreferenceKey key = keys[firstKey + rowIndex];
            TextControl firstText = KeyTexts[rowIndex]!;
            TextControl secondText = SecondKeyTexts[rowIndex]!;
            CommandTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
            KeyButtons[rowIndex]!.Sides = WireControls.Right | WireControls.Left;
            if (key.Changeable)
            {
                firstText.Color = InterfaceColors.LightBlue;
                secondText.Color = InterfaceColors.LightBlue;
            }
            else
            {
                firstText.Color = InterfaceColors.Gray;
                secondText.Color = InterfaceColors.Gray;
            }
            switch (key.BoundKeys)
            {
                case 1:
                    KeyMap.GetKeyName(key.FirstKey, ref name, 256);
                    firstText.SetText(name);
                    if (key.Changeable)
                    {
                        secondText.SetText("");
                    }
                    else
                    {
                        secondText.SetText(name);
                    }
                    break;
                case 2:
                    KeyMap.GetKeyName(key.FirstKey, ref name, 256);
                    firstText.SetText(name);
                    KeyMap.GetKeyName(key.SecondKey, ref name, 256);
                    secondText.SetText(name);
                    break;
                default:
                    firstText.SetText("");
                    secondText.SetText("");
                    break;
            }
            if (key.NameIds > 0)
            {
                SetTextResource(CommandTexts[rowIndex], (uint)key.NameIds);
            }
            else
            {
                CommandTexts[rowIndex]!.ReplaceText("");
            }
        }
    }

    public void AwaitKey(int row, bool secondKey)
    {
        List<PreferenceKey> keys = GetShownGroupKeys();
        PreferenceKey key = keys[row];
        if (key.BoundKeys == 0 || !key.Changeable)
        {
            return;
        }
        AwaitingKey = true;
        WindowManager.SetCapture(this);
        AwaitedKeyRow.CopyFrom(key);
        SetTextResource(SetKeyTopText, IdsPressNewKeyFor);
        SetTextResource(SetKeyMiddleText, (uint)key.NameIds);
        SetTextResource(SetKeyOverwriteText, IdsClear);
        SetTextResource(SetKeyCancelText, ResourceStrings.IdsCancel);
        HideRows(true);
        SetKeyFrame!.Show();
        SetKeyTopText!.Show();
        SetKeyMiddleText!.Show();
        SetKeyCancelButton!.Show();
        SetKeyCancelText!.Show();
        if (secondKey)
        {
            AwaitingSecondKey = true;
            if (key.BoundKeys == 2)
            {
                SetKeyOverwriteButton!.Show();
                SetKeyOverwriteText!.Show();
            }
        }
        else
        {
            AwaitingSecondKey = false;
            if (key.BoundKeys != 3)
            {
                SetKeyOverwriteButton!.Show();
                SetKeyOverwriteText!.Show();
            }
        }
    }

    public bool ReadOptions(string? file)
    {
        IniFileReader ini = new IniFileReader();
        bool opened = ini.Open(file);
        if (!opened)
        {
            GameLog.Error($"Could not open {file}");
        }

        void ReadSection(List<PreferenceOption> options)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("option"))
                {
                    PreferenceOption option = new PreferenceOption();
                    option.Read(ini, ApplyOptionsWhenRead);
                    options.Add(option);
                }
            }
        }
        while (opened && ini.ReadHeader())
        {
            if (ini.IsHeader("Interface"))
            {
                ReadSection(InterfaceOptions);
            }
            if (ini.IsHeader("Audio"))
            {
                ReadSection(AudioOptions);
            }
            if (ini.IsHeader("Video"))
            {
                ReadSection(VideoOptions);
            }
        }

        foreach (List<PreferenceOption> options in new[] { InterfaceOptions, AudioOptions, VideoOptions })
        {
            while (options.Count <= OptionRowCount)
            {
                options.Add(new PreferenceOption());
            }
        }

        PreferenceOption runInBackground = new PreferenceOption();
        runInBackground.Ids = PerformanceOptions.RunInBackgroundTextId;
        runInBackground.ToolTipIds = PerformanceOptions.RunInBackgroundTipTextId;
        runInBackground.DefaultPercent = 100;
        if (ApplyOptionsWhenRead)
        {
            PerformanceOptions.CallbackClass? option = PerformanceOptions.FindCallback(runInBackground.Ids);
            if (option != null)
            {
                option.SetValue(runInBackground.DefaultPercent * 0.01f);
            }
        }
        VideoOptions.Insert(OptionRowCount, runInBackground);
        if (!opened)
        {
            return false;
        }
        ini.Close();
        if (ApplyOptionsWhenRead)
        {
            PerformanceOptions.ApplyAll();
        }
        return true;
    }

    public void SetOptionsToDefaults(int detailPercent)
    {
        foreach (List<PreferenceOption> options in new[] { InterfaceOptions, AudioOptions, VideoOptions })
        {
            for (int optionIndex = 0; optionIndex < options.Count; optionIndex++)
            {
                PreferenceOption option = options[optionIndex];
                if (option.DefaultPercent == -1)
                {
                    continue;
                }
                if (option.IsSlider)
                {
                    SetSliderOption(option.Ids, option.DefaultPercent, -1);
                }
                else
                {
                    SetCheckOption(option.Ids, option.DefaultPercent, -1);
                }
            }
        }

        SetSliderOption(IdsOptionGraphicsDetail, detailPercent, -1);
        PerformanceOptions.CallbackClass? advanced = PerformanceOptions.FindCallback("advanced_graphics");
        advanced!.SetValue(0.0f);
        advanced.Update();
    }

    public List<PreferenceOption>? PageOptions()
    {
        switch (ShownPage)
        {
            case PageInterface:
                return InterfaceOptions;
            case PageVideo:
                return VideoOptions;
            case PageAudio:
                return AudioOptions;
        }
        return null;
    }

    public int OfferedOptionCount()
    {
        List<PreferenceOption>? options = PageOptions();
        if (options == null)
        {
            return 0;
        }
        int rows = ShownPage == PageVideo ? options.Count : OptionRowCount;
        int count = options.Count;
        return rows < count ? rows : count;
    }

    public void ScrollOptions(int firstOption)
    {
        int offeredCount = OfferedOptionCount();
        int lastFirstOption = offeredCount > OptionRowCount ? offeredCount - OptionRowCount : 0;
        FirstShownOption = global::System.Math.Clamp(firstOption, 0, lastFirstOption);
        OptionsScroll!.SetScrollRange(0, offeredCount > 0 ? offeredCount - 1 : 0);
        OptionsScroll.SetScrollPosition(FirstShownOption);
        if (lastFirstOption > 0)
        {
            OptionsScroll.Show();
        }
        else
        {
            OptionsScroll.Hide();
        }
        if (ShownPage == PageVideo && FirstShownOption > 0)
        {
            OptionStaticBar!.Hide();
        }
        else if (ShownPage == PageVideo)
        {
            OptionStaticBar!.Show();
        }
        LayoutRows(-1);
    }

    public void ReadRowValues()
    {
        if (ApplyOptionsWhenRead)
        {
            return;
        }
        int count = OfferedOptionCount();
        OptionValuesWhenShown = new float[count];
        Array.Fill(OptionValuesWhenShown, -1.0f);
        for (int optionIndex = 0; optionIndex < count; optionIndex++)
        {
            int rowIndex = optionIndex - FirstShownOption;
            PreferenceOption option = GetPageOption(this, rowIndex);
            if (option.NameOnly)
            {
                OptionValuesWhenShown[optionIndex] = -1.0f;
            }
            else if (rowIndex < 0 || rowIndex >= OptionRowCount)
            {
                OptionValuesWhenShown[optionIndex] = GetOptionRowValue(option);
            }
            else if (option.IsSlider)
            {
                WindowControl? slider = option.Ids == IdsOptionResolution ? DisplayModeControls[0] : OptionScrolls[rowIndex];
                OptionValuesWhenShown[optionIndex] = (float)(uint)slider!.GetScrollPosition();
            }
            else
            {
                OptionValuesWhenShown[optionIndex] = OptionToggles[rowIndex]!.State ? 1.0f : 0.0f;
            }
        }
        StopTestSounds();
    }

    public void RestoreRowValues()
    {
        if (ApplyOptionsWhenRead)
        {
            return;
        }
        int count = OptionValuesWhenShown.Length;
        for (int optionIndex = 0; optionIndex < count; optionIndex++)
        {
            int rowIndex = optionIndex - FirstShownOption;
            PreferenceOption option = GetPageOption(this, rowIndex);
            if (option.NameOnly)
            {
                continue;
            }
            if (rowIndex < 0 || rowIndex >= OptionRowCount)
            {
                if (option.Ids != IdsOptionResolution && GetOptionRowValue(option) != OptionValuesWhenShown[optionIndex])
                {
                    if (option.IsSlider)
                    {
                        SetSliderOption(option.Ids, FloatToInt(OptionValuesWhenShown[optionIndex]), -1);
                    }
                    else
                    {
                        SetCheckOption(option.Ids, FloatToInt(OptionValuesWhenShown[optionIndex]), -1);
                    }
                }
                continue;
            }
            if (option.IsSlider)
            {
                if (option.Ids == IdsOptionResolution)
                {
                    if (DisplayWidth != ChosenWidth || DisplayIs32Bit != ChosenIs32Bit)
                    {
                        for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
                        {
                            if (ResolutionAvailable[resolutionIndex] && Resolutions[resolutionIndex].Width == DisplayWidth &&
                                DisplayIs32Bit == (Resolutions[resolutionIndex].BitsPerPixel == 32))
                            {
                                DisplayModeControls[0]!.SetScrollPosition(OfferedIndex[resolutionIndex]);
                                SetSliderOption(IdsOptionResolution, OfferedIndex[resolutionIndex], rowIndex);
                            }
                        }
                    }
                }
                else if ((float)(uint)OptionScrolls[rowIndex]!.GetScrollPosition() != OptionValuesWhenShown[optionIndex])
                {
                    int value = FloatToInt(OptionValuesWhenShown[optionIndex]);
                    OptionScrolls[rowIndex]!.SetScrollPosition(value);
                    SetSliderOption(option.Ids, value, rowIndex);
                }
            }
            else if (OptionToggleTexts[rowIndex]!.Visible)
            {
                bool enabled = OptionValuesWhenShown[optionIndex] >= 0.999;
                OptionToggles[rowIndex]!.SetState(enabled);
                SetCheckOption(option.Ids, enabled ? 0 : 1, rowIndex);
            }
        }
        StopTestSounds();
    }

    public void LayoutRows(int ids)
    {
        if (!ApplyOptionsWhenRead)
        {
            OptionScrolls[0]!.SetSize(0.24f, 0.014f);
            OptionScrolls[0]!.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
            OptionTexts[0]!.SetFont("SubHeader");
            OptionTexts[0]!.SetWidth(0.215f);
        }
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            if (!ApplyOptionsWhenRead)
            {
                OptionToggles[rowIndex]!.Enabled = true;
            }
            PreferenceOption option = GetPageOption(this, rowIndex);

            bool disabled = false;
            if (option.Ids == IdsOptionGamma)
            {
                uint ability = 0;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
                disabled = ability == 0;
            }
            else if (option.Ids == IdsOptionEnvironmentMaps)
            {
                uint ability = 0;
                RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
                disabled = ability == 0;
            }
            else if (option.Ids == IdsOptionDither)
            {
                if (ClientConfig.Current.Display.ColorBpp == 32)
                {
                    disabled = true;
                }
            }
            else if (option.Ids == IdsOptionDifficulty)
            {
                if (!GameMode.IsSinglePlayer())
                {
                    disabled = true;
                }
            }
            if (ids != -1 && ids != option.Ids)
            {
                continue;
            }

            OptionScrolls[rowIndex]!.SetScrollRange(0, 100);
            OptionToggles[rowIndex]!.Hide();
            OptionTitleTexts[rowIndex]!.Hide();
            OptionScrolls[rowIndex]!.Hide();
            OptionSmallTexts[rowIndex]!.Hide();
            OptionScrollTextsLeft[rowIndex]!.Hide();
            OptionScrollTextsRight[rowIndex]!.Hide();
            OptionSmallButtons[rowIndex]!.Hide();
            OptionSmallButtonTexts[rowIndex]!.Hide();
            OptionToggleTexts[rowIndex]!.Hide();
            if (option.Ids == -1)
            {
                OptionTexts[rowIndex]!.Hide();
                continue;
            }
            if (option.NameOnly)
            {
                OptionTexts[rowIndex]!.Hide();
                SetTextResource(OptionTitleTexts[rowIndex], (uint)option.Ids);
                OptionTitleTexts[rowIndex]!.Show();
                continue;
            }
            if (disabled)
            {
                OptionTexts[rowIndex]!.Hide();
                continue;
            }

            if (option.GrayInGame && InGame)
            {
                OptionTexts[rowIndex]!.Color = InterfaceColors.Gray;
                OptionSmallButtonTexts[rowIndex]!.Color = InterfaceColors.Gray;
                OptionSmallButtons[rowIndex]!.HasColor = true;
                OptionSmallButtons[rowIndex]!.Enabled = false;
                OptionToggleTexts[rowIndex]!.Color = InterfaceColors.Gray;
                OptionToggles[rowIndex]!.UseCustomColor = true;
                OptionToggles[rowIndex]!.Enabled = false;
                OptionScrollTextsLeft[rowIndex]!.Color = InterfaceColors.Gray;
                OptionScrollTextsRight[rowIndex]!.Color = InterfaceColors.Gray;
                OptionSmallTexts[rowIndex]!.Color = InterfaceColors.Gray;
                OptionScrolls[rowIndex]!.UseColor = true;
                OptionScrolls[rowIndex]!.Enabled = false;
            }
            else
            {
                OptionTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionSmallButtonTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionSmallButtons[rowIndex]!.HasColor = false;
                OptionSmallButtons[rowIndex]!.Enabled = true;
                OptionToggleTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionToggles[rowIndex]!.UseCustomColor = false;
                OptionToggles[rowIndex]!.Enabled = true;
                OptionScrollTextsLeft[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionScrollTextsRight[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionSmallTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
                OptionScrolls[rowIndex]!.UseColor = false;
                OptionScrolls[rowIndex]!.Enabled = true;
            }
            OptionTexts[rowIndex]!.Show();
            SetTextResource(OptionTexts[rowIndex], (uint)option.Ids);

            PerformanceOptions.CallbackClass? callback = PerformanceOptions.FindCallback(option.Ids);
            if (callback != null)
            {
                float applied = callback.Applied;
                if (option.IsSlider)
                {
                    OptionScrolls[rowIndex]!.SetScrollPosition(DoubleToInt(applied * 100.0f));
                    OptionScrolls[rowIndex]!.Show();
                }
                else
                {
                    bool enabled = applied > 0.999;
                    OptionToggles[rowIndex]!.SetState(!enabled);
                    OptionToggles[rowIndex]!.Show();
                    SetTextResource(OptionToggleTexts[rowIndex], enabled ? IdsEnabled : IdsDisabled);
                    OptionToggleTexts[rowIndex]!.Show();
                }
            }

            switch (option.Ids)
            {
                case IdsOptionGamma:
                    if (callback != null)
                    {
                        string gamma = callback.Applied.ToString("F2", CultureInfo.InvariantCulture);
                        OptionSmallTexts[rowIndex]!.ReplaceText(gamma);
                        OptionSmallTexts[rowIndex]!.Show();
                    }
                    break;
                case IdsOptionResolution:
                    {
                        float rowOffset = -rowIndex * 0.035f;
                        DisplayModeControls[0]!.MoveTo(new Vector(0.0f, rowOffset, 0.0f));
                        DisplayModeControls[1]!.MoveTo(new Vector(0.0f, rowOffset * 2, 0.0f));
                        DisplayModeControls[2]!.MoveTo(new Vector(0.0f, rowOffset * 2, 0.0f));
                        DisplayModeControls[3]!.MoveTo(new Vector(0.0f, rowOffset, 0.0f));
                        DisplayModeControls[0]!.SetScrollRange(0, OfferedCount - 1);
                        DisplayMode mode = ClientConfig.Current.Display;
                        bool found = false;
                        string resolution = "";
                        for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
                        {
                            if (ResolutionAvailable[resolutionIndex])
                            {
                                ref PreferenceResolution candidate = ref Resolutions[resolutionIndex];
                                if (mode.Width == candidate.Width && mode.ColorBpp == candidate.BitsPerPixel)
                                {
                                    DisplayWidth = candidate.Width;
                                    ChosenWidth = candidate.Width;
                                    ChosenIs32Bit = candidate.BitsPerPixel == 32;
                                    FormatResolution(ref resolution, candidate.Width, candidate.Height, false, false);
                                    DisplayModeControls[0]!.SetScrollPosition(OfferedIndex[resolutionIndex]);
                                    found = true;
                                }
                            }
                        }
                        if (!found)
                        {
                            DisplayWidth = mode.Width;
                            ChosenWidth = mode.Width;
                            ChosenIs32Bit = mode.ColorBpp == 32;
                            FormatResolution(ref resolution, mode.Width, mode.Height, false, false);
                            DisplayModeControls[0]!.SetScrollPosition(0);
                        }
                        if (Offers32BitModes)
                        {
                            resolution += ChosenIs32Bit ? " x 32" : " x 16";
                        }
                        DisplayModeControls[3]!.ReplaceText(resolution);
                        DisplayModeControls[0]!.Show();
                        DisplayModeControls[1]!.Show();
                        DisplayModeControls[2]!.Show();
                        DisplayModeControls[3]!.Show();
                    }
                    break;
                case IdsOptionApplyDisplay:
                    OptionSmallButtons[rowIndex]!.Show();
                    OptionSmallButtonTexts[rowIndex]!.Show();
                    SetTextResource(OptionSmallButtonTexts[rowIndex], IdsApply);
                    if (ChosenWidth == DisplayWidth && ChosenIs32Bit == DisplayIs32Bit)
                    {
                        OptionSmallButtonTexts[rowIndex]!.Color = InterfaceColors.Gray;
                        OptionSmallButtons[rowIndex]!.HasColor = true;
                        OptionSmallButtons[rowIndex]!.Enabled = false;
                    }
                    else
                    {
                        OptionSmallButtonTexts[rowIndex]!.Color = InterfaceColors.LightBlue;
                        OptionSmallButtons[rowIndex]!.HasColor = false;
                        OptionSmallButtons[rowIndex]!.Enabled = true;
                    }
                    break;
                case IdsOptionDifficulty:
                    {
                        float scale = callback!.Applied;
                        OptionScrolls[rowIndex]!.SetScrollRange(0, 3);
                        OptionScrolls[rowIndex]!.SetScrollPosition(DoubleToInt(scale * 2));
                        OptionScrolls[rowIndex]!.Show();
                        string name = "";
                        int step = FloatToInt(scale * 2);
                        if (step >= 0 && step < 4)
                        {
                            ResourceStrings.Load(s_difficultyIds[step], ref name, 64);
                        }
                        OptionSmallTexts[rowIndex]!.ReplaceText(name);
                        OptionSmallTexts[rowIndex]!.Show();
                    }
                    break;
                case IdsOptionMaxSounds:
                    if (callback != null)
                    {
                        OptionScrolls[rowIndex]!.SetScrollRange(8, 32);
                        float sounds = (float)PerformanceOptions.GetMaxSubmittedSounds();
                        OptionScrolls[rowIndex]!.SetScrollPosition(DoubleToInt(sounds));
                        OptionScrolls[rowIndex]!.Show();
                        string count = sounds.ToString("F0", CultureInfo.InvariantCulture);
                        OptionSmallTexts[rowIndex]!.ReplaceText(count);
                        OptionSmallTexts[rowIndex]!.Show();
                    }
                    break;
                case IdsOptionGraphicsDetail:
                    OptionScrolls[rowIndex]!.SetSize(0.353f, 0.018f);
                    OptionScrolls[rowIndex]!.MoveTo(new Vector(-0.11f, 0.0f, 0.0f));
                    if (!SpreadingDetail)
                    {
                        float applied = PerformanceOptions.FindCallback("general_graphics")!.Applied;
                        OptionScrolls[rowIndex]!.SetScrollPosition(DoubleToInt(applied * 100.0f));
                    }
                    OptionScrolls[rowIndex]!.Show();
                    OptionTexts[rowIndex]!.SetWidth(0.185f);
                    OptionTexts[rowIndex]!.SetFont("PageHeader");
                    break;
                default:
                    if (callback == null)
                    {
                        OptionTexts[rowIndex]!.Hide();
                        SetTextResource(OptionTexts[rowIndex], (uint)option.Ids);
                        OptionTexts[rowIndex]!.Show();
                    }
                    break;
            }
        }
    }

    public void SetSliderOption(int ids, int value, int row)
    {
        if (ids == IdsOptionGamma)
        {
            uint ability = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        else if (ids == IdsOptionEnvironmentMaps)
        {
            uint ability = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
            if (ability == 0)
            {
                return;
            }
        }

        PerformanceOptions.CallbackClass? option = PerformanceOptions.FindCallback(ids);
        if (option != null && ids != IdsOptionDifficulty)
        {
            float percent = (float)(value * 0.01);
            option.SetValue(percent);
            option.Update();
            if (ids == IdsOptionSoundEffectsVolume)
            {
                option = PerformanceOptions.FindCallback(IdsOptionInterfaceVolume);
                option!.SetValue(percent);
                option.Update();
            }
            else if (ids == IdsOptionMusicVolume)
            {
                option = PerformanceOptions.FindCallback(IdsOptionAmbientVolume);
                option!.SetValue(percent);
                option.Update();
            }
            else if (ids == IdsOptionAsteroids)
            {
                option = PerformanceOptions.FindCallback(IdsOptionNebula);
                option!.SetValue(percent);
                option.Update();
                option = PerformanceOptions.FindCallback(IdsOptionSunEffect);
                option!.SetValue(percent);
                option.Update();
            }
        }

        string text = "";
        switch (ids)
        {
            case IdsOptionDifficulty:
                {
                    float scale = (float)(value * 0.5);
                    if (PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.DifficultyScale) != scale)
                    {
                        option!.SetValue(scale);
                        option.Update();
                        if (ClientMain.Server != null && Player.ClientId != 0)
                        {
                            ClientMain.Server.RequestDifficultyScale(scale, Player.ClientId);
                        }
                    }
                    if (row >= 0)
                    {
                        if (value >= 0 && value < 4)
                        {
                            ResourceStrings.Load(s_difficultyIds[value], ref text, 64);
                        }
                        OptionSmallTexts[row]!.ReplaceText(text);
                    }
                }
                break;
            case IdsOptionSoundEffectsVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSound.EffectsTest);
                }
                break;
            case IdsOptionMusicVolume:
                if (row >= 0)
                {
                    Sound.Source? music = null;
                    if (!Sound.GetMusic(ref music))
                    {
                        InterfaceSound.PlayLooped(InterfaceSound.MusicTest);
                    }
                    else
                    {
                        music!.Release();
                    }
                }
                break;
            case IdsOptionResolution:
                {
                    if (value < 0)
                    {
                        return;
                    }
                    int index = 0;
                    for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
                    {
                        if (OfferedIndex[resolutionIndex] == value)
                        {
                            index = resolutionIndex;
                        }
                    }
                    ref PreferenceResolution mode = ref Resolutions[index];
                    ChosenWidth = mode.Width;
                    if (Offers32BitModes)
                    {
                        ChosenIs32Bit = mode.BitsPerPixel == 32;
                    }
                    FormatResolution(ref text, mode.Width, mode.Height, Offers32BitModes, ChosenIs32Bit);
                    if (row >= 0)
                    {
                        DisplayModeControls[3]!.ReplaceText(text);
                        LayoutRows(IdsOptionApplyDisplay);
                    }
                }
                break;
            case IdsOptionGamma:
                if (row >= 0)
                {
                    text = (value * 0.01f).ToString("F2", CultureInfo.InvariantCulture);
                    OptionSmallTexts[row]!.ReplaceText(text);
                }
                break;
            case IdsOptionVoiceVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSound.VoiceTest);
                }
                break;
            case IdsOptionAmbientVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSound.AmbianceTest);
                }
                break;
            case IdsOptionInterfaceVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSound.InterfaceTest);
                }
                break;
            case IdsOptionMaxSounds:
                if (row >= 0)
                {
                    text = value.ToString(CultureInfo.InvariantCulture);
                    OptionSmallTexts[row]!.ReplaceText(text);
                }
                break;
            case IdsOptionGraphicsDetail:
                {
                    for (int optionIndex = 0; optionIndex < VideoOptions.Count; optionIndex++)
                    {
                        if (VideoOptions[optionIndex].DetailFrom == -1 || VideoOptions[optionIndex].Ids == IdsOptionGraphicsDetail)
                        {
                            continue;
                        }
                        int start = VideoOptions[optionIndex].DetailFrom;
                        int end = VideoOptions[optionIndex].DetailTo;
                        if (VideoOptions[optionIndex].IsSlider)
                        {
                            if (value <= start)
                            {
                                SetSliderOption(VideoOptions[optionIndex].Ids, 0, -1);
                            }
                            else if (value >= end)
                            {
                                SetSliderOption(VideoOptions[optionIndex].Ids, 100, -1);
                            }
                            else
                            {
                                SetSliderOption(VideoOptions[optionIndex].Ids,
                                    DoubleToInt((100.0 / (end - start)) * (float)(value - start)), -1);
                            }
                        }
                        else if (value >= start && value <= end)
                        {
                            SetCheckOption(VideoOptions[optionIndex].Ids, 1, -1);
                        }
                        else
                        {
                            SetCheckOption(VideoOptions[optionIndex].Ids, 0, -1);
                        }
                    }
                    PerformanceOptions.CallbackClass? detail = PerformanceOptions.FindCallback("general_graphics");
                    detail!.SetValue((float)(value * 0.01));
                    detail.Update();
                    if (ApplyOptionsWhenRead)
                    {
                        LayoutRows(IdsOptionGraphicsDetail);
                    }
                    else
                    {
                        SpreadingDetail = true;
                        LayoutRows(-1);
                        SpreadingDetail = false;
                    }
                }
                break;
        }
        UpdateChanged(-1, -1.0f);
    }

    public bool SetResolution(uint width, bool is32Bit)
    {
        DisplayMode mode = ClientConfig.Current.Display.Clone();
        DisplayWidth = mode.Width;
        DisplayIs32Bit = mode.ColorBpp == 32;
        int depth = is32Bit ? 32 : 16;
        mode.Width = 0;
        mode.Height = 0;
        mode.ColorBpp = depth;
        for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
        {
            if (ResolutionAvailable[resolutionIndex] && width == Resolutions[resolutionIndex].Width && depth == Resolutions[resolutionIndex].BitsPerPixel)
            {
                FindDisplayMode(mode, Resolutions[resolutionIndex].Width, Resolutions[resolutionIndex].Height, -1);
                if (!InGame)
                {
                    BaseSupport.RefreshView();
                }
            }
        }
        if (mode.Width > 0 && mode.Height > 0)
        {
            DisplayManager.SetDisplayMode(ClientMain.MainWindow, mode);
            ConfirmSecondsLeft = ConfirmDuration;
            return true;
        }
        return false;
    }

    public void SetCheckOption(int ids, int value, int row)
    {
        if (ids == IdsOptionGamma)
        {
            uint ability = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGamma, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        else if (ids == IdsOptionEnvironmentMaps)
        {
            uint ability = 0;
            RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.TextureCubeMaps, out ability);
            if (ability == 0)
            {
                return;
            }
        }
        value = value > 0.999 ? 1 : 0;
        PerformanceOptions.CallbackClass? option = PerformanceOptions.FindCallback(ids);
        if (option != null)
        {
            option.SetValue((float)value);
            option.Update();
            if (!ApplyOptionsWhenRead && row >= 0)
            {
                SetTextResource(OptionToggleTexts[row], value != 0 ? IdsEnabled : IdsDisabled);
            }
        }

        if (ids == IdsOptionApplyDisplay)
        {
            if (SetResolution(ChosenWidth, ChosenIs32Bit))
            {
                ConfirmingDisplay = true;
                string text = "";
                ResourceStrings.Load(IdsKeepSettings, ref text, 64);
                SetKeyTopText!.SetText(text);
                ResourceStrings.Load(IdsRevertingIn, ref text, 64);
                SetKeyMiddleText!.SetText(text);
                ShowPrompt();
                for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                {
                    OptionTexts[rowIndex]!.SetClickable(false);
                }
            }
            else
            {
                LayoutRows(-1);
            }
        }
        UpdateChanged(ids, (float)value);
    }

    public void UpdateChanged(int ids, float value)
    {
        if (ApplyOptionsWhenRead)
        {
            return;
        }
        bool changed = DisplayWidth != ChosenWidth || DisplayIs32Bit != ChosenIs32Bit;
        int count = OptionValuesWhenShown.Length;
        for (int optionIndex = 0; optionIndex < count && !changed; optionIndex++)
        {
            int rowIndex = optionIndex - FirstShownOption;
            PreferenceOption option = GetPageOption(this, rowIndex);
            if (option.NameOnly)
            {
                continue;
            }
            if (rowIndex < 0 || rowIndex >= OptionRowCount)
            {
                if (option.Ids != IdsOptionResolution && GetOptionRowValue(option) != OptionValuesWhenShown[optionIndex])
                {
                    changed = true;
                }
                continue;
            }
            if (option.IsSlider)
            {
                if (option.Ids == IdsOptionResolution)
                {
                    continue;
                }
                float position = (float)(uint)OptionScrolls[rowIndex]!.GetScrollPosition();
                if (FloatToInt(OptionValuesWhenShown[optionIndex]) != FloatToInt(position))
                {
                    changed = true;
                }
            }
            else
            {
                if (!OptionToggles[rowIndex]!.Visible)
                {
                    continue;
                }
                if (option.Ids == ids)
                {
                    if (OptionValuesWhenShown[optionIndex] == value)
                    {
                        changed = true;
                    }
                }
                else
                {
                    int toggleValue = OptionToggles[rowIndex]!.State ? 1 : 0;
                    if ((float)toggleValue != OptionValuesWhenShown[optionIndex])
                    {
                        changed = true;
                    }
                }
            }
        }
        SetChanged(changed);
    }

    public void SetChanged(bool changed)
    {
        PageChanged = changed;
        CancelText!.Color = changed ? InterfaceColors.LightBlue : InterfaceColors.Gray;
        CancelButton!.HasColor = !changed;
        CancelButton.Enabled = changed;
    }

    public void ShowRowTip(int row)
    {
        if (ShownPage == PageKeys)
        {
            int firstShownKey = KeymapScroll!.GetScrollPosition();
            int descriptionIds = 0;
            if (ShownGroup >= 0 && ShownGroup < 3)
            {
                descriptionIds = KeyGroups[ShownGroup][firstShownKey + row].DescriptionIds;
            }
            if (descriptionIds > 0)
            {
                ShowTip(descriptionIds);
            }
            return;
        }
        if (ShownPage != PageInterface && ShownPage != PageVideo && ShownPage != PageAudio)
        {
            return;
        }
        PreferenceOption option = GetPageOption(this, row);
        if (option.ToolTipIds > 0 && !AwaitingKey && !ConfirmingDisplay)
        {
            ShowTip(option.ToolTipIds);
        }
    }

    public void FindResolutions()
    {
        uint ability = 0;
        DisplayMode mode = ClientConfig.Current.Display.Clone();
        mode.Width = 0;
        mode.Height = 0;
        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability);
        ability >>= 20;
        Offers32BitModes = ability >= 17;
        OfferedCount = 0;
        for (int resolutionIndex = 0; resolutionIndex < 10; resolutionIndex++)
        {
            OfferedIndex[resolutionIndex] = -1;
            ResolutionAvailable[resolutionIndex] = FindDisplayMode(mode, Resolutions[resolutionIndex].Width, Resolutions[resolutionIndex].Height, Resolutions[resolutionIndex].BitsPerPixel);
            if (ResolutionAvailable[resolutionIndex])
            {
                if (!Offers32BitModes && Resolutions[resolutionIndex].BitsPerPixel != 16)
                {
                    ResolutionAvailable[resolutionIndex] = false;
                }
                else
                {
                    OfferedIndex[resolutionIndex] = OfferedCount++;
                }
            }
        }
    }

    public void ShowQuestion(bool show)
    {
        if (SettingUp)
        {
            return;
        }
        QuestionShown = show;
        if (!show)
        {
            HidePrompt(this);
            HideRows(false);
            return;
        }

        if (DisplayWidth != ChosenWidth || DisplayIs32Bit != ChosenIs32Bit)
        {
            if (SetResolution(ChosenWidth, ChosenIs32Bit))
            {
                ConfirmingDisplay = true;
                string text = "";
                ResourceStrings.Load(IdsRevertingIn, ref text, 64);
                SetKeyMiddleText!.SetText(text);
                CreditsMessage!.Hide();
            }
            else
            {
                LayoutRows(IdsOptionResolution);
            }
        }
        string title = "";
        ResourceStrings.Load(IdsKeepSettings, ref title, 64);
        SetKeyTopText!.SetText(title);
        ShowPrompt();
        SetTextResource(SetKeyOverwriteText, ResourceStrings.IdsYes);
        SetTextResource(SetKeyCancelText, ResourceStrings.IdsNo);
    }

    public void Cancel()
    {
        if (ShownPage == PageKeys)
        {
            if (KeyMap.LoadUser(KeyMap.GetUserPath()) == 0)
            {
                KeyMap.LoadUser(KeyMap.GetDefaultPath());
            }
            ReadKeyGroups(s_keysFile);
            FillKeyRows(KeymapScroll!.GetScrollPosition());
        }
        else
        {
            if (ConfirmingDisplay)
            {
                SetResolution(DisplayWidth, DisplayIs32Bit);
                ConfirmingDisplay = false;
                ChosenWidth = DisplayWidth;
                ChosenIs32Bit = DisplayIs32Bit;
                LayoutRows(IdsOptionResolution);
            }
            RestoreRowValues();
        }
        SetChanged(false);
        ShowQuestion(false);
        HideShownPage(this);
        if (!PageChanged)
        {
            PressButton();
        }
    }

    public static void ApplyDefaults()
    {
        NeuroNetPreferences window = new NeuroNetPreferences();
        window.ApplyOptionsWhenRead = true;
        window.ReadOptions(s_optionsFile);

        float detail = GetDefaultDetail();

        PerformanceOptions.CallbackClass? option = PerformanceOptions.FindCallback("default_graphics");
        if (option != null)
        {
            option.SetValue(detail);
            option.Update();
        }
        option = PerformanceOptions.FindCallback("general_graphics");
        if (option != null)
        {
            option.SetValue(detail);
            option.Update();
        }
        option = PerformanceOptions.FindCallback("advanced_graphics");
        if (option != null)
        {
            option.SetValue(0.0f);
            option.Update();
        }

        window.SetOptionsToDefaults(FloatToInt(detail * 100.0f));
        window.Delete();
    }

    public static void WriteCensus(CensusWriter census)
    {
        NeuroNetPreferences window = new NeuroNetPreferences();
        window.ApplyOptionsWhenRead = false;
        bool read = window.ReadOptions(s_optionsFile);
        window.ReadKeyGroups(s_keysFile);

        census.Section("client.preferences");
        census.Flag("option.read", read);
        (string name, List<PreferenceOption> options)[] pages =
        [
            ("interface", window.InterfaceOptions),
            ("audio", window.AudioOptions),
            ("video", window.VideoOptions),
        ];
        foreach ((string name, List<PreferenceOption> options) page in pages)
        {
            for (int optionIndex = 0; optionIndex < page.options.Count; optionIndex++)
            {
                PreferenceOption option = page.options[optionIndex];
                using CensusScope scope = new CensusScope(census, $"option.{page.name}[{(uint)optionIndex}]");
                census.Integer("ids", option.Ids);
                census.Integer("tool_tip", option.ToolTipIds);
                census.Integer("percent", option.DefaultPercent);
                census.Integer("detail_from", option.DetailFrom);
                census.Integer("detail_to", option.DetailTo);
                census.Flag("slider", option.IsSlider);
                census.Flag("grey_in_game", option.GrayInGame);
                census.Flag("single", option.NameOnly);
            }
            using CensusScope countScope = new CensusScope(census, $"option.{page.name}");
            census.Integer("count", page.options.Count);
        }

        for (int group = 0; group < 3; group++)
        {
            using CensusScope scope = new CensusScope(census, $"key_group[{group}]");
            List<PreferenceKey> keys = window.KeyGroups[group];
            for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
            {
                PreferenceKey key = keys[keyIndex];
                using CensusScope row = new CensusScope(census, $"key[{(uint)keyIndex}]");
                census.Integer("first.key", key.FirstKey.Key);
                census.Hex("first.modifiers", (uint)key.FirstKey.Modifiers);
                census.Integer("second.key", key.SecondKey.Key);
                census.Hex("second.modifiers", (uint)key.SecondKey.Modifiers);
                census.Integer("ids", key.NameIds);
                census.Integer("info", key.DescriptionIds);
                census.Integer("id", key.CommandId);
                census.Integer("kind", key.BoundKeys);
                census.Flag("changeable", key.Changeable);
            }
            census.Integer("key.count", keys.Count);
        }
        window.Delete();
    }

    internal const double ConfirmDuration = 10.0;
    internal const double TurnDegreesPerSecond = 360.0;
    internal const double CreditsScrollSpeed = 20.0;
    public const int PageKeys = 0;
    public const int PageInterface = 1;
    public const int PageVideo = 2;
    public const int PageAudio = 3;
    public const int PageCredits = 4;
    public const int ButtonAccept = 5;
    public const int ButtonClose = 6;
    public const int IdsOptionGamma = 1332;
    public const int IdsOptionResolution = 1334;
    public const int IdsOptionSoundEffectsVolume = 1336;
    public const int IdsOptionMusicVolume = 1337;
    public const int IdsOptionAsteroids = 1404;
    public const int IdsOptionNebula = 1405;
    public const int IdsOptionApplyDisplay = 1406;
    public const int IdsOptionDifficulty = 1407;
    public const int IdsOptionVoiceVolume = 1409;
    public const int IdsOptionInterfaceVolume = 1411;
    public const int IdsOptionAmbientVolume = 1412;
    public const int IdsOptionSunEffect = 1482;
    public const int IdsOptionEnvironmentMaps = 1623;
    public const int IdsOptionDither = 1663;
    public const int IdsOptionMaxSounds = 1671;
    public const int IdsOptionGraphicsDetail = 1895;
    internal static readonly string? s_optionsFile = "../Data/interface/optlist.ini";
    internal static readonly string? s_keysFile = "../Data/interface/keylist.ini";
    internal static readonly string? s_perfOptionsFile = "PerfOptions.ini";
    internal const int OptionRowCount = 14;
    internal const int KeyRowCount = 13;
    internal const uint IdsOptions = 0x4F8;
    internal const uint IdsGeneral = 0x52E;
    internal const uint IdsControls = 0x52F;
    internal const uint IdsPerformance = 0x5E2;
    internal const uint IdsAudio = 0x5E3;
    internal const uint IdsCredits = 0x532;
    internal const uint IdsMainMenu = 0x533;
    internal const uint IdsControlOptions = 0x691;
    internal const uint IdsGeneralOptions = 0x68E;
    internal const uint IdsPerformanceOptions = 0x68D;
    internal const uint IdsAudioOptions = 0x68F;
    internal const uint IdsEnabled = 0x65F;
    internal const uint IdsDisabled = 0x67A;
    internal const uint IdsDefault = 0x5E4;
    internal const uint IdsReplay = 0x765;
    internal const uint IdsApply = 0x60B;
    internal static readonly uint[] s_difficultyIds = new uint[] { 0x702, 0x703, 0x704, 0x705 };
    internal const uint IdsShipControls = 0x76E;
    internal const uint IdsUserInterface = 0x76F;
    internal const uint IdsMultiplayer = 0x770;
    internal const uint IdsPrimary = 0x763;
    internal const uint IdsSecondary = 0x764;
    internal const uint IdsKeyAssignmentTip = 0x68C;
    internal const uint IdsSelectMove = 0xC2E;
    internal const uint IdsSelectMoveInfo = 0xCF7;
    internal const uint IdsPressNewKeyFor = 0x5E6;
    internal const uint IdsAlreadyMappedTo = 0x5EB;
    internal const uint IdsContinue = 0x5E8;
    internal const uint IdsClear = 0x698;
    internal const uint IdsKeepSettings = 0x778;
    internal const uint IdsRevertingIn = 0x779;
    internal const uint IdsCreditsFirst = 0x6003F;
    internal const uint IdsCreditsLast = 0x60048;
    internal static readonly uint[] s_resolutionWidths = new uint[] { 800, 1024, 1152, 1280, 1600 };
    internal static readonly uint[] s_resolutionHeights = new uint[] { 600, 768, 864, 960, 1200 };

    internal static void SetTextResource(WindowControl? control, uint ids)
    {
        string text = "";
        ResourceStrings.Load(ids, ref text, 64);
        control!.ReplaceText(text);
    }

    internal static void MakeDiscrete(UIScroll? scroll)
    {
        scroll!.Discrete = true;
        scroll.Page = 1.0f;
    }

    internal static void FormatResolution(ref string text, uint width, uint height, bool showDepth, bool is32Bit)
    {
        text = !showDepth ? $"{width} x {height}" : is32Bit ? $"{width} x {height} x 32" : $"{width} x {height} x 16";
    }

    internal static void ShowTip(int ids)
    {
        using ToolTipInfo tip = new();
        tip.Id = ids;
        tip.TextId = (uint)ids;
        Rollover.ShowTipAt(tip, 0.0f, 0.2f);
    }

    internal static void StopTestSounds()
    {
        InterfaceSound.Stop(InterfaceSound.VoiceTest);
        InterfaceSound.Stop(InterfaceSound.EffectsTest);
        InterfaceSound.Stop(InterfaceSound.MusicTest);
    }

    internal static PreferenceOption GetPageOption(NeuroNetPreferences window, int row)
    {
        List<PreferenceOption>? options = window.PageOptions();
        int index = window.FirstShownOption + row;
        if (options == null || index < 0 || index >= options.Count)
        {
            return new PreferenceOption();
        }
        return options[index].Clone();
    }

    internal static float GetOptionRowValue(PreferenceOption option)
    {
        PerformanceOptions.CallbackClass? callback = PerformanceOptions.FindCallback(option.Ids);
        if (option.NameOnly || callback == null)
        {
            return -1.0f;
        }
        if (option.IsSlider)
        {
            return (float)(uint)FloatToLong(callback.Applied * 100.0f);
        }
        return callback.Applied > 0.999f ? 1.0f : 0.0f;
    }

    internal static int FindInterfaceRow(NeuroNetPreferences window, int ids)
    {
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            if (window.InterfaceOptions[rowIndex].Ids == ids)
            {
                return rowIndex;
            }
        }
        return -1;
    }

    internal static float GetDefaultDetail()
    {
        float deviceDetail = 1.0f;
        uint geometry = 0;
        if (RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry) >= global::Liberty.Graphics.GraphicsResult.Ok && geometry == 0)
        {
            deviceDetail = 0.75f;
            uint ability = 0;
            if (RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability) >= global::Liberty.Graphics.GraphicsResult.Ok &&
                (ability & 0xFFF00000) < 0x01100000)
            {
                deviceDetail = 0.5f;
            }
        }

        float processorDetail = 1.0f;
        int megahertz = Timing.GetMachineSpeed();
        if (megahertz <= 1000)
        {
            processorDetail = geometry != 0 ? 0.75f : 0.6f;
            if (megahertz < 800)
            {
                processorDetail = 0.6f;
                if (megahertz < 700)
                {
                    processorDetail = 0.25f;
                }
            }
        }
        return deviceDetail < processorDetail ? deviceDetail : processorDetail;
    }

    internal static void HidePrompt(NeuroNetPreferences window)
    {
        window.SetKeyTopText!.Hide();
        window.SetKeyMiddleText!.Hide();
        window.SetKeyBottomText!.Hide();
        window.SetKeyOverwriteText!.Hide();
        window.SetKeyCancelText!.Hide();
        window.SetKeyOverwriteButton!.Hide();
        window.SetKeyCancelButton!.Hide();
        window.SetKeyFrame!.Hide();
    }

    internal static void EndKeyWait(NeuroNetPreferences window)
    {
        window.AwaitingKey = false;
        WindowManager.ReleaseCapture(window);
        HidePrompt(window);
        window.HideRows(false);
        for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
        {
            window.KeyButtons[rowIndex]!.Show();
            window.SecondKeyButtons[rowIndex]!.Show();
            window.RowFrames[rowIndex]!.Show();
        }
    }

    internal static void HideCredits(NeuroNetPreferences window)
    {
        window.CreditsMessage!.Hide();
        window.CreditsText!.Color = InterfaceColors.LightBlue;
        SetTextResource(window.DefaultsText, IdsDefault);
        window.DefaultsButton!.Hide();
        window.DefaultsText!.Hide();
        window.ScreenTitle!.Hide();
    }

    internal static void HideShownPage(NeuroNetPreferences window)
    {
        switch (window.ShownPage)
        {
            case PageKeys:
                window.HideKeyMapPage();
                break;
            case PageInterface:
                window.HideInterfacePage();
                break;
            case PageVideo:
                window.HideVideoPage();
                break;
            case PageAudio:
                window.HideAudioPage();
                break;
            case PageCredits:
                HideCredits(window);
                break;
        }
    }

    internal static void ShowChosenPage(NeuroNetPreferences window)
    {
        switch (window.ShownPage)
        {
            case PageKeys:
                window.ShowKeyMapPage();
                break;
            case PageInterface:
                window.ShowInterfacePage();
                break;
            case PageVideo:
                window.ShowVideoPage();
                break;
            case PageAudio:
                window.ShowAudioPage();
                break;
            case PageCredits:
                window.ShowCreditsPage();
                break;
        }
    }

    internal static void Press(NeuroNetPreferences window, int button)
    {
        if (window.ShownPage != button)
        {
            window.PressedButton = button;
            HideShownPage(window);
            if (!window.PageChanged)
            {
                window.PressButton();
            }
        }
    }
}
