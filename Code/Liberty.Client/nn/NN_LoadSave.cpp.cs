
namespace Liberty.Client;
using static Liberty.Client.NN_LoadSave_cpp;

public partial class NN_LoadSave : WinControl, Event.Handler
{
    private void close()
    {
        Pause_Resume(mouseShown);
        descriptionList.on_close();
        timeList.on_close();
        release_mouse();
        Win3D_Destroy(this);
    }

    private TextControl? text_of(MsgArg button)
    {
        for (int i = 0; i < (int)LoadSaveButton.BUTTON_COUNT; i++)
        {
            if (button == MsgArg.Of(buttons[i]))
            {
                return buttonTexts[i];
            }
        }
        return null;
    }

    private void enable(int button, bool on)
    {
        buttonTexts[button]!.handle_message(WIN_DISABLE, !on, 0);
        enabled[button] = on;
    }

    private void ask(LoadSaveQuestion asked, string? text, bool @lock)
    {
        question = (int)asked;
        if (edit != null)
        {
            edit.unfocus(false);
        }
        if (@lock)
        {
            descriptionList.selectable = false;
            timeList.selectable = false;
        }
        LoadSave_Confirm(this, text, null);
    }

    private void clear_lists()
    {
        entries.clear();
        descriptionList.count = 0;
        descriptionList.selected = -1;
        timeList.count = 0;
        timeList.selected = -1;
        show_entry(-1);
    }

    private bool mouseShown = false;
    private int mode = 0;
    private int question = (int)LoadSaveQuestion.QUESTION_NONE;
    private bool exitRequested = false;
    private bool saveReady = true;
    private bool saveIdle = true;
    private StdVector<LoadSaveEntry> entries = new();
    private string saveName = "";
    private int saveNameLength = 0;
    private int nextSaveNumber = 1;
    private CHARACTER_ID saveId = new();
    private string description { get; set => field = Text.Fit(value, 31); } = "";
    private TextControl? title;
    private ButtonControl?[] buttons = new ButtonControl?[5];
    private TextControl?[] buttonTexts = new TextControl?[5];
    private bool[] enabled = new bool[5];
    private ListBox descriptionList = new();
    private Vector descriptionListOffset;
    private ListBox timeList = new();
    private Vector timeListOffset;
    private int lineCount = 0;
    private UIScroll? scroll;
    private TextControl? descriptionTitle;
    private ButtonControl? descriptionButton;
    private RichTextEditWin? edit;
    private TextControl?[] infoTitles = new TextControl?[4];
    private TextControl?[] infoData = new TextControl?[4];
    private ButtonControl? closeButton;

    protected override void Destruct()
    {
        timeList.Delete();
        descriptionList.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }
}

public partial class NN_Confirm : WinControl, Event.Handler
{
    protected override void Destruct()
    {
        win3DModalCount--;
        Win3D_SetFocus(null);
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    private void close(int answer)
    {
        if (parent != null)
        {
            parent.handle_command(CONFIRM_ANSWERED, answer, 0);
        }
        release_mouse();
        Win3D_Destroy(this);
    }

    private StaticControl? box;
    private TextControl? text;
    private WireButtonControl? yes;
    private WireButtonControl? no;
    private TextControl? yesText;
    private TextControl? noText;
}

public partial class NN_LoadSave
{
    private static readonly string?[] setup_INFO_TITLES =
    {
        "LoadSave_InfoLocationTitle", "LoadSave_InfoCreditsTitle", "LoadSave_InfoRankTitle", "LoadSave_InfoShipTitle"
    };

    private static readonly string?[] setup_INFO_DATA =
    {
        "LoadSave_InfoLocationData", "LoadSave_InfoCreditsData", "LoadSave_InfoRankData", "LoadSave_InfoShipData"
    };

    private static readonly uint[] setup_INFO_IDS = { IDS_INFO_LOCATION, IDS_INFO_CREDITS, IDS_INFO_RANK, IDS_INFO_SHIP };

