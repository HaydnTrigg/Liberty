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
    public List<PreferenceOption> InterfaceOptions = [];
    public List<PreferenceOption> AudioOptions = [];
    public List<PreferenceOption> VideoOptions = [];
    public float[] OptionValuesWhenShown = [];
    public int FirstShownOption;
    public PreferencesButton ShownPage;
    public PreferencesButton PressedButton;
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
    public UserCommand FoundCommand;
    public double ModelTurnDegrees;
    public bool PageChosen;
    public bool TurnedOver;
    public bool SlidingOut;
    public double CreditsScrollPosition;
    public uint DisplayWidth;
    public bool DisplayIs32Bit;
    public double ConfirmSecondsLeft;
    public bool SpreadingDetail;
    public PreferenceResolution[] Resolutions = new PreferenceResolution[ResolutionCount];
    public bool[] ResolutionAvailable = new bool[ResolutionCount];
    public int OfferedCount;
    public int[] OfferedIndex = new int[ResolutionCount];
    public bool Offers32BitModes;

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The preferences window has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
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

        int index;
        for (index = 0; index < ResolutionsPerDepth; index++)
        {
            Resolutions[index].Width = s_resolutionWidths[index];
            Resolutions[index].Height = s_resolutionHeights[index];
            Resolutions[index].BitsPerPixel = 16;
            Resolutions[index + ResolutionsPerDepth].Width = s_resolutionWidths[index];
            Resolutions[index + ResolutionsPerDepth].Height = s_resolutionHeights[index];
            Resolutions[index + ResolutionsPerDepth].BitsPerPixel = 32;
        }
        for (index = 0; index < ResolutionCount; index++)
        {
            ResolutionAvailable[index] = false;
            OfferedIndex[index] = -1;
        }
        OfferedCount = 0;
        FindResolutions();

        ShownGroup = 0;
        WindowManager.NeuroNetDialogOpen = true;
        InGame = RequireSetup<PreferencesSetup>(setup).InGame;
        if (InGame)
        {
            MouseShownBeforePause = NeuroNetPause.Suspend();
        }
        ShownPage = PreferencesButton.Keys;

        ChosenWidth = 0;
        DisplayWidth = 0;
        DisplayIs32Bit = ClientConfig.Current.Display.ColorBpp == 32;
        ChosenIs32Bit = DisplayIs32Bit;
        if (!Offers32BitModes && DisplayIs32Bit)
        {
            DisplayIs32Bit = false;
            ChosenIs32Bit = false;
        }

        ReadOptions(s_optionsFile);
        ReadKeyGroups(s_keysFile);
        FirstShownOption = 0;
        Controls = new ControlSet(this);
        SetChanged(false);
        HideAudioPage();
        HideVideoPage();
        FillKeyRows(0);
        HideKeyMapPage();
        if (!InGame)
        {
            HideCredits(this);
        }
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
        Layer = GeneralDialogs.DialogLayer;
        SettingUp = false;
        if (!base.Setup(parent, setup))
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

        void SlideTabs()
        {
            (Window3D Button, Window3D Text)[] tabs = Controls.SlidingTabs;
            for (int tabIndex = 0; tabIndex < tabs.Length; tabIndex++)
            {
                (Window3D button, Window3D text) = tabs[tabIndex];
                double offsetX = (tabs.Length - tabIndex) * 0.1 + TabSlide;
                if (offsetX > 0.0)
                {
                    button.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                    text.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                }
                else
                {
                    button.MoveTo(new Vector((float)offsetX, 0.0f, 0.0f));
                    text.MoveTo(new Vector((float)offsetX, 0.0f, 0.0f));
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
                Controls.Box.MoveTo(new Vector(0.0f, 0.0f, 0.0f));
                TabSlide = 1.0;
            }
            else
            {
                Controls.Box.MoveTo(new Vector((float)(TabSlide * -1.2), 0.0f, 0.0f));
            }
            if (TabSlide > -0.8 && TabSlide < -0.1)
            {
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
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
                InterfaceSound.Play(InterfaceSoundId.MotionSwish);
            }
            if (TabSlide < -1.0)
            {
                foreach ((Window3D button, Window3D text) in Controls.SlidingTabs)
                {
                    button.Hide();
                    text.Hide();
                }
                Closed = true;
                WindowManager.NeuroNetDialogOpen = false;
                return;
            }
            Controls.Box.MoveTo(new Vector((float)(TabSlide * -1.2), 0.0f, 0.0f));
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
                EngineHost.Engine.SetOrientation(Controls.Box.Object.GetInstance(), orientation);
                EngineHost.Engine.UpdateInstance(Controls.Box.Object.GetInstance(), 0);
            }
        }
        else
        {
            ShowChosenPage(this);
            PageChosen = false;
        }

        if (ShownPage == PreferencesButton.Credits && !PageChosen)
        {
            CreditsScrollPosition += delta * CreditsScrollSpeed;
            Controls.CreditsMessage.SetScroll(0, DoubleToInt(CreditsScrollPosition));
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
            Controls.SetKeyBottomText.ReplaceText(text);
        }
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (window.Visible)
            {
                if (window.AsControl() == Controls.SetKeyFrame)
                {
                    NeuroNet.FlushControls();
                }
                window.Draw();
            }
        }
    }

    public void HideRows(bool hide)
    {
        if (ShownPage == PreferencesButton.Keys)
        {
            for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
            {
                if (hide)
                {
                    Controls.KeyButtons[rowIndex].Hide();
                    Controls.SecondKeyButtons[rowIndex].Hide();
                    Controls.KeyTexts[rowIndex].SetClickable(false);
                    Controls.SecondKeyTexts[rowIndex].SetClickable(false);
                    Controls.CommandTexts[rowIndex].Hide();
                    Controls.KeyTexts[rowIndex].Hide();
                    Controls.SecondKeyTexts[rowIndex].Hide();
                    Controls.RowFrames[rowIndex].Hide();
                }
                else
                {
                    Controls.KeyButtons[rowIndex].Show();
                    Controls.SecondKeyButtons[rowIndex].Show();
                    Controls.CommandTexts[rowIndex].Show();
                    Controls.KeyTexts[rowIndex].Show();
                    Controls.SecondKeyTexts[rowIndex].Show();
                    Controls.RowFrames[rowIndex].Show();
                    Controls.KeyTexts[rowIndex].SetClickable(true);
                    Controls.SecondKeyTexts[rowIndex].SetClickable(true);
                }
            }
            if (!hide)
            {
                Controls.KeymapScroll.Show();
                Controls.RowFrames[OptionRowCount - 1].Show();
                return;
            }
            Controls.KeymapScroll.Hide();
            Controls.RowFrames[OptionRowCount - 1].Hide();
        }
        else if (ShownPage == PreferencesButton.Interface || ShownPage == PreferencesButton.Audio || ShownPage == PreferencesButton.Video)
        {
            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
            {
                if (hide)
                {
                    Controls.OptionToggles[rowIndex].Hide();
                    Controls.OptionScrolls[rowIndex].Hide();
                    Controls.OptionSmallButtons[rowIndex].Hide();
                    Controls.OptionSmallButtonTexts[rowIndex].Hide();
                    Controls.OptionTexts[rowIndex].SetClickable(false);
                }
                else
                {
                    Controls.OptionTexts[rowIndex].SetClickable(true);
                }
            }
            if (!hide)
            {
                ScrollOptions(FirstShownOption);
                return;
            }
            Controls.OptionsScroll.Hide();
        }
        if (hide)
        {
            Controls.CreditsMessage.Hide();
        }
    }

    public void ShowPrompt()
    {
        SetTextResource(Controls.SetKeyOverwriteText, IdsContinue);
        SetTextResource(Controls.SetKeyCancelText, ResourceStrings.IdsCancel);
        Controls.SetKeyFrame.Show();
        HideRows(true);
        Controls.SetKeyOverwriteButton.Show();
        Controls.SetKeyCancelButton.Show();
        Controls.SetKeyOverwriteText.Show();
        Controls.SetKeyCancelText.Show();
        Controls.SetKeyTopText.Show();
        if (ConfirmingDisplay || AwaitingKey)
        {
            Controls.SetKeyMiddleText.Show();
            Controls.SetKeyBottomText.Show();
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.TextMouseOver || message == ControlNotification.MouseOver)
        {
            if (ShownPage != PreferencesButton.Keys)
            {
                if (ShownPage == PreferencesButton.Interface && (sender == Controls.DisplayModeCycle || sender == Controls.DisplayModeText))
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
                        if (sender == Controls.OptionTexts[rowIndex] || sender == Controls.OptionToggles[rowIndex] ||
                            sender == Controls.OptionToggleTexts[rowIndex] || sender == Controls.OptionScrolls[rowIndex] ||
                            sender == Controls.OptionSmallTexts[rowIndex] || sender == Controls.OptionSmallButtons[rowIndex] ||
                            sender == Controls.OptionSmallButtonTexts[rowIndex])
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
                    if (sender == Controls.KeyTexts[rowIndex] || sender == Controls.SecondKeyTexts[rowIndex])
                    {
                        Rollover.ShowAt(IdsKeyAssignmentTip, 0.0f, 0.2f);
                    }
                    else if (sender == Controls.CommandTexts[rowIndex])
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
                if (sender == Controls.SetKeyOverwriteButton)
                {
                    if (ShownPage == PreferencesButton.Keys)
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
                if (sender == Controls.SetKeyCancelButton)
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
                if (sender == Controls.SetKeyOverwriteButton)
                {
                    ConfirmingDisplay = false;
                    HidePrompt(this);
                    HideRows(false);
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        Controls.OptionTexts[rowIndex].SetClickable(true);
                    }
                    DisplayWidth = ChosenWidth;
                    DisplayIs32Bit = ChosenIs32Bit;
                    LayoutRows(IdsOptionResolution);
                    UpdateChanged(StringId.Invalid, -1.0f);
                    return true;
                }
                if (sender == Controls.SetKeyCancelButton)
                {
                    SetResolution(DisplayWidth, DisplayIs32Bit);
                    ConfirmingDisplay = false;
                    HidePrompt(this);
                    HideRows(false);
                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                    {
                        Controls.OptionTexts[rowIndex].SetClickable(true);
                    }
                    ChosenWidth = DisplayWidth;
                    ChosenIs32Bit = DisplayIs32Bit;
                    LayoutRows(IdsOptionResolution);
                    UpdateChanged(StringId.Invalid, -1.0f);
                    return true;
                }
            }
        }
        else if (AwaitingKey)
        {
            if (message == ControlNotification.Clicked)
            {
                if (sender == Controls.SetKeyOverwriteButton)
                {
                    KeyBinding replacedKey = AwaitingSecondKey ? AwaitedKeyRow.SecondKey : AwaitedKeyRow.FirstKey;
                    if (KeyFound)
                    {
                        List<PreferenceKey> others = GetGroupKeys(FoundGroup);
                        PreferenceKey other = others[FoundRow];
                        KeyBinding taken = FoundSecondKey ? other.SecondKey : other.FirstKey;
                        KeyMap.SetKey(AwaitedKeyRow.CommandId, taken.Key, taken.Modifiers, replacedKey.Key, replacedKey.Modifiers);
                        KeyMap.SetKey(FoundCommand, 0, default, taken.Key, taken.Modifiers);
                        EndKeyWait(this);
                        SetChanged(true);
                        ReadKeyGroups(s_keysFile);
                        FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
                        KeyFound = false;
                        return true;
                    }
                    KeyMap.SetKey(AwaitedKeyRow.CommandId, 0, default, replacedKey.Key, replacedKey.Modifiers);
                    SetChanged(true);
                    ReadKeyGroups(s_keysFile);
                    FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
                    EndKeyWait(this);
                    return true;
                }
                if (sender == Controls.SetKeyCancelButton)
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
                        case PreferencesButton.Keys:
                            {
                                for (int groupIndex = 0; groupIndex < KeyGroupCount; groupIndex++)
                                {
                                    if (sender == Controls.GroupButtons[groupIndex])
                                    {
                                        ChooseKeyGroup(groupIndex);
                                    }
                                }
                                string? userPath = KeyMap.GetUserPath();
                                string? defaultPath = KeyMap.GetDefaultPath();
                                if (sender == Controls.DefaultsButton)
                                {
                                    KeyMap.LoadUser(defaultPath);
                                    SetChanged(true);
                                    ReadKeyGroups(s_keysFile);
                                    FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
                                }
                                else if (sender == Controls.CancelButton)
                                {
                                    if (KeyMap.LoadUser(userPath) == 0)
                                    {
                                        KeyMap.LoadUser(defaultPath);
                                    }
                                    SetChanged(false);
                                    ReadKeyGroups(s_keysFile);
                                    FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
                                }
                                else
                                {
                                    for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
                                    {
                                        if (sender == Controls.KeyButtons[rowIndex])
                                        {
                                            AwaitKey(Controls.KeymapScroll.GetScrollPosition() + rowIndex, false);
                                        }
                                        else if (sender == Controls.SecondKeyButtons[rowIndex])
                                        {
                                            AwaitKey(Controls.KeymapScroll.GetScrollPosition() + rowIndex, true);
                                        }
                                    }
                                }
                            }
                            break;
                        case PreferencesButton.Interface:
                        case PreferencesButton.Audio:
                        case PreferencesButton.Video:
                            {
                                List<PreferenceOption> options = ShownPage == PreferencesButton.Interface ? InterfaceOptions :
                                    ShownPage == PreferencesButton.Audio ? AudioOptions : VideoOptions;
                                if (sender == Controls.CancelButton)
                                {
                                    RestoreRowValues();
                                    SetChanged(false);
                                }
                                else if (sender == Controls.DefaultsButton)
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
                                    PerformanceOptions.CallbackClass detail = PerformanceOptions.RequireCallback("default_graphics");
                                    SetSliderOption(IdsOptionGraphicsDetail, FloatToInt(detail.Applied * 100.0f), -1);
                                    if (ShownPage == PreferencesButton.Interface)
                                    {
                                        uint geometry = 0;
                                        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.DeviceGeometry, out geometry);
                                        uint ability = 0;
                                        RenderHost.Pipeline.QueryAbility(global::Liberty.Graphics.DeviceAbility.VertexShaderVersion, out ability);
                                        ability >>= 20;
                                        LayoutRows(StringId.Invalid);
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
                                        for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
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
                                            Controls.DisplayModeCycle.SetScrollRange(0, OfferedCount - 1);
                                            Controls.DisplayModeCycle.SetScrollPosition(position);
                                            SetSliderOption(IdsOptionResolution, position, row);
                                        }
                                    }
                                    else
                                    {
                                        LayoutRows(StringId.Invalid);
                                    }
                                    UpdateChanged(StringId.Invalid, -1.0f);
                                }
                                else
                                {
                                    for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                                    {
                                        if (sender == Controls.OptionToggles[rowIndex])
                                        {
                                            SetCheckOption(GetPageOption(this, rowIndex).Ids, Controls.OptionToggles[rowIndex].State ? 1 : 0, rowIndex);
                                        }
                                        else if (ShownPage == PreferencesButton.Interface && sender == Controls.OptionSmallButtons[rowIndex])
                                        {
                                            SetCheckOption(GetPageOption(this, rowIndex).Ids, 0, rowIndex);
                                        }
                                    }
                                }
                            }
                            break;
                        case PreferencesButton.Credits:
                            if (sender == Controls.DefaultsButton)
                            {
                                CreditsScrollPosition = 0.0;
                            }
                            break;
                    }

                    if (sender == Controls.KeymapButton)
                    {
                        Press(this, PreferencesButton.Keys);
                    }
                    else if (sender == Controls.InterfaceButton)
                    {
                        Press(this, PreferencesButton.Interface);
                    }
                    else if (sender == Controls.AudioButton)
                    {
                        Press(this, PreferencesButton.Audio);
                    }
                    else if (sender == Controls.VideoButton)
                    {
                        Press(this, PreferencesButton.Video);
                    }
                    else if (sender == Controls.CreditsButton)
                    {
                        Press(this, PreferencesButton.Credits);
                    }
                    if (sender == Controls.CloseButton || sender == Controls.MainMenuButton)
                    {
                        Press(this, PreferencesButton.Accept);
                    }
                    break;

                case ControlNotification.ReleasedOutside:
                    if (ShownPage == PreferencesButton.Audio)
                    {
                        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                        {
                            if (sender == Controls.OptionScrolls[rowIndex])
                            {
                                StringId ids = GetPageOption(this, rowIndex).Ids;
                                if (ids == IdsOptionVoiceVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSoundId.VoiceTest);
                                }
                                if (ids == IdsOptionSoundEffectsVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSoundId.EffectsTest);
                                }
                                if (ids == IdsOptionMusicVolume)
                                {
                                    InterfaceSound.Stop(InterfaceSoundId.MusicTest);
                                }
                            }
                        }
                    }
                    break;

                case ControlNotification.ScrollChanged:
                    if (sender == Controls.OptionsScroll)
                    {
                        if (value != FirstShownOption)
                        {
                            ScrollOptions(value);
                        }
                        break;
                    }
                    switch (ShownPage)
                    {
                        case PreferencesButton.Keys:
                            if (sender == Controls.KeymapScroll)
                            {
                                FillKeyRows(value);
                            }
                            break;
                        case PreferencesButton.Interface:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == Controls.OptionScrolls[rowIndex])
                                {
                                    SetSliderOption(GetPageOption(this, rowIndex).Ids, value, rowIndex);
                                }
                            }
                            if (sender == Controls.DisplayModeCycle)
                            {
                                SetSliderOption(IdsOptionResolution, value, FindInterfaceRow(this, IdsOptionResolution));
                            }
                            break;
                        case PreferencesButton.Audio:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == Controls.OptionScrolls[rowIndex])
                                {
                                    SetSliderOption(GetPageOption(this, rowIndex).Ids, value, rowIndex);
                                }
                            }
                            break;
                        case PreferencesButton.Video:
                            for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                            {
                                if (sender == Controls.OptionScrolls[rowIndex])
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
            FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
            EndKeyWait(this);
            return true;
        }

        for (int keyRowIndex = 0; keyRowIndex < KeyRowCount; keyRowIndex++)
        {
            Controls.KeyButtons[keyRowIndex].Hide();
            Controls.SecondKeyButtons[keyRowIndex].Hide();
            Controls.RowFrames[keyRowIndex].Hide();
        }
        string name = "";
        PreferenceKey other = GetGroupKeys(FoundGroup)[FoundRow];
        KeyMap.GetKeyName(FoundSecondKey ? other.SecondKey : other.FirstKey, ref name, 256);
        Controls.SetKeyTopText.SetText(name);
        SetTextResource(Controls.SetKeyMiddleText, IdsAlreadyMappedTo);
        SetTextResource(Controls.SetKeyBottomText, other.NameIds);
        SetTextResource(Controls.SetKeyOverwriteText, IdsContinue);
        ShowPrompt();
        return true;
    }

    public override bool HandleCommand(WindowCommand message, WindowControl? sender, int value)
    {
        return false;
    }

    public override bool OnMouseButton(WindowEvent @event)
    {
        if (AwaitingKey)
        {
            if (@event.Key == KeyMap.KeyButton0)
            {
                return true;
            }
            if (@event.Type != WindowEventType.Pressed || TakeKey(@event.Key, default))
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
                if (held == new KeyModifiers(Alt: true))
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
            KeyModifiers modifiers = default;
            if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Shift) & global::Liberty.Platform.Keyboard.KeyDownState) != 0)
            {
                modifiers.Shift = true;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Control) & global::Liberty.Platform.Keyboard.KeyDownState) != 0)
            {
                modifiers.Control = true;
            }
            else if ((global::Liberty.Platform.Keyboard.GetKeyState(VirtualKeys.Menu) & global::Liberty.Platform.Keyboard.KeyDownState) != 0)
            {
                modifiers.Alt = true;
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
        Press(this, PreferencesButton.Close);
        StopTestSounds();
        return true;
    }

    public List<PreferenceKey> GetGroupKeys(int group)
    {
        if (group >= 0 && group < KeyGroupCount)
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
        Controls.KeymapScroll.SetScrollPosition(0);
        Controls.KeymapScroll.SetScrollRange(0, count - 1);
        for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
        {
            if (rowIndex < count)
            {
                Controls.KeyButtons[rowIndex].Enabled = true;
                Controls.SecondKeyButtons[rowIndex].Enabled = true;
                Controls.CommandTexts[rowIndex].Show();
                Controls.KeyTexts[rowIndex].Show();
                Controls.SecondKeyTexts[rowIndex].Show();
            }
            else
            {
                Controls.KeyButtons[rowIndex].Enabled = false;
                Controls.SecondKeyButtons[rowIndex].Enabled = false;
                Controls.CommandTexts[rowIndex].Hide();
                Controls.KeyTexts[rowIndex].Hide();
                Controls.SecondKeyTexts[rowIndex].Hide();
            }
        }
        FillKeyRows(0);
        if (count <= KeyRowCount)
        {
            Controls.KeymapScroll.Hide();
        }
        else
        {
            Controls.KeymapScroll.Show();
        }
        for (int groupIndex = 0; groupIndex < KeyGroupCount; groupIndex++)
        {
            if (groupIndex != index)
            {
                Controls.GroupTexts[groupIndex].Color = InterfaceColors.LightBlue;
            }
        }
        Controls.GroupTexts[index].Color = InterfaceColors.Yellow;
    }

    public void ShowKeyMapPage()
    {
        if (ShownPage == PreferencesButton.Keys && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PreferencesButton.Keys;
            PageChosen = true;
            Controls.TabTexts[(int)PreferencesButton.Keys].Color = InterfaceColors.Yellow;
            return;
        }
        ChooseKeyGroup(0);
        int index;
        for (index = 0; index < KeyRowCount; index++)
        {
            Controls.CommandTexts[index].Show();
            Controls.KeyTexts[index].Show();
            Controls.KeyButtons[index].Show();
            Controls.SecondKeyTexts[index].Show();
            Controls.SecondKeyButtons[index].Show();
        }
        for (index = 0; index < OptionRowCount; index++)
        {
            Controls.RowFrames[index].Show();
        }
        for (index = 0; index < KeyGroupCount; index++)
        {
            Controls.GroupTexts[index].Show();
            Controls.GroupButtons[index].Show();
        }
        Controls.KeymapPrimaryHeading.Show();
        Controls.KeymapSecondaryHeading.Show();
        Controls.CancelButton.Show();
        Controls.CancelText.Show();
        Controls.DefaultsButton.Show();
        Controls.DefaultsText.Show();
        Controls.ScreenTitle.Show();
        SetTextResource(Controls.ScreenTitle, IdsControlOptions);
        HideRows(false);
        Controls.CreditsMessage.Hide();
    }

    public void ShowInterfacePage()
    {
        if (ShownPage == PreferencesButton.Interface && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PreferencesButton.Interface;
            PageChosen = true;
            Controls.TabTexts[(int)PreferencesButton.Interface].Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        Controls.CancelButton.Show();
        Controls.CancelText.Show();
        Controls.DefaultsButton.Show();
        Controls.DefaultsText.Show();
        Controls.ScreenTitle.Show();
        SetTextResource(Controls.ScreenTitle, IdsGeneralOptions);
        HideRows(false);
        FindResolutions();
    }

    public void ShowVideoPage()
    {
        if (ShownPage == PreferencesButton.Video && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PreferencesButton.Video;
            PageChosen = true;
            Controls.TabTexts[(int)PreferencesButton.Video].Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        Controls.CancelButton.Show();
        Controls.CancelText.Show();
        Controls.DefaultsButton.Show();
        Controls.DefaultsText.Show();
        Controls.ScreenTitle.Show();
        Controls.OptionStaticBar.Show();
        SetTextResource(Controls.ScreenTitle, IdsPerformanceOptions);
        HideRows(false);
    }

    public void ShowAudioPage()
    {
        if (ShownPage == PreferencesButton.Audio && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PreferencesButton.Audio;
            PageChosen = true;
            Controls.TabTexts[(int)PreferencesButton.Audio].Color = InterfaceColors.Yellow;
            return;
        }
        ScrollOptions(0);
        ReadRowValues();
        SetChanged(false);
        Controls.CancelButton.Show();
        Controls.CancelText.Show();
        Controls.DefaultsButton.Show();
        Controls.DefaultsText.Show();
        Controls.ScreenTitle.Show();
        SetTextResource(Controls.ScreenTitle, IdsAudioOptions);
        HideRows(false);
    }

    public void ShowCreditsPage()
    {
        if (ShownPage == PreferencesButton.Credits && !PageChosen)
        {
            return;
        }
        if (!PageChosen)
        {
            ShownPage = PreferencesButton.Credits;
            PageChosen = true;
            Controls.CreditsText.Color = InterfaceColors.Yellow;
            return;
        }
        SetTextResource(Controls.DefaultsText, IdsReplay);
        CreditsScrollPosition = 0.0;
        Controls.CreditsMessage.Show();
        Controls.DefaultsButton.Show();
        Controls.DefaultsText.Show();
        Controls.ScreenTitle.Show();
        SetTextResource(Controls.ScreenTitle, IdsCredits);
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
            Controls.CommandTexts[index].Hide();
            Controls.KeyTexts[index].Hide();
            Controls.SecondKeyTexts[index].Hide();
            Controls.KeyButtons[index].Hide();
            Controls.SecondKeyButtons[index].Hide();
        }
        for (index = 0; index < OptionRowCount; index++)
        {
            Controls.RowFrames[index].Hide();
        }
        for (index = 0; index < KeyGroupCount; index++)
        {
            Controls.GroupTexts[index].Hide();
            Controls.GroupButtons[index].Hide();
        }
        Controls.KeymapPrimaryHeading.Hide();
        Controls.KeymapSecondaryHeading.Hide();
        Controls.KeymapScroll.Hide();
        Controls.CancelButton.Hide();
        Controls.CancelText.Hide();
        Controls.DefaultsButton.Hide();
        Controls.DefaultsText.Hide();
        Controls.ScreenTitle.Hide();
        Controls.TabTexts[(int)PreferencesButton.Keys].Color = InterfaceColors.LightBlue;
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
            Controls.OptionTitleTexts[rowIndex].Hide();
            Controls.OptionTexts[rowIndex].Hide();
            Controls.OptionToggles[rowIndex].Hide();
            Controls.OptionScrolls[rowIndex].Hide();
            Controls.OptionSmallTexts[rowIndex].Hide();
            Controls.OptionScrollTextsLeft[rowIndex].Hide();
            Controls.OptionScrollTextsRight[rowIndex].Hide();
            Controls.OptionSmallButtons[rowIndex].Hide();
            Controls.OptionSmallButtonTexts[rowIndex].Hide();
            Controls.OptionToggleTexts[rowIndex].Hide();
            Controls.OptionToggles[rowIndex].Enabled = true;
        }
        Controls.DisplayModeCycle.Hide();
        Controls.DisplayModeBox.Hide();
        Controls.DisplayModeCycleBox.Hide();
        Controls.DisplayModeText.Hide();
        Controls.OptionsScroll.Hide();
        Controls.ScreenTitle.Hide();
        Controls.CancelButton.Hide();
        Controls.CancelText.Hide();
        Controls.DefaultsButton.Hide();
        Controls.DefaultsText.Hide();
        Controls.TabTexts[(int)PreferencesButton.Interface].Color = InterfaceColors.LightBlue;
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
            Controls.OptionTitleTexts[rowIndex].Hide();
            Controls.OptionTexts[rowIndex].Hide();
            Controls.OptionToggles[rowIndex].Hide();
            Controls.OptionScrolls[rowIndex].Hide();
            Controls.OptionSmallTexts[rowIndex].Hide();
            Controls.OptionScrollTextsLeft[rowIndex].Hide();
            Controls.OptionScrollTextsRight[rowIndex].Hide();
            Controls.OptionSmallButtons[rowIndex].Hide();
            Controls.OptionSmallButtonTexts[rowIndex].Hide();
            Controls.OptionToggleTexts[rowIndex].Hide();
        }
        Controls.OptionsScroll.Hide();
        Controls.ScreenTitle.Hide();
        Controls.CancelButton.Hide();
        Controls.CancelText.Hide();
        Controls.DefaultsButton.Hide();
        Controls.DefaultsText.Hide();
        Controls.OptionStaticBar.Hide();
        Controls.TabTexts[(int)PreferencesButton.Video].Color = InterfaceColors.LightBlue;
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
            Controls.OptionTitleTexts[rowIndex].Hide();
            Controls.OptionTexts[rowIndex].Hide();
            Controls.OptionToggles[rowIndex].Hide();
            Controls.OptionScrolls[rowIndex].Hide();
            Controls.OptionSmallTexts[rowIndex].Hide();
            Controls.OptionScrollTextsLeft[rowIndex].Hide();
            Controls.OptionScrollTextsRight[rowIndex].Hide();
            Controls.OptionSmallButtons[rowIndex].Hide();
            Controls.OptionSmallButtonTexts[rowIndex].Hide();
            Controls.OptionToggleTexts[rowIndex].Hide();
        }
        Controls.OptionsScroll.Hide();
        Controls.ScreenTitle.Hide();
        Controls.CancelButton.Hide();
        Controls.CancelText.Hide();
        Controls.DefaultsButton.Hide();
        Controls.DefaultsText.Hide();
        Controls.TabTexts[(int)PreferencesButton.Audio].Color = InterfaceColors.LightBlue;
    }

    public bool TabCenter(int tab, ref global::Liberty.Platform.Interop.Point center)
    {
        ButtonControl[] buttons = [Controls.KeymapButton, Controls.InterfaceButton, Controls.VideoButton, Controls.AudioButton];
        if (tab < 0 || tab >= buttons.Length)
        {
            return false;
        }
        return MouseRay.WorldToPixel(buttons[tab].MouseAreaTransform().Translation, ref center);
    }

    public void PressButton()
    {
        if (PressedButton != PreferencesButton.Accept && PressedButton != PreferencesButton.Close)
        {
            InterfaceSound.PlayOrRestart(InterfaceSoundId.WindowOpen);
            InterfaceSound.PlayOrRestart(InterfaceSoundId.NavMapExpand);
        }
        switch (PressedButton)
        {
            case PreferencesButton.Keys:
                ShowKeyMapPage();
                return;
            case PreferencesButton.Interface:
                ShowInterfacePage();
                return;
            case PreferencesButton.Video:
                ShowVideoPage();
                return;
            case PreferencesButton.Audio:
                ShowAudioPage();
                return;
            case PreferencesButton.Credits:
                ShowCreditsPage();
                return;
            case PreferencesButton.Accept:
                if (!InGame)
                {
                    SlidingOut = true;
                    TabSlide = 0.0;
                    Controls.KeymapButton.Enabled = false;
                    Controls.InterfaceButton.Enabled = false;
                    Controls.VideoButton.Enabled = false;
                    Controls.AudioButton.Enabled = false;
                    Controls.MainMenuButton.Enabled = false;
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
            case PreferencesButton.Close:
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

    public bool FindDisplayMode(DisplayMode mode, uint width, uint height, int bitsPerPixel)
    {
        mode.Width = 0;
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
            uint formatBits = PixelFormatDescription.Of(displayMode.PixelFormat).BitsPerPixel;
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

    public void ReadKeyGroups(string file)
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
                    key.FirstKey.Modifiers = default;
                    key.CommandId = UserCommand.None;
                    key.BoundKeys = BoundKeys.FirstKeyOnly;
                    key.NameIds = IdsSelectMove;
                    key.DescriptionIds = IdsSelectMoveInfo;
                    key.Changeable = false;
                    KeyGroups[1].Add(key);
                }
            }
            if (ini.IsHeader("Key"))
            {
                UserCommand commandId = UserCommand.Blank;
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
                            commandId = UserCommand.Blank;
                        }
                    }
                }
                AddKeyRow(commandId, group);
            }
        }
        ini.Close();
    }

    public void AddKeyRow(UserCommand commandId, int group)
    {
        if (group < 0 || group > 3)
        {
            return;
        }
        PreferenceKey key = new PreferenceKey();
        StringId nameIds = StringId.Invalid;
        StringId descriptionIds = StringId.Invalid;
        key.Changeable = true;
        if (commandId >= 0)
        {
            if (KeyMap.GetKey(commandId, key.FirstKey))
            {
                key.BoundKeys = KeyMap.GetAltKey(commandId, key.SecondKey) ? BoundKeys.Both : BoundKeys.FirstKeyOnly;
            }
            else
            {
                key.BoundKeys = BoundKeys.None;
            }
            KeyCommand? command = KeyMap.FindCommand(commandId);
            if (command != null)
            {
                if (command.IdsName != StringId.None)
                {
                    nameIds = command.IdsName;
                    if (commandId == UserCommand.Pause)
                    {
                        key.Changeable = false;
                    }
                }
                if (command.IdsInfo != StringId.None)
                {
                    descriptionIds = command.IdsInfo;
                }
            }
            key.CommandId = commandId;
        }
        else
        {
            key.BoundKeys = BoundKeys.NoCommand;
            key.CommandId = UserCommand.None;
        }
        key.NameIds = nameIds;
        key.DescriptionIds = descriptionIds;
        if (group < KeyGroupCount)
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
            TextControl firstText = Controls.KeyTexts[rowIndex];
            TextControl secondText = Controls.SecondKeyTexts[rowIndex];
            Controls.CommandTexts[rowIndex].Color = InterfaceColors.LightBlue;
            Controls.KeyButtons[rowIndex].Sides = FrameSides.LeftAndRight;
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
                case BoundKeys.FirstKeyOnly:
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
                case BoundKeys.Both:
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
            if (key.NameIds is not (StringId.None or StringId.Invalid))
            {
                SetTextResource(Controls.CommandTexts[rowIndex], key.NameIds);
            }
            else
            {
                Controls.CommandTexts[rowIndex].ReplaceText("");
            }
        }
    }

    public void AwaitKey(int row, bool secondKey)
    {
        List<PreferenceKey> keys = GetShownGroupKeys();
        PreferenceKey key = keys[row];
        if (key.BoundKeys == BoundKeys.NoCommand || !key.Changeable)
        {
            return;
        }
        AwaitingKey = true;
        WindowManager.SetCapture(this);
        AwaitedKeyRow.CopyFrom(key);
        SetTextResource(Controls.SetKeyTopText, IdsPressNewKeyFor);
        SetTextResource(Controls.SetKeyMiddleText, key.NameIds);
        SetTextResource(Controls.SetKeyOverwriteText, IdsClear);
        SetTextResource(Controls.SetKeyCancelText, ResourceStrings.IdsCancel);
        HideRows(true);
        Controls.SetKeyFrame.Show();
        Controls.SetKeyTopText.Show();
        Controls.SetKeyMiddleText.Show();
        Controls.SetKeyCancelButton.Show();
        Controls.SetKeyCancelText.Show();
        if (secondKey)
        {
            AwaitingSecondKey = true;
            if (key.BoundKeys == BoundKeys.Both)
            {
                Controls.SetKeyOverwriteButton.Show();
                Controls.SetKeyOverwriteText.Show();
            }
        }
        else
        {
            AwaitingSecondKey = false;
            if (key.BoundKeys != BoundKeys.None)
            {
                Controls.SetKeyOverwriteButton.Show();
                Controls.SetKeyOverwriteText.Show();
            }
        }
    }

    public bool ReadOptions(string file)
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
        PerformanceOptions.CallbackClass advanced = PerformanceOptions.RequireCallback("advanced_graphics");
        advanced.SetValue(0.0f);
        advanced.Update();
    }

    public List<PreferenceOption>? PageOptions()
    {
        switch (ShownPage)
        {
            case PreferencesButton.Interface:
                return InterfaceOptions;
            case PreferencesButton.Video:
                return VideoOptions;
            case PreferencesButton.Audio:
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
        int rows = ShownPage == PreferencesButton.Video ? options.Count : OptionRowCount;
        int count = options.Count;
        return rows < count ? rows : count;
    }

    public void ScrollOptions(int firstOption)
    {
        int offeredCount = OfferedOptionCount();
        int lastFirstOption = offeredCount > OptionRowCount ? offeredCount - OptionRowCount : 0;
        FirstShownOption = global::System.Math.Clamp(firstOption, 0, lastFirstOption);
        Controls.OptionsScroll.SetScrollRange(0, offeredCount > 0 ? offeredCount - 1 : 0);
        Controls.OptionsScroll.SetScrollPosition(FirstShownOption);
        if (lastFirstOption > 0)
        {
            Controls.OptionsScroll.Show();
        }
        else
        {
            Controls.OptionsScroll.Hide();
        }
        if (ShownPage == PreferencesButton.Video && FirstShownOption > 0)
        {
            Controls.OptionStaticBar.Hide();
        }
        else if (ShownPage == PreferencesButton.Video)
        {
            Controls.OptionStaticBar.Show();
        }
        LayoutRows(StringId.Invalid);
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
                WindowControl slider = option.Ids == IdsOptionResolution ? Controls.DisplayModeCycle : Controls.OptionScrolls[rowIndex];
                OptionValuesWhenShown[optionIndex] = (float)(uint)slider.GetScrollPosition();
            }
            else
            {
                OptionValuesWhenShown[optionIndex] = Controls.OptionToggles[rowIndex].State ? 1.0f : 0.0f;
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
                        for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
                        {
                            if (ResolutionAvailable[resolutionIndex] && Resolutions[resolutionIndex].Width == DisplayWidth &&
                                DisplayIs32Bit == (Resolutions[resolutionIndex].BitsPerPixel == 32))
                            {
                                Controls.DisplayModeCycle.SetScrollPosition(OfferedIndex[resolutionIndex]);
                                SetSliderOption(IdsOptionResolution, OfferedIndex[resolutionIndex], rowIndex);
                            }
                        }
                    }
                }
                else if ((float)(uint)Controls.OptionScrolls[rowIndex].GetScrollPosition() != OptionValuesWhenShown[optionIndex])
                {
                    int value = FloatToInt(OptionValuesWhenShown[optionIndex]);
                    Controls.OptionScrolls[rowIndex].SetScrollPosition(value);
                    SetSliderOption(option.Ids, value, rowIndex);
                }
            }
            else if (Controls.OptionToggleTexts[rowIndex].Visible)
            {
                bool enabled = OptionValuesWhenShown[optionIndex] >= 0.999;
                Controls.OptionToggles[rowIndex].SetState(enabled);
                SetCheckOption(option.Ids, enabled ? 0 : 1, rowIndex);
            }
        }
        StopTestSounds();
    }

    public void LayoutRows(StringId ids)
    {
        if (!ApplyOptionsWhenRead)
        {
            Controls.OptionScrolls[0].SetSize(0.24f, 0.014f);
            Controls.OptionScrolls[0].MoveTo(new Vector(0.0f, 0.0f, 0.0f));
            Controls.OptionTexts[0].SetFont("SubHeader");
            Controls.OptionTexts[0].SetWidth(0.215f);
        }
        for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
        {
            if (!ApplyOptionsWhenRead)
            {
                Controls.OptionToggles[rowIndex].Enabled = true;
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
            if (ids != StringId.Invalid && ids != option.Ids)
            {
                continue;
            }

            Controls.OptionScrolls[rowIndex].SetScrollRange(0, 100);
            Controls.OptionToggles[rowIndex].Hide();
            Controls.OptionTitleTexts[rowIndex].Hide();
            Controls.OptionScrolls[rowIndex].Hide();
            Controls.OptionSmallTexts[rowIndex].Hide();
            Controls.OptionScrollTextsLeft[rowIndex].Hide();
            Controls.OptionScrollTextsRight[rowIndex].Hide();
            Controls.OptionSmallButtons[rowIndex].Hide();
            Controls.OptionSmallButtonTexts[rowIndex].Hide();
            Controls.OptionToggleTexts[rowIndex].Hide();
            if (option.Ids == StringId.Invalid)
            {
                Controls.OptionTexts[rowIndex].Hide();
                continue;
            }
            if (option.NameOnly)
            {
                Controls.OptionTexts[rowIndex].Hide();
                SetTextResource(Controls.OptionTitleTexts[rowIndex], option.Ids);
                Controls.OptionTitleTexts[rowIndex].Show();
                continue;
            }
            if (disabled)
            {
                Controls.OptionTexts[rowIndex].Hide();
                continue;
            }

            if (option.GrayInGame && InGame)
            {
                Controls.OptionTexts[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionSmallButtonTexts[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionSmallButtons[rowIndex].HasColor = true;
                Controls.OptionSmallButtons[rowIndex].Enabled = false;
                Controls.OptionToggleTexts[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionToggles[rowIndex].UseCustomColor = true;
                Controls.OptionToggles[rowIndex].Enabled = false;
                Controls.OptionScrollTextsLeft[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionScrollTextsRight[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionSmallTexts[rowIndex].Color = InterfaceColors.Gray;
                Controls.OptionScrolls[rowIndex].UseColor = true;
                Controls.OptionScrolls[rowIndex].Enabled = false;
            }
            else
            {
                Controls.OptionTexts[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionSmallButtonTexts[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionSmallButtons[rowIndex].HasColor = false;
                Controls.OptionSmallButtons[rowIndex].Enabled = true;
                Controls.OptionToggleTexts[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionToggles[rowIndex].UseCustomColor = false;
                Controls.OptionToggles[rowIndex].Enabled = true;
                Controls.OptionScrollTextsLeft[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionScrollTextsRight[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionSmallTexts[rowIndex].Color = InterfaceColors.LightBlue;
                Controls.OptionScrolls[rowIndex].UseColor = false;
                Controls.OptionScrolls[rowIndex].Enabled = true;
            }
            Controls.OptionTexts[rowIndex].Show();
            SetTextResource(Controls.OptionTexts[rowIndex], option.Ids);

            PerformanceOptions.CallbackClass? callback = PerformanceOptions.FindCallback(option.Ids);
            if (callback != null)
            {
                float applied = callback.Applied;
                if (option.IsSlider)
                {
                    Controls.OptionScrolls[rowIndex].SetScrollPosition(DoubleToInt(applied * 100.0f));
                    Controls.OptionScrolls[rowIndex].Show();
                }
                else
                {
                    bool enabled = applied > 0.999;
                    Controls.OptionToggles[rowIndex].SetState(!enabled);
                    Controls.OptionToggles[rowIndex].Show();
                    SetTextResource(Controls.OptionToggleTexts[rowIndex], enabled ? IdsEnabled : IdsDisabled);
                    Controls.OptionToggleTexts[rowIndex].Show();
                }
            }

            switch (option.Ids)
            {
                case IdsOptionGamma:
                    if (callback != null)
                    {
                        string gamma = callback.Applied.ToString("F2", CultureInfo.InvariantCulture);
                        Controls.OptionSmallTexts[rowIndex].ReplaceText(gamma);
                        Controls.OptionSmallTexts[rowIndex].Show();
                    }
                    break;
                case IdsOptionResolution:
                    {
                        float rowOffset = -rowIndex * 0.035f;
                        Controls.DisplayModeCycle.MoveTo(new Vector(0.0f, rowOffset, 0.0f));
                        Controls.DisplayModeBox.MoveTo(new Vector(0.0f, rowOffset * 2, 0.0f));
                        Controls.DisplayModeCycleBox.MoveTo(new Vector(0.0f, rowOffset * 2, 0.0f));
                        Controls.DisplayModeText.MoveTo(new Vector(0.0f, rowOffset, 0.0f));
                        Controls.DisplayModeCycle.SetScrollRange(0, OfferedCount - 1);
                        DisplayMode mode = ClientConfig.Current.Display;
                        bool found = false;
                        string resolution = "";
                        for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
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
                                    Controls.DisplayModeCycle.SetScrollPosition(OfferedIndex[resolutionIndex]);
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
                            Controls.DisplayModeCycle.SetScrollPosition(0);
                        }
                        if (Offers32BitModes)
                        {
                            resolution += ChosenIs32Bit ? " x 32" : " x 16";
                        }
                        Controls.DisplayModeText.ReplaceText(resolution);
                        Controls.DisplayModeCycle.Show();
                        Controls.DisplayModeBox.Show();
                        Controls.DisplayModeCycleBox.Show();
                        Controls.DisplayModeText.Show();
                    }
                    break;
                case IdsOptionApplyDisplay:
                    Controls.OptionSmallButtons[rowIndex].Show();
                    Controls.OptionSmallButtonTexts[rowIndex].Show();
                    SetTextResource(Controls.OptionSmallButtonTexts[rowIndex], IdsApply);
                    if (ChosenWidth == DisplayWidth && ChosenIs32Bit == DisplayIs32Bit)
                    {
                        Controls.OptionSmallButtonTexts[rowIndex].Color = InterfaceColors.Gray;
                        Controls.OptionSmallButtons[rowIndex].HasColor = true;
                        Controls.OptionSmallButtons[rowIndex].Enabled = false;
                    }
                    else
                    {
                        Controls.OptionSmallButtonTexts[rowIndex].Color = InterfaceColors.LightBlue;
                        Controls.OptionSmallButtons[rowIndex].HasColor = false;
                        Controls.OptionSmallButtons[rowIndex].Enabled = true;
                    }
                    break;
                case IdsOptionDifficulty:
                    {
                        float scale = PerformanceOptions.RequireCallback(option.Ids).Applied;
                        Controls.OptionScrolls[rowIndex].SetScrollRange(0, 3);
                        Controls.OptionScrolls[rowIndex].SetScrollPosition(DoubleToInt(scale * 2));
                        Controls.OptionScrolls[rowIndex].Show();
                        string name = "";
                        int step = FloatToInt(scale * 2);
                        if (step >= 0 && step < 4)
                        {
                            ResourceStrings.Load(s_difficultyIds[step], ref name, 64);
                        }
                        Controls.OptionSmallTexts[rowIndex].ReplaceText(name);
                        Controls.OptionSmallTexts[rowIndex].Show();
                    }
                    break;
                case IdsOptionMaxSounds:
                    if (callback != null)
                    {
                        Controls.OptionScrolls[rowIndex].SetScrollRange(8, 32);
                        float sounds = (float)PerformanceOptions.GetMaxSubmittedSounds();
                        Controls.OptionScrolls[rowIndex].SetScrollPosition(DoubleToInt(sounds));
                        Controls.OptionScrolls[rowIndex].Show();
                        string count = sounds.ToString("F0", CultureInfo.InvariantCulture);
                        Controls.OptionSmallTexts[rowIndex].ReplaceText(count);
                        Controls.OptionSmallTexts[rowIndex].Show();
                    }
                    break;
                case IdsOptionGraphicsDetail:
                    Controls.OptionScrolls[rowIndex].SetSize(0.353f, 0.018f);
                    Controls.OptionScrolls[rowIndex].MoveTo(new Vector(-0.11f, 0.0f, 0.0f));
                    if (!SpreadingDetail)
                    {
                        float applied = PerformanceOptions.RequireCallback("general_graphics").Applied;
                        Controls.OptionScrolls[rowIndex].SetScrollPosition(DoubleToInt(applied * 100.0f));
                    }
                    Controls.OptionScrolls[rowIndex].Show();
                    Controls.OptionTexts[rowIndex].SetWidth(0.185f);
                    Controls.OptionTexts[rowIndex].SetFont("PageHeader");
                    break;
                default:
                    if (callback == null)
                    {
                        Controls.OptionTexts[rowIndex].Hide();
                        SetTextResource(Controls.OptionTexts[rowIndex], option.Ids);
                        Controls.OptionTexts[rowIndex].Show();
                    }
                    break;
            }
        }
    }

    public void SetSliderOption(StringId ids, int value, int row)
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
                option = PerformanceOptions.RequireCallback(IdsOptionInterfaceVolume);
                option.SetValue(percent);
                option.Update();
            }
            else if (ids == IdsOptionMusicVolume)
            {
                option = PerformanceOptions.RequireCallback(IdsOptionAmbientVolume);
                option.SetValue(percent);
                option.Update();
            }
            else if (ids == IdsOptionAsteroids)
            {
                option = PerformanceOptions.RequireCallback(IdsOptionNebula);
                option.SetValue(percent);
                option.Update();
                option = PerformanceOptions.RequireCallback(IdsOptionSunEffect);
                option.SetValue(percent);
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
                        PerformanceOptions.CallbackClass difficulty = PerformanceOptions.RequireCallback(ids);
                        difficulty.SetValue(scale);
                        difficulty.Update();
                        if (ClientMain.HasServer && Player.ClientId != ClientId.None)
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
                        Controls.OptionSmallTexts[row].ReplaceText(text);
                    }
                }
                break;
            case IdsOptionSoundEffectsVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSoundId.EffectsTest);
                }
                break;
            case IdsOptionMusicVolume:
                if (row >= 0)
                {
                    Sound.Source? music = null;
                    if (!Sound.GetMusic(ref music))
                    {
                        InterfaceSound.PlayLooped(InterfaceSoundId.MusicTest);
                    }
                    else
                    {
                        music.Release();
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
                    for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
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
                        Controls.DisplayModeText.ReplaceText(text);
                        LayoutRows(IdsOptionApplyDisplay);
                    }
                }
                break;
            case IdsOptionGamma:
                if (row >= 0)
                {
                    text = (value * 0.01f).ToString("F2", CultureInfo.InvariantCulture);
                    Controls.OptionSmallTexts[row].ReplaceText(text);
                }
                break;
            case IdsOptionVoiceVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSoundId.VoiceTest);
                }
                break;
            case IdsOptionAmbientVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSoundId.AmbianceTest);
                }
                break;
            case IdsOptionInterfaceVolume:
                if (row >= 0)
                {
                    InterfaceSound.PlayLooped(InterfaceSoundId.InterfaceTest);
                }
                break;
            case IdsOptionMaxSounds:
                if (row >= 0)
                {
                    text = value.ToString(CultureInfo.InvariantCulture);
                    Controls.OptionSmallTexts[row].ReplaceText(text);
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
                    PerformanceOptions.CallbackClass detail = PerformanceOptions.RequireCallback("general_graphics");
                    detail.SetValue((float)(value * 0.01));
                    detail.Update();
                    if (ApplyOptionsWhenRead)
                    {
                        LayoutRows(IdsOptionGraphicsDetail);
                    }
                    else
                    {
                        SpreadingDetail = true;
                        LayoutRows(StringId.Invalid);
                        SpreadingDetail = false;
                    }
                }
                break;
        }
        UpdateChanged(StringId.Invalid, -1.0f);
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
        for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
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

    public void SetCheckOption(StringId ids, int value, int row)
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
                SetTextResource(Controls.OptionToggleTexts[row], value != 0 ? IdsEnabled : IdsDisabled);
            }
        }

        if (ids == IdsOptionApplyDisplay)
        {
            if (SetResolution(ChosenWidth, ChosenIs32Bit))
            {
                ConfirmingDisplay = true;
                string text = "";
                ResourceStrings.Load(IdsKeepSettings, ref text, 64);
                Controls.SetKeyTopText.SetText(text);
                ResourceStrings.Load(IdsRevertingIn, ref text, 64);
                Controls.SetKeyMiddleText.SetText(text);
                ShowPrompt();
                for (int rowIndex = 0; rowIndex < OptionRowCount; rowIndex++)
                {
                    Controls.OptionTexts[rowIndex].SetClickable(false);
                }
            }
            else
            {
                LayoutRows(StringId.Invalid);
            }
        }
        UpdateChanged(ids, (float)value);
    }

    public void UpdateChanged(StringId ids, float value)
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
                float position = (float)(uint)Controls.OptionScrolls[rowIndex].GetScrollPosition();
                if (FloatToInt(OptionValuesWhenShown[optionIndex]) != FloatToInt(position))
                {
                    changed = true;
                }
            }
            else
            {
                if (!Controls.OptionToggles[rowIndex].Visible)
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
                    int toggleValue = Controls.OptionToggles[rowIndex].State ? 1 : 0;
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
        Controls.CancelText.Color = changed ? InterfaceColors.LightBlue : InterfaceColors.Gray;
        Controls.CancelButton.HasColor = !changed;
        Controls.CancelButton.Enabled = changed;
    }

    public void ShowRowTip(int row)
    {
        if (ShownPage == PreferencesButton.Keys)
        {
            int firstShownKey = Controls.KeymapScroll.GetScrollPosition();
            StringId descriptionIds = StringId.None;
            if (ShownGroup >= 0 && ShownGroup < KeyGroupCount)
            {
                descriptionIds = KeyGroups[ShownGroup][firstShownKey + row].DescriptionIds;
            }
            if (descriptionIds is not (StringId.None or StringId.Invalid))
            {
                ShowTip(descriptionIds);
            }
            return;
        }
        if (ShownPage != PreferencesButton.Interface && ShownPage != PreferencesButton.Video && ShownPage != PreferencesButton.Audio)
        {
            return;
        }
        PreferenceOption option = GetPageOption(this, row);
        if (option.ToolTipIds is not (StringId.None or StringId.Invalid) && !AwaitingKey && !ConfirmingDisplay)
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
        for (int resolutionIndex = 0; resolutionIndex < ResolutionCount; resolutionIndex++)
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
                Controls.SetKeyMiddleText.SetText(text);
                Controls.CreditsMessage.Hide();
            }
            else
            {
                LayoutRows(IdsOptionResolution);
            }
        }
        string title = "";
        ResourceStrings.Load(IdsKeepSettings, ref title, 64);
        Controls.SetKeyTopText.SetText(title);
        ShowPrompt();
        SetTextResource(Controls.SetKeyOverwriteText, ResourceStrings.IdsYes);
        SetTextResource(Controls.SetKeyCancelText, ResourceStrings.IdsNo);
    }

    public void Cancel()
    {
        if (ShownPage == PreferencesButton.Keys)
        {
            if (KeyMap.LoadUser(KeyMap.GetUserPath()) == 0)
            {
                KeyMap.LoadUser(KeyMap.GetDefaultPath());
            }
            ReadKeyGroups(s_keysFile);
            FillKeyRows(Controls.KeymapScroll.GetScrollPosition());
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

        for (int group = 0; group < KeyGroupCount; group++)
        {
            using CensusScope scope = new CensusScope(census, $"key_group[{group}]");
            List<PreferenceKey> keys = window.KeyGroups[group];
            for (int keyIndex = 0; keyIndex < keys.Count; keyIndex++)
            {
                PreferenceKey key = keys[keyIndex];
                using CensusScope row = new CensusScope(census, $"key[{(uint)keyIndex}]");
                census.Integer("first.key", key.FirstKey.Key);
                census.Hex("first.modifiers", key.FirstKey.Modifiers.CensusValue);
                census.Integer("second.key", key.SecondKey.Key);
                census.Hex("second.modifiers", key.SecondKey.Modifiers.CensusValue);
                census.Integer("ids", key.NameIds);
                census.Integer("info", key.DescriptionIds);
                census.Integer("id", (int)key.CommandId);
                census.Integer("kind", (int)key.BoundKeys);
                census.Flag("changeable", key.Changeable);
            }
            census.Integer("key.count", keys.Count);
        }
        window.Delete();
    }

    internal const double ConfirmDuration = 10.0;
    internal const double TurnDegreesPerSecond = 360.0;
    internal const double CreditsScrollSpeed = 20.0;
    public const StringId IdsOptionGamma = (StringId)1332;
    public const StringId IdsOptionResolution = (StringId)1334;
    public const StringId IdsOptionSoundEffectsVolume = (StringId)1336;
    public const StringId IdsOptionMusicVolume = (StringId)1337;
    public const StringId IdsOptionAsteroids = (StringId)1404;
    public const StringId IdsOptionNebula = (StringId)1405;
    public const StringId IdsOptionApplyDisplay = (StringId)1406;
    public const StringId IdsOptionDifficulty = (StringId)1407;
    public const StringId IdsOptionVoiceVolume = (StringId)1409;
    public const StringId IdsOptionInterfaceVolume = (StringId)1411;
    public const StringId IdsOptionAmbientVolume = (StringId)1412;
    public const StringId IdsOptionSunEffect = (StringId)1482;
    public const StringId IdsOptionEnvironmentMaps = (StringId)1623;
    public const StringId IdsOptionDither = (StringId)1663;
    public const StringId IdsOptionMaxSounds = (StringId)1671;
    public const StringId IdsOptionGraphicsDetail = (StringId)1895;
    internal static readonly string s_optionsFile = "../Data/interface/optlist.ini";
    internal static readonly string s_keysFile = "../Data/interface/keylist.ini";
    internal static readonly string s_perfOptionsFile = "PerfOptions.ini";
    internal const int OptionRowCount = 14;
    internal const int KeyRowCount = 13;
    internal const StringId IdsOptions = (StringId)0x4F8;
    internal const StringId IdsGeneral = (StringId)0x52E;
    internal const StringId IdsControls = (StringId)0x52F;
    internal const StringId IdsPerformance = (StringId)0x5E2;
    internal const StringId IdsAudio = (StringId)0x5E3;
    internal const StringId IdsCredits = (StringId)0x532;
    internal const StringId IdsMainMenu = (StringId)0x533;
    internal const StringId IdsControlOptions = (StringId)0x691;
    internal const StringId IdsGeneralOptions = (StringId)0x68E;
    internal const StringId IdsPerformanceOptions = (StringId)0x68D;
    internal const StringId IdsAudioOptions = (StringId)0x68F;
    internal const StringId IdsEnabled = (StringId)0x65F;
    internal const StringId IdsDisabled = (StringId)0x67A;
    internal const StringId IdsDefault = (StringId)0x5E4;
    internal const StringId IdsReplay = (StringId)0x765;
    internal const StringId IdsApply = (StringId)0x60B;
    internal static readonly StringId[] s_difficultyIds = [(StringId)0x702, (StringId)0x703, (StringId)0x704, (StringId)0x705];
    internal const StringId IdsShipControls = (StringId)0x76E;
    internal const StringId IdsUserInterface = (StringId)0x76F;
    internal const StringId IdsMultiplayer = (StringId)0x770;
    internal const StringId IdsPrimary = (StringId)0x763;
    internal const StringId IdsSecondary = (StringId)0x764;
    internal const StringId IdsKeyAssignmentTip = (StringId)0x68C;
    internal const StringId IdsSelectMove = (StringId)0xC2E;
    internal const StringId IdsSelectMoveInfo = (StringId)0xCF7;
    internal const StringId IdsPressNewKeyFor = (StringId)0x5E6;
    internal const StringId IdsAlreadyMappedTo = (StringId)0x5EB;
    internal const StringId IdsContinue = (StringId)0x5E8;
    internal const StringId IdsClear = (StringId)0x698;
    internal const StringId IdsKeepSettings = (StringId)0x778;
    internal const StringId IdsRevertingIn = (StringId)0x779;
    internal const StringId IdsCreditsFirst = (StringId)0x6003F;
    internal const StringId IdsCreditsLast = (StringId)0x60048;
    internal static readonly uint[] s_resolutionWidths = new uint[] { 800, 1024, 1152, 1280, 1600 };
    internal static readonly uint[] s_resolutionHeights = new uint[] { 600, 768, 864, 960, 1200 };

    internal static void SetTextResource(WindowControl control, StringId ids)
    {
        string text = "";
        ResourceStrings.Load(ids, ref text, 64);
        control.ReplaceText(text);
    }

    internal static void MakeDiscrete(UIScroll scroll)
    {
        scroll.Discrete = true;
        scroll.Page = 1.0f;
    }

    internal static void FormatResolution(ref string text, uint width, uint height, bool showDepth, bool is32Bit)
    {
        text = !showDepth ? $"{width} x {height}" : is32Bit ? $"{width} x {height} x 32" : $"{width} x {height} x 16";
    }

    internal static void ShowTip(StringId ids)
    {
        using ToolTipInfo tip = new();
        tip.Id = (int)ids;
        tip.TextId = ids;
        Rollover.ShowTipAt(tip, 0.0f, 0.2f);
    }

    internal static void StopTestSounds()
    {
        InterfaceSound.Stop(InterfaceSoundId.VoiceTest);
        InterfaceSound.Stop(InterfaceSoundId.EffectsTest);
        InterfaceSound.Stop(InterfaceSoundId.MusicTest);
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

    internal static int FindInterfaceRow(NeuroNetPreferences window, StringId ids)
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
        window.Controls.SetKeyTopText.Hide();
        window.Controls.SetKeyMiddleText.Hide();
        window.Controls.SetKeyBottomText.Hide();
        window.Controls.SetKeyOverwriteText.Hide();
        window.Controls.SetKeyCancelText.Hide();
        window.Controls.SetKeyOverwriteButton.Hide();
        window.Controls.SetKeyCancelButton.Hide();
        window.Controls.SetKeyFrame.Hide();
    }

    internal static void EndKeyWait(NeuroNetPreferences window)
    {
        window.AwaitingKey = false;
        WindowManager.ReleaseCapture(window);
        HidePrompt(window);
        window.HideRows(false);
        for (int rowIndex = 0; rowIndex < KeyRowCount; rowIndex++)
        {
            window.Controls.KeyButtons[rowIndex].Show();
            window.Controls.SecondKeyButtons[rowIndex].Show();
            window.Controls.RowFrames[rowIndex].Show();
        }
    }

    internal static void HideCredits(NeuroNetPreferences window)
    {
        window.Controls.CreditsMessage.Hide();
        window.Controls.CreditsText.Color = InterfaceColors.LightBlue;
        SetTextResource(window.Controls.DefaultsText, IdsDefault);
        window.Controls.DefaultsButton.Hide();
        window.Controls.DefaultsText.Hide();
        window.Controls.ScreenTitle.Hide();
    }

    internal static void HideShownPage(NeuroNetPreferences window)
    {
        switch (window.ShownPage)
        {
            case PreferencesButton.Keys:
                window.HideKeyMapPage();
                break;
            case PreferencesButton.Interface:
                window.HideInterfacePage();
                break;
            case PreferencesButton.Video:
                window.HideVideoPage();
                break;
            case PreferencesButton.Audio:
                window.HideAudioPage();
                break;
            case PreferencesButton.Credits:
                HideCredits(window);
                break;
        }
    }

    internal static void ShowChosenPage(NeuroNetPreferences window)
    {
        switch (window.ShownPage)
        {
            case PreferencesButton.Keys:
                window.ShowKeyMapPage();
                break;
            case PreferencesButton.Interface:
                window.ShowInterfacePage();
                break;
            case PreferencesButton.Video:
                window.ShowVideoPage();
                break;
            case PreferencesButton.Audio:
                window.ShowAudioPage();
                break;
            case PreferencesButton.Credits:
                window.ShowCreditsPage();
                break;
        }
    }

    internal static void Press(NeuroNetPreferences window, PreferencesButton button)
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

    internal const int ResolutionCount = 10;
    internal const int ResolutionsPerDepth = 5;
    internal const int KeyGroupCount = 3;
    internal const int TabTextCount = 4;

    private sealed class ControlSet
    {
        public StaticControl Box { get => field ?? throw new InvalidOperationException("The window in the game has no options box."); }
        public readonly TextControl ScreenTitle;
        public readonly Window3D? CloseButton;
        public readonly ButtonControl KeymapButton;
        public readonly ButtonControl InterfaceButton;
        public readonly ButtonControl VideoButton;
        public readonly ButtonControl AudioButton;
        public readonly Window3D? CreditsButton;
        public readonly ButtonControl MainMenuButton;
        public readonly TextControl[] TabTexts = new TextControl[TabTextCount];
        private readonly TextControl? _creditsText;
        public TextControl CreditsText => _creditsText ?? throw new InvalidOperationException("The window in the game has no credits tab.");
        public readonly TextControl MainMenuText;
        public readonly TextControl[] CommandTexts = new TextControl[KeyRowCount];
        public readonly TextControl[] KeyTexts = new TextControl[KeyRowCount];
        public readonly TextControl[] SecondKeyTexts = new TextControl[KeyRowCount];
        public readonly WireStaticControl[] RowFrames = new WireStaticControl[OptionRowCount];
        public readonly WireButtonControl[] KeyButtons = new WireButtonControl[KeyRowCount];
        public readonly WireButtonControl[] SecondKeyButtons = new WireButtonControl[KeyRowCount];
        public readonly UIScroll KeymapScroll;
        public readonly Window3D KeymapPrimaryHeading;
        public readonly Window3D KeymapSecondaryHeading;
        public readonly WireButtonControl[] GroupButtons = new WireButtonControl[KeyGroupCount];
        public readonly TextControl[] GroupTexts = new TextControl[KeyGroupCount];
        public readonly Window3D SetKeyFrame;
        public readonly TextControl SetKeyTopText;
        public readonly TextControl SetKeyMiddleText;
        public readonly TextControl SetKeyBottomText;
        public readonly WireButtonControl SetKeyOverwriteButton;
        public readonly WireButtonControl SetKeyCancelButton;
        public readonly WindowControl SetKeyOverwriteText;
        public readonly WindowControl SetKeyCancelText;
        public readonly UICycle DisplayModeCycle;
        public readonly WireStaticControl DisplayModeBox;
        public readonly WireStaticControl DisplayModeCycleBox;
        public readonly TextControl DisplayModeText;
        public readonly TextControl[] OptionTitleTexts = new TextControl[OptionRowCount];
        public readonly TextControl[] OptionTexts = new TextControl[OptionRowCount];
        public readonly ToggleButtonControl[] OptionToggles = new ToggleButtonControl[OptionRowCount];
        public readonly TextControl[] OptionToggleTexts = new TextControl[OptionRowCount];
        public readonly UIScroll[] OptionScrolls = new UIScroll[OptionRowCount];
        public readonly TextControl[] OptionScrollTextsLeft = new TextControl[OptionRowCount];
        public readonly TextControl[] OptionScrollTextsRight = new TextControl[OptionRowCount];
        public readonly TextControl[] OptionSmallTexts = new TextControl[OptionRowCount];
        public readonly WireButtonControl[] OptionSmallButtons = new WireButtonControl[OptionRowCount];
        public readonly TextControl[] OptionSmallButtonTexts = new TextControl[OptionRowCount];
        public readonly Window3D OptionStaticBar;
        public readonly WireButtonControl CancelButton;
        public readonly TextControl CancelText;
        public readonly WireButtonControl DefaultsButton;
        public readonly TextControl DefaultsText;
        public readonly UIScroll OptionsScroll;
        public readonly BaseRichTextWindow CreditsMessage;
        public readonly (Window3D Button, Window3D Text)[] SlidingTabs = [];

        public ControlSet(NeuroNetPreferences window)
        {
            int index, buttonIndex;
            string name;
            Vector zero = new Vector(0.0f, 0.0f, 0.0f);
            if (window.InGame)
            {
                window.CreateStatic("Options_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
                    null, zero, false, false, false, true, true, false, 0);
                window.CreateStatic("OptionsBox", "Interface\\NeuroNet\\Inventory\\FRONT_options_box2.cmp",
                    new Vector(0.0f, -0.075f, -1.0f), null, zero, false, false, false, true, true, false, 0);
            }
            else
            {
                Box = window.CreateStatic("big box", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box2.cmp",
                    new Vector(0.15f, -0.051f, -1.0f), null, zero, false, false, false, true, true, false, 0);
            }

            if (window.InGame)
            {
                CloseButton = window.CreateButtonControl("PreferencesCloseButton", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                    "ui_select_item", null, new Vector(0.43f, 0.231f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
                ScreenTitle = window.CreateText("Screen Title", "PageHeader", new Vector(-0.09f, 0.247f, 0.0f), null, 0.481f, 0.06f,
                    IdsOptions, TextAlignment.Center, StringId.None, true);
            }
            else
            {
                ScreenTitle = window.CreateText("Screen Title", "PageHeader", new Vector(-0.09f, 0.279f, 0.0f), null, 0.481f, 0.06f,
                    IdsOptions, TextAlignment.Center, StringId.None, true);
            }
            ScreenTitle.Color = InterfaceColors.LightBlue;

            float tabX = -0.3f;
            float top = 0.205f;
            float step = 0.077f;
            if (!window.InGame)
            {
                tabX = -0.33f;
                top = 0.21f;
                step = 0.085f;
            }
            const string ButtonModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
            InterfaceButton = window.CreateButtonControl("interfaceButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);
            KeymapButton = window.CreateButtonControl("keymapButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top - step, 0.0f), null, new Vector(0.13f, 0.025f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);
            VideoButton = window.CreateButtonControl("VideoButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top - step * 2, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);
            AudioButton = window.CreateButtonControl("AudioButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top - step * 3, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);
            if (!window.InGame)
            {
                CreditsButton = window.CreateButtonControl("CreditsButton", ButtonModel, null, "ui_select_item", null,
                    new Vector(tabX, top - step * 4, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);
            }
            MainMenuButton = window.CreateButtonControl("MainMenuButton", ButtonModel, null, "ui_select_item", null,
                new Vector(tabX, top - step * 6, 0.0f), null, new Vector(0.13f, 0.026f, 0.0f), false, false, StringId.None, StringId.None, UserCommand.None);

            tabX = (float)(tabX - 0.13);
            TabTexts[(int)PreferencesButton.Interface] = window.CreateText("InterfaceText", "ButtonText", new Vector(tabX, (float)(top + 0.015), 0.0f), null, 0.258f, 0.03f, IdsGeneral, TextAlignment.Center, StringId.None, true);
            TabTexts[(int)PreferencesButton.Interface].SetClickable(true);
            TabTexts[(int)PreferencesButton.Keys] = window.CreateText("keymapText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step), 0.0f), null, 0.258f, 0.03f,
                IdsControls, TextAlignment.Center, StringId.None, true);
            TabTexts[(int)PreferencesButton.Keys].SetClickable(true);
            TabTexts[(int)PreferencesButton.Video] = window.CreateText("VideoText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 2), 0.0f), null, 0.258f, 0.03f,
                IdsPerformance, TextAlignment.Center, StringId.None, true);
            TabTexts[(int)PreferencesButton.Video].SetClickable(true);
            TabTexts[(int)PreferencesButton.Audio] = window.CreateText("AudioText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 3), 0.0f), null, 0.258f, 0.03f,
                IdsAudio, TextAlignment.Center, StringId.None, true);
            TabTexts[(int)PreferencesButton.Audio].SetClickable(true);
            if (!window.InGame)
            {
                _creditsText = window.CreateText("CreditsText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 4), 0.0f), null, 0.258f,
                    0.03f, IdsCredits, TextAlignment.Center, StringId.None, true);
                _creditsText.SetClickable(true);
                MainMenuText = window.CreateText("mainMenuText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 6), 0.0f), null, 0.258f,
                    0.03f, IdsMainMenu, TextAlignment.Center, StringId.None, true);
            }
            else
            {
                MainMenuText = window.CreateText("mainMenuText", "ButtonText", new Vector(tabX, (float)(top + 0.015 - step * 6), 0.0f), null, 0.258f,
                    0.03f, ResourceStrings.IdsReturnToGame, TextAlignment.Center, StringId.None, true);
            }
            MainMenuText.SetClickable(true);
            MainMenuText.Color = InterfaceColors.LightBlue;

            top = 0.195f;
            if (!window.InGame)
            {
                top = 0.205f;
            }
            for (index = 0; index < OptionRowCount; index++)
            {
                float rowY = top - index * 0.035f;
                name = $"opt_titleText {index}";
                OptionTitleTexts[index] = window.CreateText(name, "PageHeader", new Vector(-0.03f, rowY, 0.0f), null, 0.215f, 0.03f, StringId.None,
                    TextAlignment.Near, StringId.None, false);
                name = $"opt_text {index}";
                OptionTexts[index] = window.CreateText(name, "SubHeader", new Vector(0.0f, rowY, 0.0f), null, 0.215f, 0.03f, StringId.None, TextAlignment.Near, StringId.None,
                    false);
                OptionTexts[index].SetClickable(true);
                OptionTexts[index].MouseBlink = false;
                name = $"opt_toggle {index}";
                OptionToggles[index] = window.CreateToggleButton(name, "Interface\\NeuroNet\\Inventory\\check.3db",
                    "Interface\\NeuroNet\\Inventory\\repairblackbox.3db", "ui_shipview_select", null,
                    new Vector(0.415f, rowY, 0.0f), null, new Vector(0.015f, 0.015f, 0.0f), false, false, IdsEnabled,
                    IdsDisabled);
                OptionToggles[index].SetDrawWire(true);
                OptionToggles[index].CustomColor = InterfaceColors.Gray;
                name = $"opt_toggleText {index}";
                OptionToggleTexts[index] = window.CreateText(name, "SubHeader", new Vector(0.28f, rowY - 0.003f, 0.0f), null, 0.22f, 0.03f, StringId.None, TextAlignment.Far, StringId.None, false);
                name = $"opt_scroll {index}";
                OptionScrolls[index] = window.CreateScroll(name, new Vector(0.19f, top + 0.007f - index * 0.035f, -1.0f), 0.24f, 0.014f, 0, 100, 1,
                    true);
                OptionScrolls[index].SetScrollRange(0, 100);
                MakeDiscrete(OptionScrolls[index]);
                name = $"opt_smallText {index}";
                OptionSmallTexts[index] = window.CreateText(name, "HudSmall", new Vector(0.133f, rowY, 0.0f), null, 0.11f, 0.02f, StringId.None, TextAlignment.Far, StringId.None,
                    false);
                name = $"opt_scrollTextLeft {index}";
                OptionScrollTextsLeft[index] = window.CreateText(name, "ToolTip", new Vector(0.26f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, StringId.None,
                    TextAlignment.Near, StringId.None, false);
                name = $"opt_scrollTextRight {index}";
                OptionScrollTextsRight[index] = window.CreateText(name, "ToolTip", new Vector(0.359f, rowY + 0.017f, 0.0f), null, 0.11f, 0.02f, StringId.None, TextAlignment.Far, StringId.None, false);
                name = $"opt_smallBtn {index}";
                OptionSmallButtons[index] = window.CreateButton(name, "ui_select_item", new Vector(0.32f, rowY, 0.0f), new Vector(0.09f, 0.011f, 0.0f),
                    false, StringId.None, UserCommand.None);
                OptionSmallButtons[index].Color = InterfaceColors.Gray;
                OptionSmallButtons[index].Flush = true;
                name = $"opt_smallBtnText {index}";
                OptionSmallButtonTexts[index] = window.CreateText(name, "ItemName", new Vector(0.32f, rowY - 0.003f, 0.0f), null, 0.18f, 0.03f, StringId.None, TextAlignment.Center, StringId.None, false);
            }

            OptionsScroll = window.CreateScroll("opt_rows_scroll", new Vector(0.445f, top + 0.015f, -1.0f), 0.015f,
                OptionRowCount * 0.035f - 0.005f, 0, OptionRowCount - 1, OptionRowCount, false);
            OptionsScroll.Hide();

            OptionStaticBar = window.CreateWireStatic("opt_static_bar", new Vector(0.31f, 0.31f, -1.0f), new Vector(0.53f, 0.0295f, 0.0f), false,
                StringId.None, FrameSides.TopOnly);
            CancelButton = window.CreateButton("opt_cancel_btn", "ui_select_item", new Vector(0.301f, -0.295f, 0.0f),
                new Vector(0.07f, 0.015f, 0.0f), false, StringId.None, UserCommand.None);
            DefaultsButton = window.CreateButton("opt_set_defaults_btn", "ui_select_item", new Vector(-0.015f, -0.295f, 0.0f),
                new Vector(0.07f, 0.015f, 0.0f), false, StringId.None, UserCommand.None);
            CancelButton.Color = InterfaceColors.Gray;
            DefaultsButton.Color = InterfaceColors.Gray;
            CancelText = window.CreateText("opt_cancel_txt", "ItemName", new Vector(0.301f, -0.297f, 0.0f), null, 0.27f, 0.03f, ResourceStrings.IdsCancel, TextAlignment.Center, StringId.None, false);
            DefaultsText = window.CreateText("opt_set_defaults_txt", "ItemName", new Vector(-0.015f, -0.297f, 0.0f), null, 0.27f,
                0.03f, IdsDefault, TextAlignment.Center, StringId.None, false);
            DisplayModeCycle = window.CreateCycle("video_mode_cycle", new Vector(0.415f, 0.219f, -1.0f), 0.012f, 0.025f, 0, 0, 0, false);
            DisplayModeBox = window.CreateWireStatic("video_mode_box", new Vector(0.604f, 0.412f, -1.0f), new Vector(0.22f, 0.025f, 0.0f),
                false, StringId.None);
            DisplayModeCycleBox = window.CreateWireStatic("video_mode_box2", new Vector(0.842f, 0.412f, -1.0f), new Vector(0.013f, 0.025f, 0.0f),
                false, StringId.None);
            DisplayModeText = window.CreateText("video_mode_text", "ItemName", new Vector(0.301f, 0.202f, 0.0f), null, 0.219f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            MakeDiscrete(DisplayModeCycle);
            DisplayModeText.SetClickable(true);
            KeymapScroll = window.CreateScroll("keymap_scroll", new Vector(0.415f, 0.135f, -1.0f), 0.015f, 0.39f, 0,
                window.KeyGroups[0].Count, KeyRowCount, false);
            for (buttonIndex = 0; buttonIndex < KeyGroupCount; buttonIndex++)
            {
                name = $"IGroup_Btn_Row{buttonIndex}";
                GroupButtons[buttonIndex] = window.CreateButton(name, "ui_select_item", new Vector((float)(buttonIndex * 0.175 - 0.03), 0.19f, 0.0f),
                    new Vector(0.07f, 0.015f, 0.0f), false, StringId.None, UserCommand.None);
                GroupButtons[buttonIndex].BlinkOver = false;
            }
            GroupTexts[0] = window.CreateText("IGroup_Txt_Row1", "ItemName", new Vector(-0.028f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
                IdsShipControls, TextAlignment.Center, StringId.None, false);
            GroupTexts[1] = window.CreateText("IGroup_Txt_Row2", "ItemName", new Vector(0.148f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
                IdsUserInterface, TextAlignment.Center, StringId.None, false);
            GroupTexts[2] = window.CreateText("IGroup_Txt_Row3", "ItemName", new Vector(0.324f, 0.1875f, 0.0f), null, 0.125f, 0.0295f,
                IdsMultiplayer, TextAlignment.Center, StringId.None, false);
            for (index = 0; index < KeyGroupCount; index++)
            {
                GroupTexts[index].SetClickable(true);
            }
            for (buttonIndex = 0; buttonIndex < KeyRowCount; buttonIndex++)
            {
                name = $"IBtn_Row{buttonIndex}";
                KeyButtons[buttonIndex] = window.CreateButton(name, "ui_select_item", new Vector(0.34f, (float)(0.1745 - (buttonIndex - 1) * 0.059), -1.0f),
                    new Vector(0.15f, 0.0295f, 0.0f), false, StringId.None, UserCommand.None, FrameSides.LeftAndRight);
                KeyButtons[buttonIndex].BlinkOver = false;
                name = $"IBtn_alt_Row{buttonIndex}";
                SecondKeyButtons[buttonIndex] = window.CreateButton(name, "ui_select_item", new Vector(0.64f, (float)(0.1745 - (buttonIndex - 1) * 0.059), -1.0f),
                    new Vector(0.15f, 0.0295f, 0.0f), false, StringId.None, UserCommand.None);
                SecondKeyButtons[buttonIndex].Sides = default;
                name = $"ICommand_Row{buttonIndex}";
                CommandTexts[buttonIndex] = window.CreateText(name, "ItemName", new Vector(-0.014f, (float)(0.128f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                    0.196f, 0.03f, StringId.None, TextAlignment.Near, StringId.None, false);
                CommandTexts[buttonIndex].SetClickable(true);
                CommandTexts[buttonIndex].MouseBlink = false;
                name = $"IKey_Row{buttonIndex}";
                KeyTexts[buttonIndex] = window.CreateText(name, "ItemName", new Vector(0.17f, (float)(0.133f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                    0.145f, 0.017f, StringId.None, TextAlignment.Center, StringId.None, false);
                name = $"IKey_alt_Row{buttonIndex}";
                SecondKeyTexts[buttonIndex] = window.CreateText(name, "ItemName", new Vector(0.316f, (float)(0.133f - (buttonIndex + 0.5) * 0.0295f), 0.0f), null,
                    0.145f, 0.017f, StringId.None, TextAlignment.Center, StringId.None, false);
                KeyTexts[buttonIndex].SetClickable(true);
                SecondKeyTexts[buttonIndex].SetClickable(true);
            }
            KeymapPrimaryHeading = window.CreateText("keymap_col1", "ItemName", new Vector(0.17f, 0.153f, 0.0f), null, 0.145f, 0.017f, IdsPrimary, TextAlignment.Center, StringId.None, false);
            KeymapSecondaryHeading = window.CreateText("keymap_col2", "ItemName", new Vector(0.316f, 0.153f, 0.0f), null, 0.145f, 0.017f, IdsSecondary, TextAlignment.Center, StringId.None, false);
            for (index = 0; index < OptionRowCount; index++)
            {
                name = $"Istatics_Row{index}";
                RowFrames[index] = window.CreateWireStatic(name, new Vector(0.287f, (float)(0.1745 - (index - 1) * 0.059), -1.0f),
                    new Vector(0.53f, 0.0295f, 0.0f), false, StringId.None, FrameSides.TopOnly);
            }
            RowFrames[OptionRowCount - 1].Flush = true;

            RichTextWindow credits = window.CreateRichText("CreditsMessageText", 0.5f, 0.44f, new Vector(-0.113f, 0.208f, -1.0f), false);
            CreditsMessage = credits;
            credits.Clear();
            RenderDisplayList infocards = new RenderDisplayList();
            for (index = 0; index < 20; index++)
            {
                credits.Append(new ParagraphNode());
            }
            for (StringId ids = IdsCreditsFirst; ids <= IdsCreditsLast; ids++)
            {
                RichText.ReadInfocard(ids, infocards);
            }
            credits.Append(infocards);
            infocards.Delete();

            SetKeyFrame = window.CreateStatic("SetKeyFrame", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
                new Vector(0.0f, 0.0f, -1.0f), null, zero, false, false, false, true, true, false, 0);
            SetKeyTopText = window.CreateText("SetKeyFrameText1", "ConfirmText", new Vector(-0.011f, 0.08f, 0.0f), null, 0.27f, 0.03f,
                IdsPressNewKeyFor, TextAlignment.Center, StringId.None, false);
            SetKeyMiddleText = window.CreateText("SetKeyFrameText2", "ConfirmText", new Vector(-0.011f, 0.04f, 0.0f), null, 0.27f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            SetKeyBottomText = window.CreateText("SetKeyFrameText3", "ConfirmText", new Vector(-0.011f, -0.006f, 0.0f), null, 0.27f, 0.03f,
                StringId.None, TextAlignment.Center, StringId.None, false);
            SetKeyOverwriteButton = window.CreateButton("SetKeyOverwriteBtn", "ui_select_item", new Vector(-0.112f, -0.07f, 0.0f),
                new Vector(0.1f, 0.021f, 0.0f), false, StringId.None, UserCommand.None);
            SetKeyCancelButton = window.CreateButton("SetKeyCancelBtn", "ui_select_item", new Vector(0.112f, -0.07f, 0.0f),
                new Vector(0.1f, 0.021f, 0.0f), false, StringId.None, UserCommand.None);
            SetKeyCancelButton.Flush = true;
            SetKeyOverwriteText = window.CreateText("keymap_keyBtnText1", "ButtonText", new Vector(-0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
                IdsContinue, TextAlignment.Center, StringId.None, false);
            SetKeyCancelText = window.CreateText("keymap_keyBtnText2", "ButtonText", new Vector(0.112f, -0.07f, 0.0f), null, 0.27f, 0.03f,
                ResourceStrings.IdsCancel, TextAlignment.Center, StringId.None, false);
            if (CreditsButton != null)
            {
                SlidingTabs =
                [
                    (InterfaceButton, TabTexts[(int)PreferencesButton.Interface]),
                    (KeymapButton, TabTexts[(int)PreferencesButton.Keys]),
                    (VideoButton, TabTexts[(int)PreferencesButton.Video]),
                    (AudioButton, TabTexts[(int)PreferencesButton.Audio]),
                    (CreditsButton, CreditsText),
                    (MainMenuButton, MainMenuText),
                ];
            }
        }
    }
}