    public override bool setup(Win3D? parent, MsgArg param)
    {
        mode = (int)param.Ref!;
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        create_static("LoadSave_BlackPlane", "Interface\\NeuroNet\\MISC_bigblackplane.3db", new Vector(0.0f, 0.0f, -1.0f),
            null, zero, false, false, false, true, true, false, true, 0, 0, false, zero);
        Vector frame = new Vector(0.14f, 0.0f, -1.05f);
        create_static("LoadSave_Frame", "Interface\\LoadSave\\LS_background.cmp", frame, null, zero, false, false, false,
            true, true, false, true, 0, 0, false, zero);
        title = create_text("LoadSave_Title", "PageHeader", frame + new Vector(0.005f, 0.25f, 0.0f), null, 0.27f, 0.03f,
            1.0f, 0, 1, 0, false);
        title!.handle_message(TEXT_SET_IDS, IDS_LOADSAVE_TITLE, 0);

        Vector position = frame + new Vector(-0.47f, 0.27f, 0.0f);
        Vector size = new Vector(0.089f, 0.021f, 0.0f);
        string model = "Interface\\LoadSave\\FRONT_button.cmp";
        buttons[(int)LoadSaveButton.BUTTON_SAVE] = create_button_control("LoadSave_SaveGame", model, null, null, null, position,
            null, size, false, false, true, false, TIP_SAVE_GAME, 0, 0);
        buttons[(int)LoadSaveButton.BUTTON_LOAD] = create_button_control("LoadSave_LoadGame", model, null, null, null, position,
            null, size, false, false, true, false, TIP_LOAD_GAME, 0, 0);
        buttons[(int)LoadSaveButton.BUTTON_DELETE] = create_button_control("LoadSave_Delete", model, null, null, null,
            position - new Vector(0.0f, 0.0916f, 0.0f), null, size, false, false, true, false, TIP_DELETE, 0, 0);
        buttons[(int)LoadSaveButton.BUTTON_MAIN_MENU] = create_button_control("LoadSave_MainMenu", model, null, null, null,
            position - new Vector(0.0f, 0.1832f, 0.0f), null, size, false, false, true, false, TIP_MAIN_MENU, 0, 0);
        buttons[(int)LoadSaveButton.BUTTON_RESUME] = create_button_control("LoadSave_ResumeGame", model, null, null, null,
            position - new Vector(0.0f, 0.2748f, 0.0f), null, size, false, false, true, false, TIP_RESUME_GAME, 0, 0);
        foreach (ButtonControl? button in buttons)
        {
            button!.set_unknown335(true);
        }
        buttonTexts[(int)LoadSaveButton.BUTTON_SAVE] = create_text("LoadSave_SaveGameText", "ButtonText",
            position + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
        buttonTexts[(int)LoadSaveButton.BUTTON_LOAD] = create_text("LoadSave_LoadGameText", "ButtonText",
            position + new Vector(0.0f, 0.0018f, 0.0f), null, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
        buttonTexts[(int)LoadSaveButton.BUTTON_DELETE] = create_text("LoadSave_DeleteText", "ButtonText",
            position - new Vector(0.0f, 0.0898f, 0.0f), null, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
        buttonTexts[(int)LoadSaveButton.BUTTON_MAIN_MENU] = create_text("LoadSave_MainMenuText", "ButtonText",
            position - new Vector(0.0f, 0.1814f, 0.0f), null, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
        buttonTexts[(int)LoadSaveButton.BUTTON_RESUME] = create_text("LoadSave_ResumeGameText", "ButtonText",
            position - new Vector(0.0f, 0.273f, 0.0f), null, 0.27f, 0.03f, 1.0f, 0, 1, 0, false);
        buttonTexts[(int)LoadSaveButton.BUTTON_SAVE]!.handle_message(TEXT_SET_IDS, IDS_SAVE_GAME, 0);
        buttonTexts[(int)LoadSaveButton.BUTTON_LOAD]!.handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
        buttonTexts[(int)LoadSaveButton.BUTTON_DELETE]!.handle_message(TEXT_SET_IDS, IDS_DELETE, 0);
        buttonTexts[(int)LoadSaveButton.BUTTON_MAIN_MENU]!.handle_message(TEXT_SET_IDS, IDS_MAIN_MENU, 0);
        buttonTexts[(int)LoadSaveButton.BUTTON_RESUME]!.handle_message(TEXT_SET_IDS, IDS_RETURN_TO_GAME, 0);
        for (int i = 0; i < (int)LoadSaveButton.BUTTON_COUNT; i++)
        {
            enabled[i] = true;
            buttonTexts[i]!.blinkColor1 = colorLightBlueAlpha;
            buttonTexts[i]!.blinkColor2 = colorYellow;
        }

        create_static("LoadSave_InfoFrame", "Interface\\LoadSave\\FRONT_infowindow.cmp",
            frame + new Vector(-0.47f, -0.2f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0, false,
            zero);
        Vector info = frame + new Vector(-0.46f, -0.125f, 0.0f);
        for (int i = 0; i < 4; i++)
        {
            float y = (float)i * 0.0425f;
            infoTitles[i] = create_text(setup_INFO_TITLES[i], "Normal", info - new Vector(0.0f, y, 0.0f), null, 0.25f, 0.02f,
                1.0f, 0, 0, 0, false);
            infoData[i] = create_text(setup_INFO_DATA[i], "Normal", info - new Vector(0.0f, y + 0.02f, 0.0f), null, 0.25f,
                0.02f, 1.0f, 0, 0, 0, false);
        }
        for (int i = 0; i < 4; i++)
        {
            infoTitles[i]!.handle_message(TEXT_SET_IDS, setup_INFO_IDS[i], 0);
            infoData[i]!.handle_message(TEXT_SET_TEXT, "", 0);
        }

        lineCount = mode == LOADSAVE_SAVE ? 16 : 20;
        float lines = (float)lineCount;
        float height = lines * 0.032538f;
        float textSize = 0.01773f / lines;
        float listY = mode == LOADSAVE_SAVE ? 0.11f : 0.21f;
        descriptionList.setup(this, 0);
        descriptionList.height = height;
        descriptionList.lines = lineCount;
        descriptionList.frame = false;
        descriptionList.grid = true;
        descriptionList.width = 0.4f;
        descriptionList.textSize = textSize;
        descriptionListOffset = frame + new Vector(-0.282f, listY, 0.0f);
        timeList.setup(this, 0);
        timeList.height = height;
        timeList.frame = false;
        timeList.grid = true;
        timeList.width = 0.14f;
        timeList.lines = lineCount;
        timeList.textSize = textSize;
        timeListOffset = frame + new Vector(0.118f, listY, 0.0f);

        if (mode == LOADSAVE_SAVE)
        {
            Vector editPosition = frame + new Vector(-0.015f, 0.158f, 0.0f);
            edit = create_text_edit("LoadSave_Edit2", editPosition + new Vector(-0.26f, 0.015f, 0.0f), 0.52f, 0.03f, "");
            edit!.set_max_length(DESCRIPTION_LENGTH);
            edit.focus();
            descriptionButton = create_button_control("LoadSave_DescripButton", "Interface\\LoadSave\\LS_bottomframe.3db",
                null, null, null, editPosition, null, new Vector(0.27f, 0.029f, 0.0f), false, false, true, false,
                TIP_DESCRIPTION, 0, 0);
            descriptionButton!.set_unknown335(true);
            descriptionButton.handle_message(BUTTON_SET_NO_MESH_RENDER, 1, 0);
            descriptionTitle = create_text("LoadSave_DescripText", "ListText", new Vector(-0.009f, 0.204f, -1.05f), null,
                0.27f, 0.03f, 1.0f, 0, 0, 0, false);
            descriptionTitle!.handle_message(TEXT_SET_IDS, IDS_DESCRIPTION, 0);
        }
        else
        {
            edit = null;
            descriptionButton = null;
            descriptionTitle = null;
        }

        Vector scrollPosition;
        float scrollHeight;
        if (mode == LOADSAVE_SAVE)
        {
            scrollPosition = frame + new Vector(0.266f, 0.107f, 0.0f);
            scrollHeight = 0.37f;
        }
        else
        {
            scrollPosition = frame + new Vector(0.266f, 0.21f, 0.0f);
            scrollHeight = 0.465f;
        }
        scroll = create_scroll("LoadSave_Scroll", scrollPosition, 0.02f, scrollHeight, 0, 100, lineCount, false);
        closeButton = create_button_control("LoadSave_Close", "Interface\\NeuroNet\\Inventory\\x.3db", null, null,
            null, frame + new Vector(0.275f, 0.26f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, true, false, false,
            (int)IDS_CLOSE, 0, 0);
        closeButton!.set_unknown335(true);

        string name = "";
        if (LoadResourceString(IDS_SAVE_GAME_NAME, ref name, 256) == 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n", "Lancer/nn/NN_LoadSave.cpp",
                407, IDS_SAVE_GAME_NAME);
        }
        saveName = name;
        saveNameLength = saveName.Length;
        nextSaveNumber = 1;

        if (mode == LOADSAVE_LOAD)
        {
            title.handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
            buttons[(int)LoadSaveButton.BUTTON_SAVE]!.hide();
            buttons[(int)LoadSaveButton.BUTTON_LOAD]!.show();
            buttonTexts[(int)LoadSaveButton.BUTTON_SAVE]!.hide();
            buttonTexts[(int)LoadSaveButton.BUTTON_LOAD]!.show();
        }
        else if (mode == LOADSAVE_SAVE)
        {
            title.handle_message(TEXT_SET_IDS, IDS_SAVE_GAME, 0);
            buttons[(int)LoadSaveButton.BUTTON_SAVE]!.show();
            buttons[(int)LoadSaveButton.BUTTON_LOAD]!.hide();
            buttonTexts[(int)LoadSaveButton.BUTTON_SAVE]!.show();
            buttonTexts[(int)LoadSaveButton.BUTTON_LOAD]!.hide();
        }
        else if (mode == LOADSAVE_STORY_SAVE)
        {
            title.handle_message(TEXT_SET_IDS, IDS_LOAD_GAME, 0);
            buttons[(int)LoadSaveButton.BUTTON_SAVE]!.hide();
            buttons[(int)LoadSaveButton.BUTTON_LOAD]!.show();
            buttonTexts[(int)LoadSaveButton.BUTTON_SAVE]!.hide();
            buttonTexts[(int)LoadSaveButton.BUTTON_LOAD]!.show();
            buttons[(int)LoadSaveButton.BUTTON_DELETE]!.hide();
            buttons[(int)LoadSaveButton.BUTTON_RESUME]!.hide();
            buttonTexts[(int)LoadSaveButton.BUTTON_DELETE]!.hide();
            buttonTexts[(int)LoadSaveButton.BUTTON_RESUME]!.hide();
            closeButton.hide();
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid load/save mode %d\n", "Lancer/nn/NN_LoadSave.cpp",
                446, mode);
        }
        zOrder = 110;
        layer = 6;
        mouseShown = Pause_Suspend();
        ((Event.Handler)this).add(USER_CANCEL);
        refresh();
        show_entry(-1);
        return base.setup(parent, param);
    }

    public virtual bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return false;
        }
        if (mode != LOADSAVE_STORY_SAVE)
        {
            close();
        }
        return true;
    }

    public override void draw()
    {
        if (!Mouse_IsEnabled())
        {
            Mouse_SetEnabled(true);
        }
        NeuroNet_FlushControls();
        base.draw();
        if (saveIdle)
        {
            saveReady = true;
        }
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        switch (command)
        {
            case LISTBOX_CLICKED:
            case LISTBOX_DOUBLECLICKED:
            case CONFIRM_ANSWERED:
            case RICHTEXTEDIT_CANCEL:
            case RICHTEXTEDIT_ENTER:
                handle_message((uint)command, arg1, arg2);
                break;
        }
        return false;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_VENDOR_SHOW_AT:
                set_offset((Vector)arg1.Ref!);
                move_to(transform.Translation);
                descriptionList.move_to(transform.Translation + descriptionListOffset);
                timeList.move_to(transform.Translation + timeListOffset);
                break;

            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(buttons[(int)LoadSaveButton.BUTTON_SAVE]))
                {
                    if (enabled[(int)LoadSaveButton.BUTTON_SAVE])
                    {
                        save();
                    }
                }
                else if (arg1 == MsgArg.Of(buttons[(int)LoadSaveButton.BUTTON_LOAD]))
                {
                    if (enabled[(int)LoadSaveButton.BUTTON_LOAD] && descriptionList.selected != -1)
                    {
                        load(descriptionList.selected);
                    }
                }
                else if (arg1 == MsgArg.Of(buttons[(int)LoadSaveButton.BUTTON_DELETE]))
                {
                    if (enabled[(int)LoadSaveButton.BUTTON_DELETE] && descriptionList.selected != -1)
                    {
                        string name = entries[descriptionList.selected].description;
                        question = (int)LoadSaveQuestion.QUESTION_DELETE;
                        if (edit != null)
                        {
                            edit.unfocus(false);
                        }
                        LoadSave_ConfirmDelete(this, name, null);
                    }
                }
                else if (arg1 == MsgArg.Of(buttons[(int)LoadSaveButton.BUTTON_MAIN_MENU]))
                {
                    if (enabled[(int)LoadSaveButton.BUTTON_MAIN_MENU])
                    {
                        string text = "";
                        LoadResourceString(IDS_QUIT_TO_MAIN_MENU, ref text, 1024);
                        ask(LoadSaveQuestion.QUESTION_MAIN_MENU, text, true);
                    }
                }
                else if (arg1 == MsgArg.Of(buttons[(int)LoadSaveButton.BUTTON_RESUME]))
                {
                    if (enabled[(int)LoadSaveButton.BUTTON_RESUME])
                    {
                        close();
                    }
                }
                else if (arg1 != MsgArg.Of(descriptionButton))
                {
                    if (arg1 == MsgArg.Of(closeButton))
                    {
                        close();
                    }
                    else
                    {
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_LoadSave.cpp", 544,
                            "Unknown button\n");
                    }
                }
                break;

            case WIN_MOUSE_ENTER:
            {
                TextControl? text = text_of(arg1);
                if (text != null && text.active)
                {
                    text.handle_message(WIN_SET_BLINK, 1, 0);
                }
                break;
            }

            case WIN_MOUSE_LEAVE:
            {
                TextControl? text = text_of(arg1);
                if (text != null && text.active)
                {
                    text.handle_message(WIN_SET_BLINK, 0, 0);
                    text.handle_message(WIN_SET_COLOR, MsgArg.Of(colorLightBlueAlpha), 0);
                }
                break;
            }

            case SCROLL_CHANGED:
                descriptionList.top = arg2.AsInt();
                timeList.top = arg2.AsInt();
                break;

            case CONFIRM_ANSWERED:
                switch (question)
                {
                    case (int)LoadSaveQuestion.QUESTION_DELETE:
                        if (arg1 == 1 && descriptionList.selected != -1)
                        {
                            delete_selected();
                        }
                        break;
                    case (int)LoadSaveQuestion.QUESTION_MAIN_MENU:
                        if (arg1 == 1)
                        {
                            exitRequested = true;
                        }
                        break;
                    case (int)LoadSaveQuestion.QUESTION_ERROR:
                        break;
                    case (int)LoadSaveQuestion.QUESTION_OVERWRITE:
                        if (arg1 == 1)
                        {
                            write();
                        }
                        break;
                    default:
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid confirmation mode %d\n",
                            "Lancer/nn/NN_LoadSave.cpp", 593, question);
                        break;
                }
                question = (int)LoadSaveQuestion.QUESTION_NONE;
                if (edit != null)
                {
                    edit.focus();
                }
                descriptionList.selectable = true;
                timeList.selectable = true;
                break;

            case LISTBOX_CLICKED:
            {
                descriptionList.set_selected(arg2.AsInt());
                int line = descriptionList.selected;
                timeList.set_selected(line);
                show_entry(line);
                break;
            }

            case LISTBOX_DOUBLECLICKED:
                if (mode == LOADSAVE_LOAD || mode == LOADSAVE_STORY_SAVE)
                {
                    descriptionList.set_selected(arg2.AsInt());
                    int line = descriptionList.selected;
                    timeList.set_selected(line);
                    show_entry(line);
                    if (line != -1)
                    {
                        load(line);
                    }
                }
                break;

            case RICHTEXTEDIT_CANCEL:
                handle(USER_CANCEL);
                break;

            case RICHTEXTEDIT_ENTER:
                if (saveReady && mode == LOADSAVE_SAVE)
                {
                    save();
                }
                break;
        }
        return 0;
    }

    private void save()
    {
        LoadSaveEntry? entry = null;
        saveId.invalidate();
        if (descriptionList.selected != -1)
        {
            entry = entries[descriptionList.selected];
            saveId = entry.character!.id;
        }
        if (edit != null)
        {
            string entered = description;
            edit.get_text(ref entered, DESCRIPTION_LENGTH + 1);
            description = entered;
        }
        else
        {
            description = "";
        }
        if (entry != null && CRuntime.WcsCmp(entry.description, description) != 0)
        {
            saveId.invalidate();
        }
        if (description.Length == 0)
        {
            description = CFormat.Swprintf("%ls%d", saveName, nextSaveNumber);
        }
        if (saveId.is_valid())
        {
            string text = "";
            LoadResourceString(IDS_OVERWRITE, ref text, 1024);
            ask(LoadSaveQuestion.QUESTION_OVERWRITE, text, true);
            return;
        }
        write();
    }

    private void write()
    {
        CHARACTER_ID id = saveId;
        clear_lists();
        saveReady = false;
        saveIdle = false;
        if (Globals.g_pServer != null)
        {
            Globals.g_pServer.SaveGame(id, description, clientID);
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_LoadSave.cpp", 678,
                "No server, cannot save\n");
        }
        refresh();
        saveIdle = true;
    }

    private void delete_selected()
    {
        CHARACTER_ID id = entries[descriptionList.selected].character!.id;
        clear_lists();
        if (loginMgr.DestroyCharacter(id) != 1)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_LoadSave.cpp", 692,
                "Failed to delete character\n");
        }
        refresh();
    }

    private void refresh()
    {
        entries.clear();
        if (loginMgr.RequestCharacters() == 1)
        {
            int count = loginMgr.GetCharacterCount();
            entries.reserve(count);
            for (int i = 0; i < count; i++)
            {
                CCharacterSet.CharacterInfo? character = loginMgr.GetCharacter(i);
                if (!character!.unknown200)
                {
                    entries.emplace_back(new LoadSaveEntry(character));
                }
            }
            if (loginMgr.failedSaves != 0)
            {
                question = (int)LoadSaveQuestion.QUESTION_ERROR;
                if (edit != null)
                {
                    edit.unfocus(false);
                }
                NN_GeneralDialogs_OpenError(IDS_LOAD_FAILED, this);
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_LoadSave.cpp", 725,
                "Failed to retrieve available save games\n");
        }

        int highest = 0;
        foreach (LoadSaveEntry entry in entries)
        {
            string name = entry.description;
            if (CRuntime.WcsCmp(name, saveName, saveNameLength) == 0)
            {
                string rest = name.Substring(saveNameLength);
                int number = CRuntime.strtol(rest, out int end, 10);
                if (CRuntime.CharAt(rest, end) == 0 && number <= 1000000000 && number > highest)
                {
                    highest = number;
                }
            }
        }
        nextSaveNumber = highest + 1;

        int count2 = entries.size();
        if (count2 > ListBox.MAX_ITEMS)
        {
            count2 = ListBox.MAX_ITEMS;
        }
        descriptionList.count = count2;
        timeList.count = count2;
        for (int line = 0; line < count2; line++)
        {
            descriptionList.set_text(line, entries[line].description);
            timeList.set_text(line, entries[line].time);
        }
        if (count2 - lineCount + 1 <= 1)
        {
            scroll!.set_range(0.0f, 1.0f);
            scroll.hide();
        }
        else
        {
            scroll!.set_range(0.0f, (float)count2);
            scroll.show();
        }
    }

    private void show_entry(int index)
    {
        if (index == -1)
        {
            foreach (TextControl? data in infoData)
            {
                data!.handle_message(TEXT_SET_IDS, IDS_NO_SELECTION, 0);
            }
            if (edit != null)
            {
                edit.clear_text();
            }
            enable((int)LoadSaveButton.BUTTON_SAVE, true);
            enable((int)LoadSaveButton.BUTTON_LOAD, false);
            enable((int)LoadSaveButton.BUTTON_DELETE, false);
            enable((int)LoadSaveButton.BUTTON_MAIN_MENU, true);
            enable((int)LoadSaveButton.BUTTON_RESUME, true);
            return;
        }
        if (index >= 0 && index < entries.size())
        {
            CCharacterSet.CharacterInfo? character = entries[index].character;
            string text;
            Universe.ISystem? system = Universe.get_system(character!.unknown260);
            if (system != null)
            {
                infoData[0]!.handle_message(TEXT_SET_IDS, system.get_name(), 0);
            }
            else
            {
                infoData[0]!.handle_message(TEXT_SET_TEXT, "", 0);
            }
            text = Text.Fit(CFormat.Swprintf("%d", (int)character.unknown234), 1023);
            infoData[1]!.handle_message(TEXT_SET_TEXT, text, 0);
            text = Text.Fit(CFormat.Swprintf("%d", (int)character.unknown270), 1023);
            infoData[2]!.handle_message(TEXT_SET_TEXT, text, 0);
            Archetype.Ship? ship = character.unknown230 != 0 ? Archetype.GetShip(character.unknown230) : null;
            if (ship != null)
            {
                infoData[3]!.handle_message(TEXT_SET_IDS, ship.idsName, 0);
            }
            else
            {
                infoData[3]!.handle_message(TEXT_SET_TEXT, "", 0);
            }
            if (edit != null)
            {
                edit.reset_text(LoadSave_GetDescription(character));
            }
            bool special = character.unknown200 || character.unknown201;
            enable((int)LoadSaveButton.BUTTON_SAVE, !special);
            enable((int)LoadSaveButton.BUTTON_LOAD, true);
            enable((int)LoadSaveButton.BUTTON_DELETE, !special);
            enable((int)LoadSaveButton.BUTTON_MAIN_MENU, true);
            enable((int)LoadSaveButton.BUTTON_RESUME, true);
            return;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid index %d for savegame\n", "Lancer/nn/NN_LoadSave.cpp",
            812, index);
    }

    private void load(int index)
    {
        if (index >= 0 && index < entries.size())
        {
            CCharacterSet.CharacterInfo? character = entries[index].character;
            Main_SetCharacter(character!.id, character.unknown201);
            close();
            FadeToBlack_FadeIn(true);
            return;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid index %d for savegame\n", "Lancer/nn/NN_LoadSave.cpp",
            828, index);
    }

    public override void update()
    {
        base.update();
        if (question != (int)LoadSaveQuestion.QUESTION_MAIN_MENU)
        {
            int line = -1;
            if (descriptionList.mouseOver != -1)
            {
                line = descriptionList.mouseOver;
            }
            if (timeList.mouseOver != -1)
            {
                line = timeList.mouseOver;
            }
            descriptionList.set_blink_line(line);
            timeList.set_blink_line(line);
        }
        if (exitRequested)
        {
            exitRequested = false;
            KeyMap_SendEvent(USER_EXIT_GAME, false);
            close();
        }
    }
}

public partial class NN_Confirm
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        ConfirmSetup? confirm = param.AsObject<ConfirmSetup>();
        Vector zero = new Vector(0.0f, 0.0f, 0.0f);
        Vector position = new Vector(-0.018f, 0.0f, -1.0f);
        box = create_static("Confirm_deleteBox", "Interface\\NeuroNet\\Options\\alt-f4window.cmp",
            position + new Vector(0.02f, 0.015f, 0.0f), null, zero, false, false, false, true, true, false, true, 0, 0,
            false, zero);
        text = create_text("Confirm_delTxt", confirm!.style, position + new Vector(0.025f, 0.05f, 0.0f), null, 0.4f, 0.12f,
            1.0f, (int)IDS_CONFIRM_QUESTION, 1, 0, false);
        text!.block!.set_wrap(true);
        text.handle_message(TEXT_SET_TEXT, confirm.text, 0);
        Vector yesPosition = position - new Vector(0.085f, 0.05f, 0.0f);
        Vector noPosition = position + new Vector(0.13f, -0.05f, 0.0f);
        Vector buttonSize = new Vector(0.09f, 0.021f, 0.0f);
        yes = create_button("Confirm_delBtnYes", null, yesPosition, buttonSize, false, false, 0, 0, 0);
        no = create_button("Confirm_delBtnNo", null, noPosition, buttonSize, false, false, 0, 0, 0);
        yesText = create_text("Confirm_delBtnYesText", "ButtonText", yesPosition, null, 0.27f, 0.03f, 1.0f, (int)IDS_YES, 1,
            0, false);
        noText = create_text("Confirm_delBtnNoText", "ButtonText", noPosition, null, 0.27f, 0.03f, 1.0f, (int)IDS_NO, 1, 0,
            false);
        zOrder = 110;
        layer = 7;
        ((Event.Handler)this).add(USER_YES);
        ((Event.Handler)this).add(USER_NO);
        ((Event.Handler)this).add(USER_CANCEL);
        ((Event.Handler)this).add(USER_ENTER);
        Win3D_SetFocus(this);
        win3DModalCount++;
        return base.setup(parent, param);
    }

    public virtual bool handle(int @event)
    {
        switch (@event)
        {
            case USER_CANCEL:
            case USER_NO:
                close(0);
                return true;

            case USER_ENTER:
            case USER_YES:
                close(1);
                return true;
        }
        return false;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == RICHTEXTEDIT_CANCEL || command == RICHTEXTEDIT_ENTER)
        {
            handle_message((uint)command, arg1, arg2);
        }
        return false;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case RICHTEXTEDIT_CANCEL:
                handle(USER_CANCEL);
                break;

            case WIN_VENDOR_SHOW_AT:
                set_offset((Vector)arg1.Ref!);
                move_to(transform.Translation);
                break;

            case WIN_CLICKED:
                if (arg1 == MsgArg.Of(yes))
                {
                    close(1);
                }
                else if (arg1 == MsgArg.Of(no))
                {
                    close(0);
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/nn/NN_LoadSave.cpp", 977,
                        "Invalid button in confirmation dialog\n");
                }
                break;
        }
        return 0;
    }

    public override void draw()
    {
        NeuroNet_FlushControls();
        base.draw();
    }
}

public static partial class Globals
{
    public static void LoadSave_Open(int mode)
    {
        if (Win3D_FindByType("NN_LoadSave") == null)
        {
            Win3D? window = Win3D_CreateWindow("NN_LoadSave", "NN_LoadSave", null, MsgArg.Of(mode));
            if (window != null)
            {
                WinControl? control = window.as_control();
                Vector position = new Vector(0.0f, 0.0f, 0.0f);
                control!.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
                control.capture_mouse();
            }
        }
    }

    public static Win3D? LoadSave_Confirm(Win3D? parent, string? text, string? style)
    {
        ConfirmSetup setup = new ConfirmSetup();
        setup.text = text;
        setup.style = style != null ? style : "ConfirmText";
        if (Win3D_FindByType("NN_Confirm") != null)
        {
            return null;
        }
        Win3D? dialog = Win3D_CreateWindow("NN_Confirm", "NN_Confirm", parent, MsgArg.Of(setup));
        if (dialog == null)
        {
            return null;
        }
        WinControl? control = dialog.as_control();
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        control!.handle_message(WIN_VENDOR_SHOW_AT, MsgArg.Of(position), 0);
        control.capture_mouse();
        return dialog;
    }

    public static void LoadSave_ConfirmDelete(Win3D? parent, string? name, string? style)
    {
        string format = "";
        string text;
        LoadResourceString(IDS_ASK_DELETE, ref format, 1024);
        text = Text.Fit(CFormat.Swprintf(format, name), 1023);
        LoadSave_Confirm(parent, text, style != null ? style : "ConfirmPlayerText");
    }

    public static string? LoadSave_GetDescription(CCharacterSet.CharacterInfo? character)
    {
        if (character!.unknown224 != 0)
        {
            string text = descriptionText;
            int found = LoadResourceString(character.unknown224, ref text, 256);
            descriptionText = text;
            if (found == 0)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to find string resource %d\n",
                    "Lancer/nn/NN_LoadSave.cpp", 1041, character.unknown224);
            }
            return descriptionText;
        }
        return character.description;
    }
}

internal static partial class NN_LoadSave_cpp
{
    public enum LoadSaveQuestion
    {
        QUESTION_NONE = 0,
        QUESTION_DELETE = 1,
        QUESTION_MAIN_MENU = 2,
        QUESTION_ERROR = 3,
        QUESTION_OVERWRITE = 4,
    }

    public enum LoadSaveButton
    {
        BUTTON_SAVE = 0,
        BUTTON_LOAD = 1,
        BUTTON_DELETE = 2,
        BUTTON_MAIN_MENU = 3,
        BUTTON_RESUME = 4,
        BUTTON_COUNT = 5,
    }

    internal const uint IDS_LOADSAVE_TITLE = 0x586;
    internal const uint IDS_SAVE_GAME = 0x587;
    internal const uint IDS_LOAD_GAME = 0x588;
    internal const uint IDS_DELETE = 0x589;
    internal const uint IDS_MAIN_MENU = 0x58A;
    internal const uint IDS_INFO_SHIP = 0x591;
    internal const uint IDS_DESCRIPTION = 0x592;
    internal const uint IDS_INFO_LOCATION = 0x593;
    internal const uint IDS_INFO_CREDITS = 0x594;
    internal const uint IDS_NO_SELECTION = 0x595;
    internal const uint IDS_LOAD_FAILED = 0x5CD;
    internal const uint IDS_INFO_RANK = 0x5EC;
    internal const uint IDS_SAVE_GAME_NAME = 0x65D;
    internal const uint IDS_OVERWRITE = 0x706;
    internal const uint IDS_ASK_DELETE = 0x75C;
    internal const uint IDS_CONFIRM_QUESTION = 0x4AD;
    internal const int TIP_SAVE_GAME = 0x58C;
    internal const int TIP_LOAD_GAME = 0x58D;
    internal const int TIP_DELETE = 0x58E;
    internal const int TIP_MAIN_MENU = 0x58F;
    internal const int TIP_RESUME_GAME = 0x590;
    internal const int TIP_DESCRIPTION = 0x596;
    internal const int DESCRIPTION_LENGTH = 30;

    public partial class ConfirmSetup
    {
        public string? text;
        public string? style;
    }

    public partial class LoadSaveEntry
    {
        public LoadSaveEntry(CCharacterSet.CharacterInfo? character)
        {
            this.character = character;
            description = LoadSave_GetDescription(character);
            time = filetime_to_wstring(new FILETIME(character!.unknown228, character.unknown22C));
        }

        public CCharacterSet.CharacterInfo? character;
        public string time = "";
        public string description = "";
    }

    internal static string descriptionText { get; set => field = Text.Fit(value, 255); } = "";
    internal static WINFACTORY<NN_LoadSave> loadSaveFactory;
    internal static WINFACTORY<NN_Confirm> confirmFactory;
}
