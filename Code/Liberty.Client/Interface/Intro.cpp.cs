
namespace Liberty.Client;
using static Liberty.Client.Intro_cpp;

[global::System.Runtime.InteropServices.StructLayout(global::System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)]
public partial struct TGAHeader
{
    public readonly bool has_alpha()
    {
        if ((image_type & 7) == 1)
        {
            return color_map_bits == 32;
        }
        return bits == 32;
    }

    public readonly int color_map_size()
    {
        if ((image_type & 7) == 1)
        {
            return color_map_length + color_map_first;
        }
        if ((image_type & 7) == 3)
        {
            return 256;
        }
        return 0;
    }

    public readonly bool get_format(PixelFormatID pf)
    {
        if ((image_type & 7) == 1 && color_map_type == 1)
        {
            return pf.init(8, 0, 0, 0, 0);
        }
        if (bits == 16)
        {
            return pf.init(16, 5, 5, 5, 0);
        }
        if ((image_type & 7) == 3)
        {
            return pf.init(8, 8, 0, 0, 0);
        }
        return has_alpha() ? pf.init(32, 8, 8, 8, 8) : pf.init(24, 8, 8, 8, 0);
    }

    public readonly int pixels()
    {
        if ((image_type & 7) == 1)
        {
            return (color_map_size() + 6) * 3 + id_length;
        }
        return id_length + global::System.Runtime.CompilerServices.Unsafe.SizeOf<TGAHeader>();
    }

    public byte id_length;
    public byte color_map_type;
    public byte image_type;
    public short color_map_first;
    public short color_map_length;
    public byte color_map_bits;
    public short x_origin;
    public short y_origin;
    public short width;
    public short height;
    public byte bits;
    public byte descriptor;
}

public partial class MappedFile : global::System.IDisposable
{
    public MappedFile(global::Liberty.Files.FileSystems.FileSystem? fs)
    {
        this.fs = new(fs);
    }

    protected virtual void Destruct()
    {
        close();
        fs.Dispose();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public global::Liberty.Files.FileSystems.GenResult open(string? name)
    {
        global::Liberty.Files.FileSystems.OpenDescription desc = new(name);
        if ((file = fs.ptr.OpenChild(desc)) == global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            return (global::Liberty.Files.FileSystems.GenResult)(-8);
        }
        size = fs.ptr.GetSize(file, out _);
        if ((mapping = file) == 0)
        {
            return global::Liberty.Files.FileSystems.GenResult.FileError;
        }
        if ((view = fs.ptr.MapViewBytes(mapping, 0, 0)) == null)
        {
            return global::Liberty.Files.FileSystems.GenResult.Generic;
        }
        return global::Liberty.Files.FileSystems.GenResult.Ok;
    }

    public void close()
    {
        if (file != global::Liberty.Files.FileSystems.FileSystem.InvalidHandle)
        {
            if (mapping != 0)
            {
                if (view != null)
                {
                    fs.ptr.UnmapView(view);
                    view = null;
                }
            }
            fs.ptr.CloseHandle(file);
            file = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;
        }
        fs.free();
    }

    public nint file = global::Liberty.Files.FileSystems.FileSystem.InvalidHandle;
    public uint size = 0;
    public nint mapping;
    public byte[]? view;
    public global::Liberty.Game.Runtime.ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
}

public delegate bool ServerCompare(ServerInfo? a, ServerInfo? b);

public partial class NetworkAlive
{
    public delegate int IsNetworkAliveProc(ref uint flags);

    protected virtual void Destruct()
    {
        unload();
    }

    public void Delete() => Destruct();

    public void load()
    {
        if (module != null)
        {
            return;
        }

        uint major = 0;
        uint minor = 0;
        if (GetIEVersion(ref major, ref minor) != unchecked((int)0x80004005) && major >= 5)
        {
            module = Modules.Find("sensapi.dll");
            if (module != null)
            {
                proc = Modules.GetProcAddress<IsNetworkAliveProc>(module, "IsNetworkAlive");
                if (proc != null)
                {
                    return;
                }
            }
        }
        proc = null;
        module = null;
    }

    public void unload()
    {
        if (module != null)
        {
            module = null;
        }
        proc = null;
    }

    public object? module;
    public NetworkAlive.IsNetworkAliveProc? proc;
}

public partial class TypeSelect : Win3D, Event.Handler
{
    public const int BUTTON_COUNT = 5;

    public override void update()
    {
        base.update();

        uint now = CRuntime.GetTickCount();
        if (now - lastCheck > interval)
        {
            buttons[2].enabled = network_alive();
            lastCheck = now;
        }

        if (time <= 1.0 && !closing)
        {
            double dt = Timing_GetDelta();
            if (dt > 0.5)
            {
                dt = 0.5;
            }
            time += dt * 1.5;
            slide();
            if (time > -0.8 && time < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        else if (closing)
        {
            time -= Timing_GetDelta() * 1.5;
            slide();
            if (time < 0.0 && time > -0.4)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
            if (time <= -0.9)
            {
                closeFrames++;
                for (int i = 0; i < BUTTON_COUNT; i++)
                {
                    buttons[i].hide();
                    frames[i].hide();
                }
                if (closeFrames >= 2)
                {
                    selection = pending;
                    closing = false;
                }
            }
        }
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        time = 1.0;
        base.setup(parent, param);
        network.load();
        buttons[2].enabled = network_alive();
        interval = 1000;
        lastCheck = CRuntime.GetTickCount();
        return true;
    }

    public override void on_close()
    {
        ((Event.Handler)this).remove_all();
        network.unload();
        active = false;
        visible = false;
        CloseChildren(this);
        if (versionText != null)
        {
            versionText.Delete();
        }
        versionText = null;
        Win3D_Close(this);
    }

    private static bool handle_command_asked = false;

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command != TEXTMSGBUTTON_CLICKED)
        {
            return false;
        }

        InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
        switch (arg1.Value)
        {
            case INTRO_MULTIPLAYER:
            {
                if (handle_command_asked || NN_GeneralDialogs_PromptYesNo(0x601EB, STYLE_DIALOG, false, 0, 0))
                {
                    handle_command_asked = true;
                    RenderDisplayList internet = new();
                    RenderDisplayList lan = new();
                    RenderDisplayList text = new();
                    ReadInfocard(0x601ED, internet);
                    ReadInfocard(0x601EC, lan);
                    ReadInfocard(0x601F0, text);
                    int choice = -1;
                    if (NN_GeneralDialogs_PromptChoice(text, STYLE_DIALOG, internet, lan, ref choice, false))
                    {
                        enumerateLan = true;
                        useInternet = choice == 1;
                        loginMgr.ResetServerLists();
                        return slide_out(arg1.AsInt());
                    }
                }
                return true;
            }

            case INTRO_LOAD_GAME:
            case INTRO_OPTIONS:
            case INTRO_NEW_GAME:
                return slide_out(arg1.AsInt());

            case INTRO_EXIT:
                NN_Exit_Open(false);
                return true;

            case INTRO_ACCOUNT_TOOL:
                selection = arg1.AsInt();
                return true;
        }
        return false;
    }

    public bool slide_out(int button)
    {
        if (closing)
        {
            return false;
        }
        closeFrames = 0;
        pending = button;
        closing = true;
        time = 0.35;
        return true;
    }

    public void slide()
    {
        for (int i = 0; i < BUTTON_COUNT; i++)
        {
            double x = (6 - i) * 0.1 + time;
            float y = 0.1725f - i * 0.0822f;
            if (x - 0.455f > -0.455f)
            {
                buttons[i].move_to(new Vector(-0.455f, y, -1.0f));
                frames[i].move_to(new Vector(0.0f, 0.0f, 0.0f));
            }
            else
            {
                buttons[i].move_to(new Vector((float)(x - 0.455f), y, -1.0f));
                frames[i].move_to(new Vector((float)x, 0.0f, 0.0f));
            }
        }
    }

    public bool network_alive()
    {
        if (!skipNetworkCheck && network.proc != null)
        {
            uint flags = 0;
            return network.proc(ref flags) != 0;
        }
        return true;
    }

    private static readonly uint[] open_labels = new uint[] { 1268, 1269, 1270, 1272, 1273 };

    private static readonly int[] open_messages = new int[] { INTRO_NEW_GAME, INTRO_LOAD_GAME, INTRO_MULTIPLAYER, INTRO_OPTIONS,
        INTRO_EXIT };

    public void open()
    {
        selection = 0;
        closing = false;
        pending = 0;
        setup(null, 0);
        float height = (uint)Font.FindFont("Normal").get_height() * 0.002f;
        for (int i = 0; i < BUTTON_COUNT; i++)
        {
            StaticControl? frame = (StaticControl?)Win3D_CreateWindow("bImg", "StaticControl", this, 0);
            frames[i] = frame;
            if (frame != null)
            {
                frame.init("Interface\\NeuroNet\\Inventory\\FRONT_button.cmp", new Vector(-0.33f, 0.155f - i * 0.0815f, -1.0f),
                    null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, true, 0, 0, false,
                    new Vector(0.0f, 0.0f, 0.0f));
            }
        }

        for (int i = 0; i < BUTTON_COUNT; i++)
        {
            string label = "";
            LoadResourceString(open_labels[i], ref label, 64);
            buttons[i].create(this, label, 0.25f, height, open_messages[i]);
        }
        for (int i = 0; i < BUTTON_COUNT; i++)
        {
            buttons[i].halign = TextBox.ALIGN_CENTER;
            buttons[i].set_unknownE4(true, true);
        }
        time = -2.0;

        versionText = (TextControl?)Win3D_CreateWindow("Version", "TextControl", this, 0);
        if (versionText != null)
        {
            versionText.init("Normal", new Vector(0.32f, -0.35f, -1.0f), null, 0.25f, height, 1.0f, 0, 1, 0, false);
            string format = "";
            LoadResourceString(1271, ref format, 256);
            ushort hiword = (ushort)(clientVersion >> 16);
            string version = Text.Fit(CFormat.Swprintf(format, (int)(byte)(hiword >> 8), hiword & 0xFF), 255);
            versionText.handle_message(TEXT_SET_TEXT, version, 0);
        }
        ((Event.Handler)this).add(USER_CANCEL);
    }

    public virtual bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return false;
        }
        NN_Exit_Open(false);
        return true;
    }

    public int selection;
    public TextMsgButton[] buttons = Arrays.New<TextMsgButton>(5);
    public Win3D?[] frames = new Win3D?[5];
    public TextControl? versionText;
    public NetworkAlive network = new();
    public uint interval;
    public uint lastCheck;
    public double time;
    public int pending;
    public bool closing;
    public int closeFrames;

    protected override void Destruct()
    {
        network.Delete();
        for (int i = BUTTON_COUNT - 1; i >= 0; i--)
        {
            buttons[i].Delete();
        }
        Event.Handler.Destruct(this);
        base.Destruct();
    }
}

public delegate bool CharacterCompare(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b);

public partial class PageCharacterSelect : UIPage.MasterWin
{
    public partial class CharRowData : UIFastTable.RefCounter
    {
        public CharRowData(in CHARACTER_ID id)
        {
            this.id = id;
        }

        public CHARACTER_ID id = new();
    }

    public const int COLUMN_NAME = 0;
    public const int COLUMN_UNKNOWN270 = 1;
    public const int COLUMN_UNKNOWN234 = 2;
    public const int COLUMN_SHIP = 3;
    public const int COLUMN_SYSTEM = 4;
    public const int COLUMN_COUNT = 5;

    public PageCharacterSelect() : base(null)
    {
        desc = loader.get_page();
        gone = false;
        loadNow = false;
        next = INTRO_NONE;
        sortColumn = 0;
        global::System.Array.Clear(ascending);
        first = 0;
        motdVersion = 0;
        character = noCharacter;
    }

    public override void on_close()
    {
        ((Event.Handler)this).remove(USER_CANCEL);
        if (table.ToT() != null)
        {
            table.Arrow().get_state(tableState);
            SaveTableState(tableState, "CharacterTable");
            table.Arrow().get_context().destroy_image(sortImage);
            table.Arrow().get_context().destroy_image(sortImageAscending);
        }
        base.on_close();
        table.CopyFrom(null);
        scroll.CopyFrom(null);
        loadCharacter.CopyFrom(null);
        newCharacter.CopyFrom(null);
        deleteCharacter.CopyFrom(null);
        back.CopyFrom(null);
        mainMenu.CopyFrom(null);
        characterBox.CopyFrom(null);
        motdBox.CopyFrom(null);
        serverDetailsBox.CopyFrom(null);
        title.CopyFrom(null);
        serverDetails.CopyFrom(null);
        motd.CopyFrom(null);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, 0);
        next = INTRO_NONE;
        table.CopyFrom(find("CharacterTable"));
        scroll.CopyFrom(find("CharacterScroll"));
        loadCharacter.CopyFrom(find("LoadCharacter"));
        newCharacter.CopyFrom(find("NewCharacter"));
        deleteCharacter.CopyFrom(find("DeleteCharacter"));
        back.CopyFrom(find("Back"));
        mainMenu.CopyFrom(find("MainMenu"));
        characterBox.CopyFrom(find("CharacterBox"));
        motdBox.CopyFrom(find("MOTDBox"));
        serverDetailsBox.CopyFrom(find("ServerDetailsBox"));
        title.CopyFrom(find("Title"));
        serverDetails.CopyFrom(find("ServerDetails"));
        motd.CopyFrom(find("MOTD"));
        loading = false;
        ((Event.Handler)this).add(USER_CANCEL);

        table.Arrow().set_tip_mode(UIFastTable.TIP_CELL);
        table.Arrow().set_has_tip(true);
        sortImage = table.Arrow().get_context().create_image("interface\\intro\\images\\uppip.bmp");
        sortImageAscending = table.Arrow().get_context().create_image("interface\\intro\\images\\DownPip.bmp");
        for (int i = 0; i < COLUMN_COUNT; i++)
        {
            headers[i].nodes.clear();
            ReadInfocard(characterHeadings[i], headers[i]);
            ascending[i] = true;
            ToolTipInfo? tip = table.Arrow().get_cell_tip(0, (uint)i);
            if (tip != null)
            {
                tip.ids = characterTips[i];
            }
        }
        nameHeading.nodes.clear();
        RichText_ReadInfocard(1833, nameHeading);
        descriptionHeading.nodes.clear();
        RichText_ReadInfocard(1860, descriptionHeading);
        passwordText.nodes.clear();
        RichText_ReadInfocard(1872, passwordText);
        noNewPlayersText.nodes.clear();
        RichText_ReadInfocard(1871, noNewPlayersText);
        titleText.nodes.clear();
        ReadInfocard(0x6004E, titleText);
        motdHeading.nodes.clear();
        ReadInfocard(0x60007, motdHeading);
        notesHeading.nodes.clear();
        ReadInfocard(0x6007C, notesHeading);

        table.Arrow().set_line_color(colorLightBlueAlpha);
        table.Arrow().set_grab_distance(0.004f);
        table.Arrow().set_resizable(false, true);
        table.Arrow().set_single_line(true);
        table.Arrow().set_header_rows(1);
        table.Arrow().set_border(false, false, false, true);
        table.Arrow().set_selection_bar(false);
        scroll.Arrow().set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_range(0.0f, (float)(table.Arrow().get_row_count() - 1));
        scroll.Arrow().set_page((float)(table.Arrow().get_row_count() - 1));
        scroll.Arrow().set_step(1.0f);
        scroll.Arrow().set_pos(0.0f);
        serverDetails.Arrow().set_auto_scroll_bar(true);
        motd.Arrow().set_auto_scroll_bar(true);
        motdVersion = 0;
        update_motd();

        if (!LoadTableState(tableState, "CharacterTable"))
        {
            table.Arrow().get_state(tableState);
            for (int i = 0; i < COLUMN_COUNT; i++)
            {
                tableState.columns[i] = characterColumns[i];
            }
        }
        table.Arrow().set_state(tableState);

        title.Arrow().clear();
        title.Arrow().append(new StyleNode(RICHTEXT_TITLE_STYLE));
        title.Arrow().append(new RDLRefNode(titleText));

        selected = noCharacter;
        show_headings();

        show_server(loginMgr.GetServer());

        loginMgr.LoadNewCharacters();
        if (loginMgr.RequestCharacters() == ANSWER_RECEIVED)
        {
            fill();
        }
        newCharacter.Arrow().show();
        loadCharacter.Arrow().show();
        deleteCharacter.Arrow().show();
        update_buttons();

        time = -1.0;
        closing = false;
        choice = unchecked((uint)-1);
        loadCharacter.Arrow().set_frozen(true);
        newCharacter.Arrow().set_frozen(true);
        deleteCharacter.Arrow().set_frozen(true);
        back.Arrow().set_frozen(true);
        mainMenu.Arrow().set_frozen(true);
        serverDetails.Arrow().hide();
        motd.Arrow().hide();
        title.Arrow().hide();
        table.Arrow().hide();
        scroll.Arrow().hide();
        characterBoxPos = characterBox.Arrow().transform.Translation;
        motdBoxPos = motdBox.Arrow().transform.Translation;
        serverDetailsBoxPos = serverDetailsBox.Arrow().transform.Translation;
        return true;
    }

    public void set_cell(uint row, uint column, RenderDisplayList? list, bool active, bool isSelected)
    {
        SetTableCell(table.ToT(), row, column, list, active, isSelected, sortColumn, ascending[column], sortImage,
            sortImageAscending);
    }

    public void show_headings()
    {
        if (table.Arrow().columns.size() == COLUMN_COUNT)
        {
            for (uint column = 0; column < COLUMN_COUNT; column++)
            {
                set_cell(0, column, headers[column], false, false);
            }
            table.Arrow().get_row(0).highlight = false;
        }
    }

    public void show_server(ServerInfo server)
    {
        serverDetails.Arrow().clear();
        serverDetails.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        serverDetails.Arrow().append(new RDLRefNode(nameHeading));
        serverDetails.Arrow().append(new ParagraphNode());
        serverDetails.Arrow().append(new JustifyNode(JUSTIFY_LEFT));
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
        serverDetails.Arrow().append(new TextNode(server.name, -1));
        serverDetails.Arrow().append(new ParagraphNode());
        serverDetails.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        serverDetails.Arrow().append(new RDLRefNode(descriptionHeading));
        serverDetails.Arrow().append(new ParagraphNode());
        serverDetails.Arrow().append(new JustifyNode(JUSTIFY_LEFT));
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
        RenderDisplayList description = new();
        RichText_ReadText(server.description, (uint)server.description.Length, description, false);
        serverDetails.Arrow().append(description);
        serverDetails.Arrow().append(new ParagraphNode());
        if (!server.allowNewPlayers || server.password)
        {
            serverDetails.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
            serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
            serverDetails.Arrow().append(new RDLRefNode(notesHeading));
            serverDetails.Arrow().append(new ParagraphNode());
            serverDetails.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
            serverDetails.Arrow().append(new JustifyNode(JUSTIFY_LEFT));
            if (!server.allowNewPlayers)
            {
                serverDetails.Arrow().append(new RDLRefNode(noNewPlayersText));
                serverDetails.Arrow().append(new ParagraphNode());
            }
            if (server.password)
            {
                serverDetails.Arrow().append(new RDLRefNode(passwordText));
                serverDetails.Arrow().append(new ParagraphNode());
            }
        }
    }

    public void fill()
    {
        table.Arrow().clear_selection();
        int count = loginMgr.GetCharacterCount();
        int rows = (int)table.Arrow().get_row_count();
        scroll.Arrow().set_range(0.0f, (float)count);
        int page = rows - 1;
        scroll.Arrow().set_page((float)page);
        scroll.Arrow().set_step(1.0f);
        first = FloatToInt(scroll.Arrow().get_pos());
        if (count > page)
        {
            scroll.Arrow().show();
        }
        else
        {
            scroll.Arrow().hide();
        }

        StdVector<CCharacterSet.CharacterInfo?> characters = new(count);
        for (int i = 0; i < count; i++)
        {
            characters[i] = loginMgr.GetCharacter(i);
        }

        if (count != 0)
        {
            bool up = ascending[sortColumn];
            Std.sort(characters.begin(), characters.end(), (CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b) =>
            {
                int order = 0;
                switch (sortColumn)
                {
                    case COLUMN_NAME:
                        order = CompareCharacterNames(a, b);
                        break;
                    case COLUMN_UNKNOWN270:
                        order = CompareCharacterValues(a.unknown270, b.unknown270);
                        break;
                    case COLUMN_UNKNOWN234:
                        order = CompareCharacterValues(a.unknown234, b.unknown234);
                        break;
                    case COLUMN_SHIP:
                        order = CompareCharacterShips(a, b);
                        break;
                    case COLUMN_SYSTEM:
                        order = CompareCharacterSystems(a, b);
                        break;
                }
                return up ? order < 0 : order > 0;
            });
        }
        else
        {
            selected = noCharacter;
        }

        int row = 1;
        for (int i = first; i < count; i++)
        {
            if (row >= rows)
            {
                return;
            }
            CCharacterSet.CharacterInfo? info = characters[i];
            if (info != null)
            {
                set_row((uint)row, info);
                if (info.id == selected && !info.inUse)
                {
                    table.Arrow().select((uint)row);
                }
            }
            row++;
        }
        for (; row < rows; row++)
        {
            clear_row((uint)row);
            table.Arrow().get_row((uint)row).selectable = false;
            table.Arrow().get_row((uint)row).highlight = false;
        }
    }

    public void set_text(uint row, uint column, string? text, bool active, bool isSelected)
    {
        RenderDisplayList list = TextList(text);
        set_cell(row, column, list, active, isSelected);
    }

    public void set_row(uint row, CCharacterSet.CharacterInfo? info)
    {
        bool active = !info.inUse;
        bool isSelected = active && info.id == selected;
        set_text(row, COLUMN_NAME, info.name, active, isSelected);
        set_text(row, COLUMN_UNKNOWN234, CFormat.Swprintf("%d", (int)info.unknown234), active, isSelected);
        set_text(row, COLUMN_UNKNOWN270, CFormat.Swprintf("%u", info.unknown270), active, isSelected);
        set_cell(row, COLUMN_SHIP, Chat_GetShipName(info.unknown230), active, isSelected);
        set_cell(row, COLUMN_SYSTEM, Chat_GetSystemName(info.unknown260), active, isSelected);

        UIFastTable.Row rowInfo = table.Arrow().get_row(row);
        rowInfo.selectable = active;
        rowInfo.highlight = active;
        PageCharacterSelect.CharRowData data = new(info.id);
        rowInfo.data.CopyFrom(data);
        data.release();
    }

    public PageCharacterSelect.CharRowData? row_data(uint row)
    {
        return (PageCharacterSelect.CharRowData?)table.Arrow().get_row(row).data.ptr;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            switch (arg1.Value)
            {
                case PAGE_BUTTON_MAIN_MENU:
                    close();
                    choice = unchecked((uint)-2);
                    return true;

                case PAGE_BUTTON_BACK:
                    close();
                    choice = unchecked((uint)-1);
                    return true;

                case PAGE_BUTTON_NEW:
                    close();
                    choice = 2;
                    return true;

                case PAGE_BUTTON_LOAD:
                    close();
                    choice = 1;
                    return true;

                case PAGE_BUTTON_DELETE:
                {
                    uint row = 0;
                    if (table.Arrow().get_selection(ref row))
                    {
                        PageCharacterSelect.CharRowData? data = row_data(row);
                        if (data != null)
                        {
                            LoadSave_ConfirmDelete(this, loginMgr.FindCharacter(data.id).name, null);
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case TABLE_SELECTED:
                if (arg1 != MsgArg.Of(table.ToT()))
                {
                    break;
                }
                select_row();
                return true;

            case CONFIRM_ANSWERED:
                if (arg1 == 0)
                {
                    handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_CANCELLED, 0);
                }
                else if (arg1 == 1)
                {
                    uint row = 0;
                    if (!table.Arrow().get_selection(ref row))
                    {
                        return true;
                    }
                    CHARACTER_ID id = row_data(row).id;
                    int result = loginMgr.DestroyCharacter(id);
                    if (result == ANSWER_RECEIVED)
                    {
                        table.Arrow().clear_selection();
                        selected = noCharacter;
                    }
                    else if (result == ANSWER_CANCELLED)
                    {
                        next = INTRO_SERVERS;
                    }
                    else
                    {
                        NN_GeneralDialogs_ShowError(1851, false, null);
                        loginMgr.LoadNewCharacters();
                        result = loginMgr.RequestCharacters();
                        if (result != ANSWER_RECEIVED)
                        {
                            if (result != ANSWER_CANCELLED)
                            {
                                NN_GeneralDialogs_ShowError(1852, false, null);
                            }
                            next = INTRO_SERVERS;
                        }
                    }
                    fill();
                    update_buttons();
                }
                return true;

            case TABLE_CLICKED:
                if (arg1 == MsgArg.Of(table.ToT()))
                {
                    uint column = (uint)(arg2.Value & 0xFFFF);
                    if ((arg2.Value & 0xFFFF0000) == 0 && column < COLUMN_COUNT)
                    {
                        if (column == sortColumn)
                        {
                            ascending[sortColumn] = !ascending[sortColumn];
                        }
                        else
                        {
                            sortColumn = column;
                        }
                        for (uint i = 0; i < COLUMN_COUNT; i++)
                        {
                            set_cell(0, i, headers[i], false, false);
                        }
                        table.Arrow().get_row(0).highlight = false;
                        fill();
                        return true;
                    }
                }
                break;

            case SCROLL_MOVED:
                fill();
                return true;

            case TABLE_DOUBLECLICKED:
                if (arg1 == MsgArg.Of(table.ToT()))
                {
                    close();
                    choice = 1;
                    return true;
                }
                break;
        }
        return false;
    }

    public void select_row()
    {
        CHARACTER_ID old = selected;
        selected = noCharacter;
        uint row = 0;
        if (table.Arrow().get_selection(ref row))
        {
            PageCharacterSelect.CharRowData? data = row_data(row);
            if (data != null)
            {
                selected = data.id;
                CCharacterSet.CharacterInfo? newInfo = null;
                CCharacterSet.CharacterInfo? oldInfo = null;
                int count = loginMgr.GetCharacterCount();
                for (int i = 0; i < count && (newInfo == null || oldInfo == null); i++)
                {
                    CCharacterSet.CharacterInfo? info = loginMgr.GetCharacter(i);
                    if (info.id == selected)
                    {
                        newInfo = info;
                    }
                    if (info.id == old)
                    {
                        oldInfo = info;
                    }
                }
                if (newInfo != null)
                {
                    set_row(row, newInfo);
                }
                if (oldInfo != null)
                {
                    for (uint r = 1; r < table.Arrow().get_row_count(); r++)
                    {
                        PageCharacterSelect.CharRowData? rowData = row_data(r);
                        if (rowData != null && rowData.id == old)
                        {
                            set_row(r, oldInfo);
                            break;
                        }
                    }
                }
            }
        }
        update_buttons();
    }

    public void hide_tips()
    {
        loadCharacter.Arrow().set_has_tip(false);
        newCharacter.Arrow().set_has_tip(false);
        deleteCharacter.Arrow().set_has_tip(false);
        back.Arrow().set_has_tip(false);
        mainMenu.Arrow().set_has_tip(false);
        serverDetails.Arrow().set_has_tip(false);
        motd.Arrow().set_has_tip(false);
    }

    public void show_tips()
    {
        loadCharacter.Arrow().set_has_tip(true);
        loadCharacter.Arrow().get_tool_tip().ids = 2773;
        newCharacter.Arrow().set_has_tip(true);
        newCharacter.Arrow().get_tool_tip().ids = 2774;
        deleteCharacter.Arrow().set_has_tip(true);
        deleteCharacter.Arrow().get_tool_tip().ids = 2775;
        back.Arrow().set_has_tip(true);
        back.Arrow().get_tool_tip().ids = 2772;
        mainMenu.Arrow().set_has_tip(true);
        mainMenu.Arrow().get_tool_tip().ids = 2758;
        serverDetails.Arrow().set_has_tip(true);
        serverDetails.Arrow().get_tool_tip().ids = 2760;
        motd.Arrow().set_has_tip(true);
        motd.Arrow().get_tool_tip().ids = 2788;
    }

    public void clear_row(uint row)
    {
        for (uint column = 0; column < table.Arrow().get_column_count(); column++)
        {
            table.Arrow().clear_cell(row, column);
        }
        UIFastTable.Row? rowInfo = table.Arrow().get_row(row);
        if (rowInfo != null)
        {
            rowInfo.data.CopyFrom(null);
        }
    }

    public void update_buttons()
    {
        bool any = selected != noCharacter;
        loadCharacter.Arrow().active = any;
        deleteCharacter.Arrow().active = any;
        loadCharacter.Arrow().enabled = any;
        deleteCharacter.Arrow().enabled = any;

        bool room = loginMgr.GetCharacterCount() < 5;
        newCharacter.Arrow().active = room;
        newCharacter.Arrow().enabled = room;
    }

    public override bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return base.handle(@event);
        }

        if (!closing)
        {
            ListServer_Disconnect();
            if (!ListServer_Join(clientConfig.ini_file))
            {
                loginMgr.Reset();
                next = INTRO_MULTIPLAYER;
            }
            else
            {
                next = INTRO_SERVERS;
            }
        }
        return true;
    }

    public void slide()
    {
        Vector right = new((float)time, 0.0f, 0.0f);
        Vector left = new((float)(-time), 0.0f, 0.0f);
        Vector up = new(0.0f, (float)time, 0.0f);
        SetOffset(loadCharacter.ToT(), right);
        SetOffset(newCharacter.ToT(), right);
        SetOffset(deleteCharacter.ToT(), right);
        SetOffset(back.ToT(), right);
        SetOffset(mainMenu.ToT(), right);
        characterBox.Arrow().move_to(characterBoxPos + left * 1.2f);
        motdBox.Arrow().move_to(motdBoxPos + up);
        serverDetailsBox.Arrow().move_to(serverDetailsBoxPos + right * 1.2f);
    }

    public override void update()
    {
        update_motd();
        update_Own();

        if (time < 1.0 && !closing)
        {
            SlideIn(ref time, 1.3);
            if (time < 0.0)
            {
                slide();
            }
            else if (time > 0.0)
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                SetOffset(loadCharacter.ToT(), none);
                SetOffset(newCharacter.ToT(), none);
                SetOffset(deleteCharacter.ToT(), none);
                SetOffset(back.ToT(), none);
                SetOffset(mainMenu.ToT(), none);
                characterBox.Arrow().move_to(characterBoxPos);
                motdBox.Arrow().move_to(motdBoxPos);
                serverDetailsBox.Arrow().move_to(serverDetailsBoxPos);
                loadCharacter.Arrow().set_frozen(false);
                newCharacter.Arrow().set_frozen(false);
                deleteCharacter.Arrow().set_frozen(false);
                back.Arrow().set_frozen(false);
                mainMenu.Arrow().set_frozen(false);
                serverDetails.Arrow().show();
                motd.Arrow().show();
                title.Arrow().show();
                table.Arrow().show();
                if (loginMgr.GetCharacterCount() > (int)(table.Arrow().get_row_count() - 1))
                {
                    scroll.Arrow().show();
                }
                else
                {
                    scroll.Arrow().hide();
                }
                show_tips();
                time = 2.0;
            }
            if (time > -0.5 && time < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        else if (closing)
        {
            time -= Timing_GetDelta() * 1.5;
            if (time > -0.9)
            {
                slide();
            }
            else
            {
                loadCharacter.Arrow().hide();
                newCharacter.Arrow().hide();
                deleteCharacter.Arrow().hide();
                back.Arrow().hide();
                mainMenu.Arrow().hide();
                serverDetails.Arrow().hide();
                motd.Arrow().hide();
                title.Arrow().hide();
                characterBox.Arrow().hide();
                motdBox.Arrow().hide();
                serverDetailsBox.Arrow().hide();
                closing = false;
                switch (choice)
                {
                    case unchecked((uint)-2):
                        ListServer_Disconnect();
                        next = INTRO_MENU;
                        break;

                    case 2:
                    {
                        createCharacter.info = default;
                        createCharacter.faction = 0;
                        createCharacter.faction = 0;
                        NewChar.Faction from = loginMgr.GetNewCharacters()[createCharacter.faction];
                        createCharacter.info.nickName = from.id;
                        createCharacter.info.@base = from.bases.begin().Value;
                        createCharacter.info.package = from.packages.begin().Value;
                        createCharacter.info.pilot = from.pilots.begin().Value;
                        next = INTRO_NEW_CHARACTER;
                        break;
                    }

                    case 1:
                        gone = true;
                        break;

                    default:
                        ListServer_Disconnect();
                        next = INTRO_MULTIPLAYER;
                        break;
                }
            }
        }

        if (loadNow)
        {
            loadNow = false;
            gone = false;
            if (!loading)
            {
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                uint row = 0;
                if (table.Arrow().get_selection(ref row))
                {
                    PageCharacterSelect.CharRowData? data = row_data(row);
                    if (data != null)
                    {
                        loading = true;
                        selected = data.id;
                        next = INTRO_START_GAME;
                        if (selected != character)
                        {
                            Chat_Reset();
                        }
                        character = selected;
                    }
                }
            }
        }
    }

    public void update_motd()
    {
        int version = Chat_GetMotdVersion();
        if (version == motdVersion)
        {
            return;
        }

        motdVersion = version;
        motd.Arrow().clear();
        motd.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
        motd.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        motd.Arrow().append(new RDLRefNode(motdHeading));
        motd.Arrow().append(new ParagraphNode());
        motd.Arrow().append(new JustifyNode(JUSTIFY_LEFT));
        motd.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
        motd.Arrow().append(Chat_GetMotd());
    }

    public void close()
    {
        closing = true;
        time = 0.0;
        loadCharacter.Arrow().enabled = false;
        newCharacter.Arrow().enabled = false;
        deleteCharacter.Arrow().enabled = false;
        back.Arrow().enabled = false;
        mainMenu.Arrow().enabled = false;
        loadCharacter.Arrow().set_frozen(true);
        newCharacter.Arrow().set_frozen(true);
        deleteCharacter.Arrow().set_frozen(true);
        back.Arrow().set_frozen(true);
        mainMenu.Arrow().set_frozen(true);
        serverDetails.Arrow().hide();
        motd.Arrow().hide();
        title.Arrow().hide();
        table.Arrow().hide();
        scroll.Arrow().hide();
        InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
        hide_tips();
    }

    public CHARACTER_ID character = new();
    public UIPage.PageLoader loader = new();
    public new int next;
    public UIPage.WinPtr<UIFastTable> table = new();
    public UIPage.WinPtr<UIScroll> scroll = new();
    public UIPage.WinPtr<UITextMsgButton> loadCharacter = new();
    public UIPage.WinPtr<UITextMsgButton> newCharacter = new();
    public UIPage.WinPtr<UITextMsgButton> deleteCharacter = new();
    public UIPage.WinPtr<UITextMsgButton> back = new();
    public UIPage.WinPtr<UITextMsgButton> mainMenu = new();
    public UIPage.WinPtr<Win3D> characterBox = new();
    public UIPage.WinPtr<Win3D> motdBox = new();
    public UIPage.WinPtr<Win3D> serverDetailsBox = new();
    public UIPage.WinPtr<RichTextWin> title = new();
    public UIPage.WinPtr<RichTextWin> serverDetails = new();
    public UIPage.WinPtr<RichTextWin> motd = new();
    public int motdVersion;
    public RenderDisplayList[] headers = Arrays.New<RenderDisplayList>(5);
    public RenderDisplayList titleText = new();
    public RenderDisplayList nameHeading = new();
    public RenderDisplayList descriptionHeading = new();
    public RenderDisplayList passwordText = new();
    public RenderDisplayList noNewPlayersText = new();
    public RenderDisplayList notesHeading = new();
    public RenderDisplayList motdHeading = new();
    public TextRenderContext.Image? sortImage;
    public TextRenderContext.Image? sortImageAscending;
    public uint sortColumn;
    public bool[] ascending = new bool[5];
    public CHARACTER_ID selected = new();
    public bool loading;
    public int first;
    public UITableState tableState = new();
    public Vector characterBoxPos;
    public Vector motdBoxPos;
    public Vector serverDetailsBoxPos;
    public double time;
    public bool closing;
    public uint choice;
    public bool gone;
    public bool loadNow;

    protected override void Destruct()
    {
        motdHeading.Delete();
        notesHeading.Delete();
        noNewPlayersText.Delete();
        passwordText.Delete();
        descriptionHeading.Delete();
        nameHeading.Delete();
        titleText.Delete();
        for (int i = COLUMN_COUNT - 1; i >= 0; i--)
        {
            headers[i].Delete();
        }
        loader.Delete();
        base.Destruct();
    }
}

public partial class CharacterEntry
{
    public CCharacterSet.CharacterInfo? info;
    public string description = "";
    public string time = "";
}

public partial class PageCharacterSelectSingle : UIPage.MasterWin
{
    public const int LINES = 20;

    public PageCharacterSelectSingle() : base(null)
    {
        desc = loader.get_page();
        gone = false;
        loadNow = false;
        next = INTRO_NONE;
        time = 1.0;
        closing = false;
        choice = -1;
    }

    public override void on_close()
    {
        active = false;
        visible = false;
        CloseChildren(this);
        base.on_close();
        ((Event.Handler)this).remove(USER_CANCEL);
        ship.CopyFrom(null);
        loadCharacter.CopyFrom(null);
        deleteCharacter.CopyFrom(null);
        mainMenu.CopyFrom(null);
        money.CopyFrom(null);
        rank.CopyFrom(null);
        location.CopyFrom(null);
        scroll.CopyFrom(null);
        descriptions.CopyFrom(null);
        times.CopyFrom(null);
        moneyLabel.CopyFrom(null);
        rankLabel.CopyFrom(null);
        locationLabel.CopyFrom(null);
        shipLabel.CopyFrom(null);
        title.CopyFrom(null);
    }

    public StdVector<Win3D?> page_windows()
    {
        return new StdVector<Win3D?>(new Win3D?[] { money.ToT(), rank.ToT(), location.ToT(), ship.ToT(), loadCharacter.ToT(),
            deleteCharacter.ToT(), mainMenu.ToT(), scroll.ToT(), descriptions.ToT(), times.ToT(), moneyLabel.ToT(),
            rankLabel.ToT(), locationLabel.ToT(), shipLabel.ToT(), title.ToT() });
    }

    public void show_none()
    {
        RenderDisplayList none = new();
        RichText_Read("-", 1, none, false);
        foreach (RichTextWin? window in new RichTextWin?[] { ship.window, money.window, rank.window, location.window })
        {
            window.clear();
            window.append(new StyleNode(RICHTEXT_LABEL_STYLE));
            window.append(none);
        }
    }

    public static void set_label(RichTextWin? label, RenderDisplayList text, uint ids)
    {
        text.nodes.clear();
        RichText_ReadInfocard(ids, text);
        label.clear();
        label.append(new StyleNode(RICHTEXT_LABEL_STYLE));
        label.append(new RDLRefNode(text));
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, 0);
        next = INTRO_NONE;
        ship.CopyFrom(find("CharacterShip"));
        loadCharacter.CopyFrom(find("LoadCharacter"));
        deleteCharacter.CopyFrom(find("DeleteCharacter"));
        mainMenu.CopyFrom(find("MainMenu"));
        money.CopyFrom(find("CharacterMoney"));
        rank.CopyFrom(find("CharacterRank"));
        location.CopyFrom(find("CharacterLocation"));
        scroll.CopyFrom(find("CharScroll"));
        descriptions.CopyFrom(find("CharSelDesc"));
        times.CopyFrom(find("CharSelTime"));
        moneyLabel.CopyFrom(find("MoneyLabel"));
        rankLabel.CopyFrom(find("RankLabel"));
        locationLabel.CopyFrom(find("LocationLabel"));
        shipLabel.CopyFrom(find("ShipLabel"));
        title.CopyFrom(find("ScreenTitle"));
        ((Event.Handler)this).add(USER_CANCEL);

        scroll.Arrow().set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_page(LINES);
        scroll.Arrow().set_step(1.0f);
        loadCharacter.Arrow().set_outline(false);
        deleteCharacter.Arrow().set_outline(false);
        mainMenu.Arrow().set_outline(false);
        asking = false;
        loading = false;
        time = -2.0;
        loginMgr.LoadNewCharacters();
        if (loginMgr.RequestCharacters() == ANSWER_RECEIVED)
        {
            fill();
        }

        ship.Arrow().clear();
        loadCharacter.Arrow().show();
        deleteCharacter.Arrow().show();
        mainMenu.Arrow().show();
        descriptions.Arrow().frame = false;
        descriptions.Arrow().grid = true;
        times.Arrow().frame = false;
        times.Arrow().grid = true;
        show(null);
        foreach (Win3D? window in page_windows())
        {
            window.hide();
        }

        set_label(moneyLabel.ToT(), moneyText, 1428);
        set_label(rankLabel.ToT(), rankText, 1516);
        set_label(locationLabel.ToT(), locationText, 1427);
        set_label(shipLabel.ToT(), shipText, 1425);
        titleText.nodes.clear();
        RichText_ReadInfocard(1269, titleText);
        title.Arrow().clear();
        title.Arrow().append(new StyleNode(RICHTEXT_TITLE_STYLE));
        title.Arrow().append(new RDLRefNode(titleText));

        show_none();
        descriptions.Arrow().lines = LINES;
        times.Arrow().lines = LINES;
        return true;
    }

    public void update_scroll()
    {
        if (descriptions.Arrow().count - LINES < 1)
        {
            scroll.Arrow().hide();
        }
        else
        {
            scroll.Arrow().show();
        }
    }

    public static void set_value(RichTextWin? window, string? text)
    {
        RenderDisplayList list = new();
        RichText_ReadText(text, (uint)text.Length, list, false);
        window.append(new StyleNode(RICHTEXT_LABEL_STYLE));
        window.append(list);
    }

    public void show(CCharacterSet.CharacterInfo? info)
    {
        if (info == null)
        {
            show_none();
            loadCharacter.Arrow().active = false;
            deleteCharacter.Arrow().active = false;
            loadCharacter.Arrow().enabled = false;
            deleteCharacter.Arrow().enabled = false;
            return;
        }

        string text = Text.Fit(CFormat.Swprintf("%d", (int)info.unknown234), 127);
        money.Arrow().clear();
        set_value(money.ToT(), text);

        text = Text.Fit(CFormat.Swprintf("%d", (int)info.unknown270), 127);
        rank.Arrow().clear();
        set_value(rank.ToT(), text);

        ship.Arrow().clear();
        if (info.unknown230 != 0)
        {
            Archetype.Ship? arch = Archetype.GetShip(info.unknown230);
            if (arch != null)
            {
                string name = "";
                if (LoadResourceString(arch.idsName, ref name, 128) == 0)
                {
                    name = "";
                }
                set_value(ship.ToT(), name);
            }
        }

        Universe.ISystem? system = Universe.get_system(info.unknown260);
        location.Arrow().clear();
        if (system != null)
        {
            WString name = new();
            AssignResource(name, system.get_name());
            string? nameText = name.ToString();
            RichTextWin? window = location.ToT();
            set_value(window, nameText);
        }

        loadCharacter.Arrow().active = true;
        deleteCharacter.Arrow().active = true;
        loadCharacter.Arrow().enabled = true;
        deleteCharacter.Arrow().enabled = true;
    }

    public void close(int choice)
    {
        foreach (Win3D? window in page_windows())
        {
            window.hide();
        }
        foreach (StaticControl? frame in frames)
        {
            frame.show();
        }
        descriptions.Arrow().selectable = false;
        times.Arrow().selectable = false;
        loadCharacter.Arrow().enabled = false;
        deleteCharacter.Arrow().enabled = false;
        mainMenu.Arrow().enabled = false;
        this.choice = choice;
        closing = true;
        time = 0.0;
        InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
    }

    public void set_asking(bool value)
    {
        asking = value;
        foreach (Win3D? window in new Win3D?[] { scroll.ToT(), descriptions.ToT(), times.ToT(), mainMenu.ToT(),
            loadCharacter.ToT(), deleteCharacter.ToT() })
        {
            window.active = !value;
        }
        mainMenu.Arrow().enabled = !value;
        loadCharacter.Arrow().enabled = !value;
        deleteCharacter.Arrow().enabled = !value;
    }

    public CCharacterSet.CharacterInfo? selected_character()
    {
        return descriptions.Arrow().get_value(descriptions.Arrow().selected).AsObject<CCharacterSet.CharacterInfo>();
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            switch (arg1.Value)
            {
                case PAGE_BUTTON_LOAD:
                    if (!closing)
                    {
                        close(1);
                    }
                    return true;

                case PAGE_BUTTON_DELETE:
                    if (asking)
                    {
                        set_asking(false);
                        if (descriptions.Arrow().selected != -1)
                        {
                            CHARACTER_ID id = selected_character().id;
                            delete_character(id);
                        }
                    }
                    else
                    {
                        set_asking(true);
                        if (descriptions.Arrow().selected != -1)
                        {
                            LoadSave_ConfirmDelete(this, LoadSave_GetDescription(selected_character()), null);
                        }
                    }
                    return true;

                case TEXTMSGBUTTON_BACK:
                    if (!closing)
                    {
                        close(0);
                    }
                    return true;

                case PAGE_BUTTON_CANCELLED:
                    if (asking)
                    {
                        set_asking(false);
                    }
                    return false;
            }
            return false;
        }

        switch (command)
        {
            case LISTBOX_CLICKED:
                descriptions.Arrow().set_selected(arg2.AsInt());
                times.Arrow().set_selected(arg2.AsInt());
                show(descriptions.Arrow().get_value(arg2.AsInt()).AsObject<CCharacterSet.CharacterInfo>());
                return false;

            case CONFIRM_ANSWERED:
                if (arg1 == 0)
                {
                    handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_CANCELLED, 0);
                }
                else if (arg1 == 1)
                {
                    handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_DELETE, 0);
                }
                return true;

            case LISTBOX_DOUBLECLICKED:
                if (descriptions.Arrow().selected != -1 && !closing)
                {
                    close(1);
                }
                return true;

            case SCROLL_MOVED:
                descriptions.Arrow().top = FloatToInt(scroll.Arrow().get_pos());
                times.Arrow().top = FloatToInt(scroll.Arrow().get_pos());
                return true;
        }
        return false;
    }

    public void delete_character(in CHARACTER_ID id)
    {
        entries.clear();
        descriptions.Arrow().count = 0;
        times.Arrow().count = 0;
        scroll.Arrow().set_range(0.0f, 0.0f);
        int result = loginMgr.DestroyCharacter(id);
        if (result == ANSWER_RECEIVED)
        {
            descriptions.Arrow().set_selected(-1);
            times.Arrow().set_selected(-1);
            float first = 0;
            float last = 0;
            scroll.Arrow().get_range(ref first, ref last);
            scroll.Arrow().set_range(first, last - 1.0f);
            show(null);
        }
        else if (result == ANSWER_CANCELLED)
        {
            next = INTRO_SERVERS;
        }
        else
        {
            NN_GeneralDialogs_ShowError(1851, false, null);
            time = -2.0;
            loginMgr.LoadNewCharacters();
            result = loginMgr.RequestCharacters();
            if (result != ANSWER_RECEIVED)
            {
                if (result != ANSWER_CANCELLED)
                {
                    NN_GeneralDialogs_ShowError(1852, false, null);
                }
                next = INTRO_SERVERS;
            }
        }
        fill();
    }

    public void fill()
    {
        descriptions.Arrow().count = 0;
        times.Arrow().count = 0;
        scroll.Arrow().set_page(LINES);
        scroll.Arrow().set_step(1.0f);
        scroll.Arrow().show();

        int shown = 0;
        uint count = (uint)loginMgr.GetCharacterCount();
        entries.clear();
        entries.reserve((int)count);
        for (uint i = 0; i < count; i++)
        {
            CCharacterSet.CharacterInfo? info = loginMgr.GetCharacter((int)i);
            if (info == null || info.unknown200)
            {
                continue;
            }

            CharacterEntry entry = new();
            entry.info = info;
            entry.description = LoadSave_GetDescription(info);
            entry.time = filetime_to_wstring(new FILETIME(info.unknown228, info.unknown22C));
            entries.push_back(entry);
            CharacterEntry last = entries.back();
            MsgArg value = MsgArg.Of(last.info);
            descriptions.Arrow().add(last.description, value);
            times.Arrow().add(last.time, value);
            shown++;
        }

        scroll.Arrow().set_range(0.0f, (float)shown);
        scroll.Arrow().set_page(LINES);
        scroll.Arrow().set_step(1.0f);
        scroll.Arrow().set_pos(0.0f);
        update_scroll();
        descriptions.Arrow().top = FloatToInt(scroll.Arrow().get_pos());
        times.Arrow().top = FloatToInt(scroll.Arrow().get_pos());
    }

    public void show_windows()
    {
        foreach (Win3D? window in page_windows())
        {
            if (window != scroll.ToT())
            {
                window.show();
            }
        }
        update_scroll();
    }

    public void slide()
    {
        for (int i = 0; i < 3; i++)
        {
            double x = (2 - i) * 0.1 + time;
            frames[i].move_to(new Vector(x > 0.0 ? 0.0f : (float)x, 0.0f, 0.0f));
        }
    }

    public void slide_boxes()
    {
        bigBox.move_to(new Vector((float)(time * -1.5), 0.0f, 0.0f));
        smallBox.move_to(new Vector(0.0f, (float)time, 0.0f));
    }

    public override void update()
    {
        update_Own();

        int over = -1;
        if (descriptions.Arrow().mouseOver != -1)
        {
            over = descriptions.Arrow().mouseOver;
        }
        if (times.Arrow().mouseOver != -1)
        {
            over = times.Arrow().mouseOver;
        }
        descriptions.Arrow().set_blink_line(over);
        times.Arrow().set_blink_line(over);

        if (time < 1.0 && !closing)
        {
            SlideIn(ref time, 1.3);
            slide();
            if (time > 0.0)
            {
                bigBox.move_to(new Vector(0.0f, 0.0f, 0.0f));
                smallBox.move_to(new Vector(0.0f, 0.0f, 0.0f));
                show_windows();
                foreach (StaticControl? frame in frames)
                {
                    frame.hide();
                }
                time = 2.0;
            }
            else
            {
                slide_boxes();
            }
            if (time > -0.5 && time < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        else if (closing)
        {
            time -= Timing_GetDelta() * 1.5;
            slide();
            if (time < -0.5)
            {
                foreach (StaticControl? frame in frames)
                {
                    frame.hide();
                }
                closing = false;
                if (choice == 1)
                {
                    gone = true;
                }
                else
                {
                    next = INTRO_MENU;
                }
                time = -2.0;
            }
            else
            {
                slide_boxes();
            }
        }

        if (loadNow)
        {
            loadNow = false;
            gone = false;
            if (!loading)
            {
                LoadingScreen_SetClear(true);
                LoadingScreen_Show();
                CCharacterSet.CharacterInfo? info = selected_character();
                if (info != null)
                {
                    loading = true;
                    character = info.id;
                    next = INTRO_START_GAME;
                }
            }
        }
    }

    public override bool handle(int @event)
    {
        if (@event == USER_CANCEL && !closing)
        {
            next = INTRO_MENU;
            return true;
        }
        return base.handle(@event);
    }

    private const string load_FRAME_MODEL = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";

    public bool load(string? file)
    {
        frames[0] = CreateFrame(this, "bImg", load_FRAME_MODEL, new Vector(-0.348f, 0.195f, -1.0f));
        frames[1] = CreateFrame(this, "bImg", load_FRAME_MODEL, new Vector(-0.349f, 0.1105f, -1.0f));
        frames[2] = CreateFrame(this, "bImg", load_FRAME_MODEL, new Vector(-0.349f, 0.03f, -1.0f));
        bigBox = CreateFrame(this, "bigBox", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box.cmp",
            new Vector(0.02f, -0.02f, -0.98f));
        smallBox = CreateFrame(this, "smallBox", "Interface\\LoadSave\\FRONT_infowindow.cmp",
            new Vector(-0.35f, -0.197f, -1.0f));
        return loader.load(file);
    }

    public UIPage.PageLoader loader = new();
    public new int next;
    public UIPage.WinPtr<RichTextWin> money = new();
    public UIPage.WinPtr<RichTextWin> rank = new();
    public UIPage.WinPtr<RichTextWin> location = new();
    public UIPage.WinPtr<RichTextWin> ship = new();
    public UIPage.WinPtr<UITextMsgButton> loadCharacter = new();
    public UIPage.WinPtr<UITextMsgButton> deleteCharacter = new();
    public UIPage.WinPtr<UITextMsgButton> mainMenu = new();
    public UIPage.WinPtr<UIScroll> scroll = new();
    public UIPage.WinPtr<UIListBox> descriptions = new();
    public UIPage.WinPtr<UIListBox> times = new();
    public UIPage.WinPtr<RichTextWin> moneyLabel = new();
    public UIPage.WinPtr<RichTextWin> rankLabel = new();
    public UIPage.WinPtr<RichTextWin> locationLabel = new();
    public UIPage.WinPtr<RichTextWin> shipLabel = new();
    public UIPage.WinPtr<RichTextWin> title = new();
    public StaticControl?[] frames = new StaticControl?[3];
    public StaticControl? bigBox;
    public StaticControl? smallBox;
    public double time;
    public bool closing;
    public int choice;
    public CHARACTER_ID character = new();
    public bool asking;
    public bool loading;
    public RenderDisplayList moneyText = new();
    public RenderDisplayList rankText = new();
    public RenderDisplayList locationText = new();
    public RenderDisplayList shipText = new();
    public RenderDisplayList titleText = new();
    public StdVector<CharacterEntry> entries = new(() => new CharacterEntry());
    public bool gone;
    public bool loadNow;

    protected override void Destruct()
    {
        titleText.Delete();
        shipText.Delete();
        locationText.Delete();
        rankText.Delete();
        moneyText.Delete();
        loader.Delete();
        base.Destruct();
    }
}

public partial class PageServerSelect : UIPage.MasterWin
{
    public partial class ServerRowData : UIFastTable.RefCounter
    {
        public ServerRowData(ServerInfo server)
        {
            this.server = server.Clone();
        }

        public ServerInfo server = new();
    }

    public const int COLUMN_NAME = 0;
    public const int COLUMN_ADDRESS = 1;
    public const int COLUMN_LOGIN = 2;
    public const int COLUMN_PING = 3;
    public const int COLUMN_PLAYERS = 4;
    public const int COLUMN_VERSION = 5;
    public const int COLUMN_LAN = 6;
    public const int COLUMN_MARKS = 7;
    public const int COLUMN_COUNT = 8;

    public const uint NO_SERVER = 0xFFFFFFFF;

    public PageServerSelect() : base(null)
    {
        desc = loader.get_page();
        next = INTRO_NONE;
        first = 0;
        sortColumn = COLUMN_LOGIN;
        selected = NO_SERVER;
        for (int i = 0; i < COLUMN_COUNT; i++)
        {
            ascending[i] = true;
        }
        version = null;
    }

    public override void on_close()
    {
        ((Event.Handler)this).remove(USER_CANCEL);
        if (table.ToT() != null)
        {
            table.Arrow().get_state(tableState);
            SaveTableState(tableState, "ServerTable");
            foreach (TextRenderContext.Image? image in new TextRenderContext.Image?[] { sortImage, sortImageAscending, locked, skull,
                grayLocked, graySkull, blueLocked, blueSkull })
            {
                table.Arrow().get_context().destroy_image(image);
            }
        }
        base.on_close();
        if (version != null)
        {
            version.Delete();
        }
        version = null;
        connect.CopyFrom(null);
        mainMenu.CopyFrom(null);
        setFilter.CopyFrom(null);
        table.CopyFrom(null);
        scroll.CopyFrom(null);
        serverDetails.CopyFrom(null);
        listServerStatus.CopyFrom(null);
        refresh.CopyFrom(null);
        title.CopyFrom(null);
        serverInfoBox.CopyFrom(null);
        serverSelectBox.CopyFrom(null);
        subtitle.CopyFrom(null);
        legend.CopyFrom(null);
        Mouse_SetCursor("Arrow", true);
    }

    public static void read_text(RenderDisplayList list, uint ids, ushort style)
    {
        list.nodes.clear();
        if (style != 0)
        {
            list.nodes.push_back(new RDLNodePtr(new StyleNode(style)));
        }
        ReadInfocard(ids, list);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        if (!base.setup(parent, 0))
        {
            return false;
        }
        filter.minVersion = clientVersion;
        filter.maxVersion = clientVersion;
        selected = NO_SERVER;
        next = INTRO_NONE;
        connect.CopyFrom(find("Connect"));
        mainMenu.CopyFrom(find("MainMenu"));
        setFilter.CopyFrom(find("SetFilter"));
        table.CopyFrom(find("ServerTable"));
        scroll.CopyFrom(find("ServerScroll"));
        serverDetails.CopyFrom(find("ServerDetails"));
        listServerStatus.CopyFrom(find("ListServerStatus"));
        refresh.CopyFrom(find("Refresh"));
        title.CopyFrom(find("Title"));
        serverInfoBox.CopyFrom(find("ServerInfoBox"));
        serverSelectBox.CopyFrom(find("ServerSelectBox"));
        subtitle.CopyFrom(find("SubTitle"));
        legend.CopyFrom(find("Legend"));

        version = (TextControl?)Win3D_CreateWindow("Version", "TextControl", this, 0);
        if (version != null)
        {
            float height = (uint)Font.FindFont("Normal").get_height() * 0.002f;
            version.init("Normal", new Vector(0.32f, -0.35f, -1.0f), null, 0.25f, height, 1.0f, 0, 1, 0, false);
            string format = "";
            LoadResourceString(1271, ref format, 256);
            ushort hiword = (ushort)(clientVersion >> 16);
            string text = Text.Fit(CFormat.Swprintf(format, (int)(byte)(hiword >> 8), hiword & 0xFF), 255);
            version.handle_message(TEXT_SET_TEXT, text, 0);
            version.hide();
        }
        ((Event.Handler)this).add(USER_CANCEL);

        sortImage = table.Arrow().get_context().create_image("interface\\intro\\images\\uppip.bmp");
        sortImageAscending = table.Arrow().get_context().create_image("interface\\intro\\images\\DownPip.bmp");
        locked = table.Arrow().get_context().create_image("interface\\intro\\images\\Locked.bmp");
        skull = table.Arrow().get_context().create_image("interface\\intro\\images\\Skull.bmp");
        grayLocked = table.Arrow().get_context().create_image("interface\\intro\\images\\GrayLocked.bmp");
        graySkull = table.Arrow().get_context().create_image("interface\\intro\\images\\GraySkull.bmp");
        blueLocked = table.Arrow().get_context().create_image("interface\\intro\\images\\BlueLocked.bmp");
        blueSkull = table.Arrow().get_context().create_image("interface\\intro\\images\\BlueSkull.bmp");
        connect.Arrow().get_tool_tip().ids = 2759;
        mainMenu.Arrow().get_tool_tip().ids = 2758;
        setFilter.Arrow().get_tool_tip().ids = 2800;
        serverDetails.Arrow().get_tool_tip().ids = 2760;
        refresh.Arrow().get_tool_tip().ids = 2761;
        table.Arrow().set_tip_mode(UIFastTable.TIP_CELL);

        yesText.nodes.clear();
        RichText_ReadInfocard(1831, yesText);
        noText.nodes.clear();
        RichText_ReadInfocard(1832, noText);
        pingNotAsked.CopyFrom(TextList("????"));
        pingNoAnswer.CopyFrom(TextList("--"));
        detailsHeading.nodes.clear();
        RichText_ReadInfocard(1860, detailsHeading);
        passwordText.nodes.clear();
        RichText_ReadInfocard(1872, passwordText);
        noNewPlayersText.nodes.clear();
        RichText_ReadInfocard(1871, noNewPlayersText);
        read_text(notesHeading, 0x6007C, 0);
        read_text(subtitleText, 0x6007D, RICHTEXT_SUBTITLE_STYLE);
        read_text(titleText, 0x60072, RICHTEXT_TITLE_STYLE);
        read_text(legendSkullText, 0x6007B, 0);
        read_text(legendLockedText, 0x6007A, 0);
        read_text(lanText, 0x601EF, STYLE_DIALOG);
        read_text(internetText, 0x601EE, STYLE_DIALOG);

        for (int i = 0; i < COLUMN_COUNT; i++)
        {
            headers[i].nodes.clear();
            RichText_ReadInfocard(serverHeadings[i], headers[i]);
            ToolTipInfo? tip = table.Arrow().get_cell_tip(0, (uint)i);
            if (tip != null)
            {
                tip.ids = serverTips[i];
            }
        }
        table.Arrow().set_line_color(colorLightBlueAlpha);
        table.Arrow().set_grab_distance(0.004f);
        table.Arrow().set_resizable(false, true);
        table.Arrow().set_single_line(true);
        table.Arrow().set_header_rows(1);
        table.Arrow().set_border(false, false, false, true);
        table.Arrow().set_selection_bar(false);
        table.Arrow().set_margins(2, 2);
        scroll.Arrow().set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
        scroll.Arrow().set_range(0.0f, (float)(table.Arrow().get_row_count() - 1));
        scroll.Arrow().set_page((float)(table.Arrow().get_row_count() - 1));
        scroll.Arrow().set_step(1.0f);
        scroll.Arrow().set_pos(0.0f);
        scroll.Arrow().hide();
        serverDetails.Arrow().set_auto_scroll_bar(true);

        if (!LoadTableState(tableState, "ServerTable"))
        {
            table.Arrow().get_state(tableState);
            for (int i = 0; i < COLUMN_COUNT; i++)
            {
                tableState.columns[i] = serverColumns[i];
            }
        }
        table.Arrow().set_state(tableState);
        show_headings();

        title.Arrow().clear();
        title.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
        title.Arrow().append(new RDLRefNode(titleText));
        subtitle.Arrow().clear();
        subtitle.Arrow().append(new JustifyNode(JUSTIFY_LEFT));
        subtitle.Arrow().append(new RDLRefNode(subtitleText));
        subtitle.Arrow().append(new ParagraphNode());
        subtitle.Arrow().append(useInternet ? internetText : lanText);
        refresh.Arrow().enabled = true;
        clear_rows();

        legend.Arrow().clear();
        legend.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
        legend.Arrow().append(new JustifyNode(JUSTIFY_CENTER));
        legend.Arrow().append(new ImageNode(blueLocked));
        legend.Arrow().append(new RDLRefNode(legendLockedText));
        legend.Arrow().append(new TextNode("                ", -1));
        legend.Arrow().append(new ImageNode(blueSkull));
        legend.Arrow().append(new RDLRefNode(legendSkullText));

        time = -1.5;
        closing = false;
        choice = 0;
        hide_windows();
        freeze_buttons(true);
        serverInfoBoxPos = serverInfoBox.Arrow().transform.Translation;
        serverSelectBoxPos = serverSelectBox.Arrow().transform.Translation;
        clear_details();
        return true;
    }

    public void set_cell(uint row, uint column, RenderDisplayList? list, bool active, bool isSelected)
    {
        SetTableCell(table.ToT(), row, column, list, active, isSelected, sortColumn, ascending[column], sortImage,
            sortImageAscending);
    }

    public void show_headings()
    {
        if (table.Arrow().columns.size() == COLUMN_COUNT)
        {
            for (uint column = 0; column < COLUMN_COUNT; column++)
            {
                set_cell(0, column, headers[column], false, false);
            }
            table.Arrow().get_row(0).highlight = false;
        }
    }

    public void freeze_buttons(bool frozen)
    {
        connect.Arrow().set_frozen(frozen);
        mainMenu.Arrow().set_frozen(frozen);
        setFilter.Arrow().set_frozen(frozen);
        refresh.Arrow().set_frozen(frozen);
    }

    public void hide_windows()
    {
        table.Arrow().hide();
        scroll.Arrow().hide();
        legend.Arrow().hide();
        serverDetails.Arrow().hide();
        title.Arrow().hide();
        subtitle.Arrow().hide();
        listServerStatus.Arrow().hide();
    }

    public void clear_rows()
    {
        int rows = (int)table.Arrow().get_row_count();
        for (int row = 1; row < rows; row++)
        {
            clear_row((uint)row);
            table.Arrow().get_row((uint)row).selectable = false;
            table.Arrow().get_row((uint)row).highlight = false;
        }
        clear_details();
    }

    public void clear_details()
    {
        serverDetails.Arrow().clear();
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        serverDetails.Arrow().append(new RDLRefNode(detailsHeading));
        serverDetails.Arrow().append(new ParagraphNode());
    }

    public void slide()
    {
        Vector right = new((float)time, 0.0f, 0.0f);
        Vector left = new((float)(-time), 0.0f, 0.0f);
        SetOffset(mainMenu.ToT(), right);
        SetOffset(setFilter.ToT(), right);
        SetOffset(connect.ToT(), left);
        SetOffset(refresh.ToT(), left);
        serverInfoBox.Arrow().move_to(serverInfoBoxPos + left);
        serverSelectBox.Arrow().move_to(serverSelectBoxPos + right);
    }

    public override void update()
    {
        if (!(time <= 1.0 && !closing) && !(closing && choice != 0))
        {
            update_list();
        }

        if (time <= 1.0 && !closing)
        {
            SlideIn(ref time, 1.5);
            if (time <= 0.0)
            {
                slide();
            }
            else
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                SetOffset(mainMenu.ToT(), none);
                SetOffset(setFilter.ToT(), none);
                SetOffset(connect.ToT(), none);
                SetOffset(refresh.ToT(), none);
                serverInfoBox.Arrow().move_to(serverInfoBoxPos);
                serverSelectBox.Arrow().move_to(serverSelectBoxPos);
                table.Arrow().show();
                legend.Arrow().show();
                serverDetails.Arrow().show();
                title.Arrow().show();
                subtitle.Arrow().show();
                version.show();
                freeze_buttons(false);
                set_tips(true);
                time = 2.0;
            }
            if (time > -0.8 && time < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        if (closing && choice != 0)
        {
            time -= Timing_GetDelta() * 1.5;
            slide();
            if (time <= -1.5)
            {
                mainMenu.Arrow().hide();
                setFilter.Arrow().hide();
                connect.Arrow().hide();
                refresh.Arrow().hide();
                serverInfoBox.Arrow().hide();
                serverSelectBox.Arrow().hide();
                version.hide();
                if (choice == unchecked((uint)-1))
                {
                    next = INTRO_MENU;
                }
                else if (choice == 1)
                {
                    next = INTRO_LOGIN;
                    LoadingScreen_Show();
                }
                closing = false;
            }
        }

        update_Own();
    }

    public void fill()
    {
        StdVector<ServerInfo?> servers = new();
        global::System.Func<ServerInfo?, ServerInfo?, bool>? compare = null;
        if (sortColumn < COLUMN_COUNT)
        {
            compare = (ascending[sortColumn] ? serverLess[sortColumn] : serverGreater[sortColumn]).Invoke;
        }
        loginMgr.GetServerList(servers, compare, filter);
        table.Arrow().clear_selection();
        int count = servers.size();
        int rows = (int)table.Arrow().get_row_count();
        scroll.Arrow().set_range(0.0f, (float)count);
        int page = rows - 1;
        scroll.Arrow().set_page((float)page);
        scroll.Arrow().set_step(1.0f);
        first = FloatToInt(scroll.Arrow().get_pos());
        if (count > page && !closing)
        {
            scroll.Arrow().show();
        }
        else
        {
            scroll.Arrow().hide();
        }

        int row = 1;
        for (int i = first; i < count && row < rows; i++, row++)
        {
            set_row((uint)row, servers[i]);
            if (servers[i].id == selected)
            {
                table.Arrow().select((uint)row);
            }
        }
        for (; row < rows; row++)
        {
            clear_row((uint)row);
            table.Arrow().get_row((uint)row).selectable = false;
            table.Arrow().get_row((uint)row).highlight = false;
        }
    }

    public void set_text(uint row, uint column, string? text, bool active, bool isSelected)
    {
        RenderDisplayList list = TextList(text);
        set_cell(row, column, list, active, isSelected);
    }

    public void set_ref(uint row, uint column, RenderDisplayList text, bool active, bool isSelected)
    {
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new RDLRefNode(text)));
        set_cell(row, column, list, active, isSelected);
    }

    public void set_row(uint row, ServerInfo? server)
    {
        bool active = server.version == clientVersion;
        bool isSelected = server.id == selected;
        set_text(row, COLUMN_ADDRESS, server.address, active, isSelected);

        if (server.ping == ServerInfo.PING_NOT_ASKED)
        {
            set_ref(row, COLUMN_PING, pingNotAsked, active, isSelected);
        }
        else if (server.ping == ServerInfo.PING_NO_ANSWER)
        {
            set_ref(row, COLUMN_PING, pingNoAnswer, active, isSelected);
        }
        else
        {
            set_text(row, COLUMN_PING, CFormat.Swprintf("%u", server.ping), active, isSelected);
        }

        set_cell(row, COLUMN_LOGIN, loginMgr.HasLogin(server) ? yesText : noText, active, isSelected);
        set_text(row, COLUMN_NAME, server.name, active, isSelected);
        {
            string maxPlayers = CFormat.Swprintf("%u", server.maxPlayers);
            string players = CFormat.Swprintf("%u", server.players) + "/";
            set_text(row, COLUMN_PLAYERS, players + maxPlayers, active, isSelected);
        }

        {
            string minor = CFormat.Swprintf("%d", (ushort)(server.version >> 16) & 0xFF);
            string major = CFormat.Swprintf("%d", (int)(byte)((ushort)(server.version >> 16) >> 8)) + ".";
            string text = major + minor;
            RenderDisplayList list = new();
            if (server.version != clientVersion)
            {
                TextRenderAttributes red = new(false, false, false, 0, 0x1D1DBF);
                list.nodes.push_back(new RDLNodePtr(new TRANode(red, 0xFFFFFF00, 0)));
            }
            list.nodes.push_back(new RDLNodePtr(new TextNode(text, -1)));
            set_cell(row, COLUMN_VERSION, list, active, isSelected);
        }

        set_cell(row, COLUMN_LAN, server.lan ? yesText : noText, active, isSelected);

        {
            RenderDisplayList marks = new();
            if (server.password)
            {
                marks.nodes.push_back(new RDLNodePtr(new ImageNode(isSelected ? locked : active ? blueLocked : grayLocked)));
            }
            if (server.allowPvp)
            {
                marks.nodes.push_back(new RDLNodePtr(new ImageNode(isSelected ? skull : active ? blueSkull : graySkull)));
            }
            set_cell(row, COLUMN_MARKS, marks, active, isSelected);
        }

        UIFastTable.Row? rowInfo = table.Arrow().get_row(row);
        rowInfo.selectable = active;
        rowInfo.highlight = active;
        PageServerSelect.ServerRowData data = new(server);
        rowInfo.data.CopyFrom(data);
        data.release();
    }

    public PageServerSelect.ServerRowData? row_data(uint row)
    {
        return (PageServerSelect.ServerRowData?)table.Arrow().get_row(row).data.ptr;
    }

    public void refresh_servers()
    {
        int rows = (int)table.Arrow().get_row_count();
        for (int row = 1; row < rows; row++)
        {
            clear_row((uint)row);
            table.Arrow().get_row((uint)row).selectable = false;
            table.Arrow().get_row((uint)row).highlight = false;
        }
        clear_details();
        serverDetails.Arrow().set_scroll(0, 0);
        loginMgr.ResetServerLists();
    }

    public bool connect_selected(ref bool connected)
    {
        uint row = 0;
        if (table.Arrow().get_selection(ref row))
        {
            PageServerSelect.ServerRowData? data = row_data(row);
            if (data == null)
            {
                return false;
            }
            connected = connect_to(data.server);
            return true;
        }
        if (selected == NO_SERVER)
        {
            return false;
        }
        ServerInfo? server = loginMgr.FindServer(selected);
        if (server == null)
        {
            return false;
        }
        connected = connect_to(server);
        return true;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            switch (arg1.Value)
            {
                case SERVER_BUTTON_FILTER:
                    set_tips(false);
                    if (!ServerFilterDialog_Run(this, filter))
                    {
                        global::Liberty.Platform.Interop.User32.PostQuitMessage(0);
                        return false;
                    }
                    set_tips(true);
                    fill();
                    return false;

                case SERVER_BUTTON_BACK:
                    close();
                    choice = unchecked((uint)-1);
                    return false;

                case SERVER_BUTTON_REFRESH:
                    refresh_servers();
                    return false;

                case PAGE_BUTTON_LOAD:
                {
                    bool connected = false;
                    if (connect_selected(ref connected) && connected)
                    {
                        close();
                        choice = 1;
                    }
                    return true;
                }
            }
            return false;
        }

        switch (command)
        {
            case TABLE_CLICKED:
                if (arg1 == MsgArg.Of(table.ToT()))
                {
                    uint column = (uint)(arg2.Value & 0xFFFF);
                    if ((arg2.Value & 0xFFFF0000) == 0 && column < COLUMN_COUNT)
                    {
                        if (column == sortColumn)
                        {
                            ascending[sortColumn] = !ascending[sortColumn];
                        }
                        else
                        {
                            sortColumn = column;
                        }
                        for (uint i = 0; i < COLUMN_COUNT; i++)
                        {
                            set_cell(0, i, headers[i], false, false);
                        }
                        table.Arrow().get_row(0).highlight = false;
                        fill();
                        return true;
                    }
                }
                break;

            case TABLE_SELECTED:
                if (arg1 == MsgArg.Of(table.ToT()))
                {
                    clear_details();
                    uint old = selected;
                    selected = NO_SERVER;
                    uint row = 0;
                    if (table.Arrow().get_selection(ref row))
                    {
                        PageServerSelect.ServerRowData? data = row_data(row);
                        if (data != null)
                        {
                            show_details(data.server, data.server.id != old);
                            selected = data.server.id;
                            set_row(row, data.server);
                            refresh_row(old);
                        }
                    }
                    return true;
                }
                break;

            case TABLE_DOUBLECLICKED:
                if (arg1 == MsgArg.Of(table.ToT()))
                {
                    bool connected = false;
                    if (connect_selected(ref connected) && connected)
                    {
                        close();
                        choice = 1;
                    }
                    return true;
                }
                break;

            case PAGE_BUTTON_CANCELLED:
                next = INTRO_MENU;
                Mouse_SetCursor("Arrow", true);
                return true;

            case SCROLL_MOVED:
                fill();
                return true;
        }
        return false;
    }

    public void refresh_row(uint id)
    {
        for (uint r = 1; r < table.Arrow().get_row_count(); r++)
        {
            PageServerSelect.ServerRowData? data = row_data(r);
            if (data != null && data.server.id == id)
            {
                set_row(r, data.server);
                break;
            }
        }
    }

    public void clear_row(uint row)
    {
        for (uint column = 0; column < table.Arrow().get_column_count(); column++)
        {
            table.Arrow().clear_cell(row, column);
        }
        UIFastTable.Row? rowInfo = table.Arrow().get_row(row);
        if (rowInfo != null)
        {
            rowInfo.data.CopyFrom(null);
        }
    }

    public void show_details(ServerInfo? server, bool changed)
    {
        serverDetails.Arrow().clear();
        if (changed)
        {
            int x = 0;
            int y = 0;
            serverDetails.Arrow().get_scroll(ref x, ref y);
            serverDetails.Arrow().set_scroll(x, 0);
        }
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        serverDetails.Arrow().append(new RDLRefNode(detailsHeading));
        serverDetails.Arrow().append(new ParagraphNode());
        serverDetails.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
        RenderDisplayList description = new();
        RichText_ReadText(server.description, (uint)server.description.Length, description, false);
        serverDetails.Arrow().append(description);
        serverDetails.Arrow().append(new ParagraphNode());
        if (!server.allowNewPlayers || server.password)
        {
            serverDetails.Arrow().append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
            serverDetails.Arrow().append(new RDLRefNode(notesHeading));
            serverDetails.Arrow().append(new ParagraphNode());
            serverDetails.Arrow().append(new StyleNode(RICHTEXT_BODY_STYLE));
            if (!server.allowNewPlayers)
            {
                serverDetails.Arrow().append(new RDLRefNode(noNewPlayersText));
                serverDetails.Arrow().append(new ParagraphNode());
            }
            if (server.password)
            {
                serverDetails.Arrow().append(new RDLRefNode(passwordText));
                serverDetails.Arrow().append(new ParagraphNode());
            }
        }
    }

    public void update_list()
    {
        if (loginMgr.UpdateServerLists())
        {
            fill();
        }
        uint row = 0;
        bool any = table.Arrow().get_selection(ref row) || selected != NO_SERVER;
        connect.Arrow().active = any;
        connect.Arrow().enabled = any;
    }

    public void set_tips(bool value)
    {
        table.Arrow().set_has_tip(value);
        connect.Arrow().set_has_tip(value);
        mainMenu.Arrow().set_has_tip(value);
        setFilter.Arrow().set_has_tip(value);
        serverDetails.Arrow().set_has_tip(value);
        legend.Arrow().set_has_tip(false);
        refresh.Arrow().set_has_tip(value);
    }

    public void close()
    {
        closing = true;
        time = 0.0;
        hide_windows();
        version.hide();
        connect.Arrow().enabled = false;
        mainMenu.Arrow().enabled = false;
        setFilter.Arrow().enabled = false;
        refresh.Arrow().enabled = false;
        freeze_buttons(true);
        InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
        set_tips(false);
    }

    public bool connect_to(ServerInfo? server)
    {
        if (!loginMgr.SetServer(server))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/Intro.cpp", 3381,
                "Internal error: invalid server data.\n");
            return false;
        }

        string password = "";
        if (server.password && !NN_GeneralDialogs_PromptText(0x60071, ref password, false, 3400))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/Interface/Intro.cpp", 3388,
                "Password cancelled.\n");
            return false;
        }
        loginMgr.serverPassword = password;
        if (ListServer_Join(clientConfig.ini_file))
        {
            return true;
        }
        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/Interface/Intro.cpp", 3394,
            "Failed to connect to the server.\n");
        return false;
    }

    public override bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return base.handle(@event);
        }
        if (!closing)
        {
            next = INTRO_MENU;
            Mouse_SetCursor("Arrow", true);
        }
        return true;
    }

    public UIPage.PageLoader loader = new();
    public new int next;
    public UIPage.WinPtr<UITextMsgButton> connect = new();
    public UIPage.WinPtr<UITextMsgButton> mainMenu = new();
    public UIPage.WinPtr<UITextMsgButton> setFilter = new();
    public UIPage.WinPtr<UIFastTable> table = new();
    public UIPage.WinPtr<UIScroll> scroll = new();
    public UIPage.WinPtr<RichTextWin> listServerStatus = new();
    public UIPage.WinPtr<RichTextWin> serverDetails = new();
    public UIPage.WinPtr<UITextMsgButton> refresh = new();
    public UIPage.WinPtr<RichTextWin> title = new();
    public UIPage.WinPtr<RichTextWin> subtitle = new();
    public UIPage.WinPtr<Win3D> serverInfoBox = new();
    public UIPage.WinPtr<Win3D> serverSelectBox = new();
    public UIPage.WinPtr<RichTextWin> legend = new();
    public TextControl? version;
    public Vector serverInfoBoxPos;
    public Vector serverSelectBoxPos;
    public double time;
    public bool closing;
    public uint choice;
    public int first;
    public RenderDisplayList[] headers = Arrays.New<RenderDisplayList>(8);
    public RenderDisplayList detailsHeading = new();
    public RenderDisplayList notesHeading = new();
    public RenderDisplayList pingNotAsked = new();
    public RenderDisplayList pingNoAnswer = new();
    public RenderDisplayList yesText = new();
    public RenderDisplayList noText = new();
    public RenderDisplayList passwordText = new();
    public RenderDisplayList noNewPlayersText = new();
    public RenderDisplayList titleText = new();
    public RenderDisplayList subtitleText = new();
    public RenderDisplayList legendSkullText = new();
    public RenderDisplayList legendLockedText = new();
    public RenderDisplayList lanText = new();
    public RenderDisplayList internetText = new();
    public TextRenderContext.Image? sortImage;
    public TextRenderContext.Image? sortImageAscending;
    public TextRenderContext.Image? locked;
    public TextRenderContext.Image? skull;
    public TextRenderContext.Image? grayLocked;
    public TextRenderContext.Image? graySkull;
    public TextRenderContext.Image? blueLocked;
    public TextRenderContext.Image? blueSkull;
    public uint sortColumn;
    public bool[] ascending = new bool[8];
    public ServerFilter filter = new();
    public uint selected;
    public UITableState tableState = new();

    protected override void Destruct()
    {
        internetText.Delete();
        lanText.Delete();
        legendLockedText.Delete();
        legendSkullText.Delete();
        subtitleText.Delete();
        titleText.Delete();
        noNewPlayersText.Delete();
        passwordText.Delete();
        noText.Delete();
        yesText.Delete();
        pingNoAnswer.Delete();
        pingNotAsked.Delete();
        notesHeading.Delete();
        detailsHeading.Delete();
        for (int i = COLUMN_COUNT - 1; i >= 0; i--)
        {
            headers[i].Delete();
        }
        loader.Delete();
        base.Destruct();
    }
}

public partial class PageAccountSelect : UIPage.MasterWin
{
    public PageAccountSelect() : base(null)
    {
        desc = loader.get_page();
        next = INTRO_NONE;
    }

    public override void on_close()
    {
        ((Event.Handler)this).remove(USER_CANCEL);
        base.on_close();
        accountID.CopyFrom(null);
        selectServer.CopyFrom(null);
        back.CopyFrom(null);
        explain.CopyFrom(null);
        accountBox.CopyFrom(null);
    }

    private const string setup_keyChars = "0123456789-ABCDEF";

    public override bool setup(Win3D? parent, MsgArg param)
    {
        if (!base.setup(parent, 0))
        {
            return false;
        }
        next = INTRO_NONE;
        accountID.CopyFrom(find("AccountID"));
        selectServer.CopyFrom(find("SelectServer"));
        back.CopyFrom(find("Back"));
        explain.CopyFrom(find("Explain"));
        accountBox.CopyFrom(find("AccountBoxShort"));
        accountID.Arrow().get_tool_tip().ids = 2762;
        selectServer.Arrow().get_tool_tip().ids = 2766;
        back.Arrow().get_tool_tip().ids = 2758;
        ((Event.Handler)this).add(USER_CANCEL);

        explainText.nodes.clear();
        explainText.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        ReadInfocard(0x60005, explainText);

        accountID.Arrow().set_use_style(true);
        accountID.Arrow().set_ime(false);
        accountID.Arrow().get_style().nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        accountID.Arrow().get_prefix().nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
        accountID.Arrow().get_prefix().nodes.push_back(new RDLNodePtr(new TextNode(" ", -1)));
        accountID.Arrow().set_max_length(40);
        accountID.Arrow().set_outline(true);
        accountID.Arrow().set_outline_color(colorLightBlueAlpha);
        accountID.Arrow().set_vertical_align(RICHTEXT_ALIGN_CENTER);
        accountID.Arrow().add_invalid_chars(setup_keyChars, setup_keyChars.Length + 1);
        accountID.Arrow().set_replacement('-');
        accountID.Arrow().set_case_mode(RICHTEXT_CASE_UPPER);
        accountID.Arrow().set_whitelist(true);

        explain.Arrow().clear();
        explain.Arrow().append(new RDLRefNode(explainText));
        explain.Arrow().set_auto_scroll_bar(true);

        string key = "";
        if (CPlayerAccount.GenerateTextKey(ref key))
        {
            string text = key;
            accountID.Arrow().set_text(text, in global::System.Runtime.CompilerServices.Unsafe.NullRef<RGBA>());
        }
        accountID.Arrow().focus();

        time = -1.5;
        closing = false;
        choice = 0;
        back.Arrow().set_frozen(true);
        selectServer.Arrow().set_frozen(true);
        accountID.Arrow().hide();
        explain.Arrow().hide();
        accountBoxPos = accountBox.Arrow().transform.Translation;
        return true;
    }

    public void slide()
    {
        Vector right = new((float)time, 0.0f, 0.0f);
        Vector left = new((float)(-time), 0.0f, 0.0f);
        Vector up = new(0.0f, (float)time, 0.0f);
        SetOffset(back.ToT(), right);
        SetOffset(selectServer.ToT(), left);
        accountBox.Arrow().move_to(accountBoxPos + up);
    }

    public override void update()
    {
        if (time <= 1.0 && !closing)
        {
            SlideIn(ref time, 1.5);
            if (time < 0.0)
            {
                slide();
            }
            else
            {
                Vector none = new(0.0f, 0.0f, 0.0f);
                SetOffset(back.ToT(), none);
                SetOffset(selectServer.ToT(), none);
                accountBox.Arrow().move_to(accountBoxPos);
                explain.Arrow().show();
                accountID.Arrow().show();
                back.Arrow().set_frozen(false);
                selectServer.Arrow().set_frozen(false);
                set_tips(true);
                time = 2.0;
            }
            if (time > -0.8 && time < -0.1)
            {
                InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
            }
        }
        if (closing && choice != 0)
        {
            time -= Timing_GetDelta() * 1.5;
            slide();
            if (time <= -0.9)
            {
                back.Arrow().hide();
                explain.Arrow().hide();
                selectServer.Arrow().hide();
                accountID.Arrow().hide();
                accountBox.Arrow().hide();
                if (choice == unchecked((uint)-1))
                {
                    next = INTRO_MENU;
                }
                else if (choice == 1)
                {
                    next = INTRO_SERVERS;
                }
                closing = false;
            }
        }

        update_Own();
    }

    public void close()
    {
        closing = true;
        time = 0.0;
        back.Arrow().enabled = false;
        selectServer.Arrow().enabled = false;
        back.Arrow().set_frozen(true);
        selectServer.Arrow().set_frozen(true);
        accountID.Arrow().hide();
        explain.Arrow().hide();
        InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
        set_tips(false);
    }

    public void accept()
    {
        string text = "";
        accountID.Arrow().get_text(ref text, 41);
        char[] chars = text.ToCharArray();
        for (int p = 0; p < chars.Length && chars[p] != '\0'; p++)
        {
            chars[p] = CRuntime.tolower(chars[p]);
        }
        text = new string(chars);
        string key = CRuntime.FromAnsi(CRuntime.Ansi(text));
        if (CPlayerAccount.SetTextKey(ref key))
        {
            close();
            choice = 1;
        }
        else
        {
            NN_GeneralDialogs_ShowError(1898, false, null);
            choice = 0;
        }
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            switch (arg1.Value)
            {
                case ACCOUNT_BUTTON_SELECT_SERVER:
                    accept();
                    return true;
                case ACCOUNT_BUTTON_BACK:
                    close();
                    choice = unchecked((uint)-1);
                    return true;
            }
            return false;
        }
        switch (command)
        {
            case RICHTEXTEDIT_ENTER:
                accept();
                return true;
            case RICHTEXTEDIT_CANCEL:
                close();
                choice = unchecked((uint)-1);
                return true;
        }
        return false;
    }

    public void set_tips(bool value)
    {
        accountID.Arrow().set_has_tip(value);
        selectServer.Arrow().set_has_tip(value);
        back.Arrow().set_has_tip(value);
    }

    public override bool handle(int @event)
    {
        if (@event != USER_CANCEL)
        {
            return base.handle(@event);
        }
        close();
        choice = unchecked((uint)-1);
        return true;
    }

    public UIPage.PageLoader loader = new();
    public new int next;
    public double time;
    public bool closing;
    public uint choice;
    public Vector accountBoxPos;
    public UIPage.WinPtr<UITextEdit> accountID = new();
    public UIPage.WinPtr<UITextMsgButton> selectServer = new();
    public UIPage.WinPtr<UITextMsgButton> back = new();
    public UIPage.WinPtr<UIRichTextWin> explain = new();
    public UIPage.WinPtr<Win3D> accountBox = new();
    public RenderDisplayList explainText = new();

    protected override void Destruct()
    {
        explainText.Delete();
        loader.Delete();
        base.Destruct();
    }
}

public partial class PageOptions : UIPage.MasterWin
{
    public PageOptions() : base(null)
    {
        next = INTRO_NONE;
        preferences = null;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, 0);
        next = INTRO_NONE;
        preferences = (NN_Preferences?)Win3D_CreateWindow("NN_Preferences", "NN_Preferences", null, 1).as_control();
        return true;
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            if (arg1 != TEXTMSGBUTTON_BACK)
            {
                return false;
            }
            next = INTRO_MENU;
            return true;
        }
        return command == LISTBOX_DOUBLECLICKED;
    }

    public bool is_done()
    {
        if (preferences != null && preferences.closed)
        {
            Win3D_Destroy(preferences);
            preferences = null;
            return true;
        }
        return preferences == null || next != INTRO_NONE;
    }

    public int get_next()
    {
        if (preferences == null || preferences.closed)
        {
            return INTRO_MENU;
        }
        return next;
    }

    public UIPage.PageLoader loader = new();
    public new int next;
    public NN_Preferences? preferences;

    protected override void Destruct()
    {
        loader.Delete();
        base.Destruct();
    }
}

public partial class IntroFocus : IEnvironment
{
    public override bool key_message(uint window, uint message, uint wParam, uint lParam)
    {
        return false;
    }

    public override bool unknown04(uint window, uint message, uint wParam)
    {
        return false;
    }

    public override bool mouse_move(uint window, uint wParam, uint lParam)
    {
        return false;
    }

    public override bool mouse_button(uint window, uint message, uint wParam, uint lParam)
    {
        return false;
    }

    public override bool mouse_wheel(uint window, uint wParam, uint lParam)
    {
        return false;
    }

    public override void mouse_leave()
    {
    }

    public override void unknown18(uint unknown)
    {
    }

    public override int get_type()
    {
        return 2;
    }

    public override void init()
    {
    }

    public override void shutdown()
    {
    }

    public override void unknown28()
    {
    }

    public override void refresh_view(uint width, uint height)
    {
        Support_RefreshView((int)width, (int)height);
    }

    public override bool enter(bool skip_arrival)
    {
        ListServer_Disconnect();
        Player_ClearGroupMission();
        loginMgr.Reset();
        characterSet = false;
        prevState = INTRO_NONE;
        enteredMode = returnMode;
        returnMode = INTRO_RETURN_NONE;
        if (enteredMode == INTRO_RETURN_NONE || enteredMode == INTRO_RETURN_MENU)
        {
            state = INTRO_MENU;
            if (!start_single_player())
            {
                state = INTRO_QUIT;
            }
        }
        else if (enteredMode == INTRO_RETURN_CHARACTERS || enteredMode == INTRO_RETURN_RESPAWN)
        {
            state = INTRO_RETURN;
        }
        else if (enteredMode == INTRO_RETURN_SERVER_LIST)
        {
            state = INTRO_SERVERS;
        }
        else if (!start_single_player())
        {
            state = INTRO_QUIT;
        }

        openPage = null;
        image.load(screenLogo);

        if (!drawScripts || enteredMode == INTRO_RETURN_RESPAWN)
        {
            return true;
        }
        locationController.offline = true;
        switch (introScene)
        {
            case 1:
                start_scene("Intro2_Base");
                break;
            case 2:
                start_scene("Intro3_Base");
                break;
            default:
                start_scene("Intro1_Base");
                break;
        }
        return true;
    }

    public bool start_single_player()
    {
        SetMultiPlayer(false);
        multiplayer = false;
        Chat_DestroyMessageWindow();
        loginMgr.accountName = "SinglePlayer";
        loginMgr.password = "";
        loginMgr.serverPassword = "";
        if (!ListServer_Join(clientConfig.ini_file))
        {
            return false;
        }
        if (!ListServer_Login())
        {
            return false;
        }
        loginMgr.Reset();
        loginMgr.LoadNewCharacters();
        return loginMgr.RequestCharacters() != ANSWER_NONE;
    }

    public void start_scene(string? name)
    {
        uint @base = Universe.get_base_id(name);
        Mouse_SetCursor("Arrow", true);
        Mouse_SetEnabled(true);
        barMade = false;
        Sound_SetViewMode(SOUND_VIEW_CUT_SCENE);
        FadeToBlack_SetAlpha(1.0f);
        FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));
        scriptSequences.init();
        sceneTime = 0.0f;
        locationController.reset();
        locationController.enter_base_at_start(@base);
        NavBar_Close();
    }

    public void stop_scene()
    {
        locationController.leave_current_base();
        scriptSequences.shutdown();
        uint @base = 0;
        Player_SetBase(@base);
        Player_SetLocation(0);
        FadeToBlack_SetAlpha(1.0f);
        FadeToBlack_Fade(0.0f, (float)(1.0 / fadeTime));
        locationController.offline = false;
    }

    public void close_window()
    {
        if (openPage != null)
        {
            openPage.on_close();
            openPage = null;
        }
    }

    public void open_window(Win3D? page)
    {
        page.setup(null, 0);
        openPage = page;
    }

    public override void leave()
    {
        close_window();
        GetTypeSelect().on_close();
        GetPageCharacterSelect().on_close();
        GetPageCharacterSelectSingle().on_close();
        GetPagePilotSelect().on_close();
        GetPageServerSelect().on_close();
        GetPageAccountSelect().on_close();
        GetPageOptions().on_close();
        image.release();
    }

    public void exit_state(int left)
    {
        switch (left)
        {
            case INTRO_SERVERS:
                serverSelectOpen = false;
                break;

            case INTRO_OPTIONS:
                this.state = INTRO_MENU;
                break;
        }
    }

    public override int update(float dt)
    {
        int result = 0;
        bool changed = false;
        while (state != prevState)
        {
            changed = true;
            RefreshLoadingProgress();
            exit_state(prevState);
            RefreshLoadingProgress();
            prevState = state;
            enter_state(state);
            RefreshLoadingProgress();
        }

        switch (state)
        {
            case INTRO_MENU:
            {
                int selection = GetTypeSelect().selection;
                if (selection != 0)
                {
                    state = selection;
                    if (selection == INTRO_START_GAME)
                    {
                        RefreshLoadingProgress();
                    }
                }
                break;
            }

            case INTRO_OPTIONS:
            {
                PageOptions page = GetPageOptions();
                if (page.is_done())
                {
                    state = page.get_next();
                    page.next = INTRO_NONE;
                }
                break;
            }

            case INTRO_GAME:
                result = Player_InBase() ? 3 : 2;
                break;

            case INTRO_SERVERS:
            {
                PageServerSelect page = GetPageServerSelect();
                if (page.next != INTRO_NONE)
                {
                    state = page.next;
                    page.next = INTRO_NONE;
                }
                break;
            }

            case INTRO_ACCOUNT:
            {
                PageAccountSelect page = GetPageAccountSelect();
                if (page.next != INTRO_NONE)
                {
                    state = page.next;
                    page.next = INTRO_NONE;
                }
                break;
            }

            case INTRO_CHARACTERS:
            {
                PageCharacterSelect page = GetPageCharacterSelect();
                if (page.gone)
                {
                    if (drawScripts)
                    {
                        stop_scene();
                    }
                    if (enteredMode == INTRO_RETURN_RESPAWN)
                    {
                        locationController.offline = false;
                    }
                    page.loadNow = true;
                }
                if (page.next != INTRO_NONE)
                {
                    state = page.next;
                    character = page.selected;
                    characterSet = true;
                }
                break;
            }

            case INTRO_SINGLE_CHARACTERS:
            {
                PageCharacterSelectSingle page = GetPageCharacterSelectSingle();
                if (page.gone)
                {
                    if (drawScripts)
                    {
                        stop_scene();
                    }
                    page.loadNow = true;
                }
                if (page.next != INTRO_NONE)
                {
                    state = page.next;
                    character = page.character;
                    characterSet = true;
                }
                break;
            }

            case INTRO_NEW_CHARACTER:
                if (GetPagePilotSelect().is_done())
                {
                    state = GetPagePilotSelect().get_next();
                }
                break;

            case INTRO_QUIT:
                result = 1;
                break;
        }

        Sound_SetViewMode(SOUND_VIEW_CUT_SCENE);
        Sound_Update(null, dt);
        if (!changed && drawScripts)
        {
            update_scene(dt);
        }
        return result;
    }

    public void update_scene(float dt)
    {
        double step = dt;
        if (step > 0.2)
        {
            step = 0.2;
        }
        float time = (float)(sceneTime + step);
        double ms = global::System.Math.Floor(time * 1000.0);
        sceneTime = (float)(time - ms * 0.001);
        scriptSequences.update(DoubleToInt(ms));
        float stepf = (float)step;
        locationController.update(stepf);
        foreach (SupportObject? @object in SupportObject.all())
        {
            if (!@object.skip_update)
            {
                @object.update(step);
            }
        }
        Letterbox_Update(LocationController_GetCamera(), stepf);
        FadeToBlack_Update(stepf);
        MaterialLib_Update(dt);
        if (RenderMgr_BeginScene())
        {
            LoadingScreen_Start();
            glViewportCamera(null, "Lancer/Interface/Intro.cpp", 4182);
            glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
            glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
            locationController.draw_current_room();
            image.draw();
            glClear(GL_DEPTH_BUFFER_BIT);
            Win3D_Draw();
            if (!Timing_IsSuspended())
            {
                FadeToBlack_Draw(LocationController_GetCamera());
            }
            global::System.Threading.Thread.Sleep(0);
            RenderMgr_EndScene();
            RenderMgr_SwapBuffers();
        }
        if (!barMade)
        {
            LoadingScreen_CreateBar();
            LoadingScreen_ReleaseImage();
            LoadingScreen_SetClear(false);
            barMade = true;
        }
    }

    public void start_game()
    {
        bool selected = false;
        LoadingScreen_SetClear(true);
        LoadingScreen_Show();
        if (drawScripts && enteredMode != INTRO_RETURN_RESPAWN)
        {
            stop_scene();
        }
        if (characterSet)
        {
            selected = loginMgr.SelectCharacter(character);
        }
        else
        {
            CCharacterSet.CharacterInfo? autosave = loginMgr.GetAutosaveCharacter();
            if (autosave != null)
            {
                CHARACTER_ID id = autosave.id;
                selected = loginMgr.SelectCharacter(id);
            }
        }
        RefreshLoadingProgress();
        if (selected)
        {
            state = INTRO_GAME;
        }
        else if (!SinglePlayer() && loginMgr.CharacterRefused())
        {
            state = INTRO_CHARACTERS;
        }
        else
        {
            state = INTRO_SERVERS;
        }
    }

    public void login()
    {
        if (SinglePlayer())
        {
            state = INTRO_SINGLE_CHARACTERS;
            return;
        }

        LoadingScreen_Show();
        CPlayerAccount account = new();
        account.LoadAccount();
        if (!account.VerifyAccount())
        {
            state = INTRO_SERVERS;
            return;
        }

        loginMgr.newPlayer = true;
        string signature = account.GetServerSignature(loginMgr.GetServer().key);
        loginMgr.accountName = signature;
        loginMgr.password = "";
        if (ListServer_Login())
        {
            loginMgr.Reset();
            state = INTRO_CHARACTERS;
        }
        else
        {
            state = INTRO_MULTIPLAYER;
        }
    }

    public void enter_state(int entered)
    {
        RefreshLoadingProgress();
        switch (entered)
        {
            case INTRO_MENU:
                if (multiplayer)
                {
                    ListServer_Disconnect();
                    Player_ClearGroupMission();
                    loginMgr.Reset();
                    if (!start_single_player())
                    {
                        this.state = INTRO_QUIT;
                    }
                }
                Mouse_SetEnabled(true);
                close_window();
                GetTypeSelect().open();
                openPage = GetTypeSelect();
                GetPageCharacterSelect().character = noCharacter;
                break;

            case INTRO_RETURN:
                if (loginMgr.RequestCharacters() != ANSWER_NONE)
                {
                    if (enteredMode == INTRO_RETURN_CHARACTERS)
                    {
                        this.state = INTRO_CHARACTERS;
                    }
                    else if (loginMgr.SelectCharacter(loginMgr.FindCharacter(Text.FromWide(playerName))))
                    {
                        this.state = INTRO_GAME;
                    }
                }
                break;

            case INTRO_LOAD_GAME:
                this.state = INTRO_LOGIN;
                break;

            case INTRO_MULTIPLAYER:
            {
                Intro_BeginMultiplayer();
                this.state = INTRO_SERVERS;
                CPlayerAccount account = new();
                if (!account.LoadAccount() || !account.VerifyAccount())
                {
                    this.state = INTRO_ACCOUNT;
                }
                LoadingScreen_Show();
                break;
            }

            case INTRO_ACCOUNT_TOOL:
                global::Liberty.Platform.Interop.User32.ShowWindow(mainWindow, 6);
                CRuntime._spawnl(CRuntime._P_WAIT, "Flasher.exe", "Flasher.exe");
                global::Liberty.Platform.Interop.User32.ShowWindow(mainWindow, 3);
                break;

            case INTRO_OPTIONS:
                close_window();
                open_window(GetPageOptions());
                break;

            case INTRO_START_GAME:
                start_game();
                break;

            case INTRO_SERVERS:
            {
                GetPageCharacterSelect().character = noCharacter;
                LoadingScreen_Show();
                ListServer_Disconnect();
                close_window();
                Mouse_SetEnabled(true);
                if (!SinglePlayer())
                {
                    Chat_ShowMessageWindow(false);
                }
                PageServerSelect page = GetPageServerSelect();
                if (openPage != page)
                {
                    loginMgr.ResetServerLists();
                    close_window();
                    if (page.loader.load("Interface\\intro\\PAGE_ServerSelect.page"))
                    {
                        open_window(page);
                        serverSelectOpen = true;
                    }
                    else
                    {
                        this.state = INTRO_MENU;
                    }
                }
                break;
            }

            case INTRO_ACCOUNT:
            {
                close_window();
                Mouse_SetEnabled(true);
                if (!SinglePlayer())
                {
                    Chat_ShowMessageWindow(false);
                }
                PageAccountSelect page = GetPageAccountSelect();
                if (openPage != page)
                {
                    close_window();
                    if (page.loader.load("Interface\\intro\\PAGE_AccountSelect.page"))
                    {
                        open_window(page);
                    }
                    else
                    {
                        this.state = INTRO_MENU;
                    }
                }
                break;
            }

            case INTRO_LOGIN:
                login();
                break;

            case INTRO_CHARACTERS:
            {
                Player_Reset();
                close_window();
                if (!SinglePlayer())
                {
                    Chat_ShowMessageWindow(false);
                }
                PageCharacterSelect page = GetPageCharacterSelect();
                if (page.loader.load("Interface\\intro\\PAGE_CharacterSelect.page"))
                {
                    open_window(page);
                }
                else
                {
                    this.state = INTRO_MENU;
                }
                break;
            }

            case INTRO_SINGLE_CHARACTERS:
            {
                close_window();
                PageCharacterSelectSingle page = GetPageCharacterSelectSingle();
                if (page.load("Interface\\intro\\PAGE_CharSelectSingle.page"))
                {
                    open_window(page);
                }
                else
                {
                    page.time = -2.0;
                    this.state = INTRO_MENU;
                }
                break;
            }

            case INTRO_NEW_CHARACTER:
                close_window();
                if (!GetPagePilotSelect().load("Interface\\intro\\PAGE_CharacterCreate.page"))
                {
                    this.state = INTRO_CHARACTERS;
                }
                else
                {
                    openPage = GetPagePilotSelect();
                }
                break;

            case INTRO_CHARACTER_MADE:
            case INTRO_CHARACTERS_15:
                this.state = INTRO_CHARACTERS;
                break;

            case INTRO_NEW_GAME:
            {
                CCharacterSet.CharacterInfo? newGame = loginMgr.GetNewGameCharacter();
                if (newGame == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/Interface/Intro.cpp", 4433,
                        "New game character file not found\n");
                    this.state = INTRO_MENU;
                }
                else
                {
                    character = newGame.id;
                    characterSet = true;
                    this.state = INTRO_START_GAME;
                }
                break;
            }
        }
        RefreshLoadingProgress();
    }

    public int state = INTRO_NONE;
    public int prevState = INTRO_NONE;
    public CHARACTER_ID character = new();
    public bool characterSet = false;
    public Image image = new();
    public Win3D? openPage;
    public bool barMade = false;
    public bool multiplayer = false;
    public float sceneTime = 0.0f;
    public int enteredMode = INTRO_RETURN_NONE;

    protected virtual void Destruct()
    {
        image.Delete();
    }

    public void Delete() => Destruct();
}

public partial class Image
{
    protected override void Destruct()
    {
        release();
        image.Dispose();
        base.Destruct();
    }

    public void release()
    {
        image.free();
    }

    public bool load_bmp(string? file)
    {
        if (image.IsTrue())
        {
            return true;
        }

        string path = clientConfig.data_path;
        if (path.Length != 0 && path[path.Length - 1] != '\\')
        {
            path += "\\";
        }
        path += tgaPath;
        path += file;

        bool result = false;
        nint bitmap = global::Liberty.Platform.Gdi.LoadImage(0, path, 0, 0, 0, 0x0010 | 0x2000);
        if (bitmap == 0)
        {
            return false;
        }

        if (global::Liberty.Platform.Gdi.GetObject(bitmap, out global::Liberty.Platform.Gdi.DIBSECTION dib) == global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Gdi.DIBSECTION>() &&
            (dib.dsBmih.biCompression == 0 || dib.dsBmih.biCompression == 3) &&
            (dib.dsBmih.biBitCount == 16 || dib.dsBmih.biBitCount == 24 || dib.dsBmih.biBitCount == 32))
        {
            int rbits = 8;
            int gbits = 8;
            int bbits = 8;
            if (dib.dsBmih.biCompression != 0)
            {
                rbits = CountBits(dib.dsBitfields[0]);
                gbits = CountBits(dib.dsBitfields[1]);
                bbits = CountBits(dib.dsBitfields[2]);
            }

            PixelFormatID src = new(dib.dsBmih.biBitCount, (uint)rbits, (uint)gbits, (uint)bbits, 0);
            PixelFormatID dst = new(32, 8, 8, 8, 0);
            byte[] bits = new byte[dib.dsBm.bmWidthBytes * dib.dsBm.bmHeight];
            global::System.Runtime.InteropServices.Marshal.Copy(dib.dsBm.bmBits, bits, 0, bits.Length);
            global::Liberty.Client.Ximage.BIGIMAGEDESC desc = new(ClientDALib.Pipeline, ClientDALib.TextureLib, ref dst.pf, bits, ref src.pf, dib.dsBm.bmWidth,
                dib.dsBm.bmHeight, dib.dsBm.bmWidthBytes, QuadCache.DrawImage);
            if ((image.Out() = global::Liberty.Client.Ximage.BigImage.Create(desc)) != null)
            {
                result = true;
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/Intro.cpp", 266,
                    "Failed to create a BigImage from an image source!\n");
            }
        }
        global::Liberty.Platform.Gdi.DeleteObject(bitmap);
        return result;
    }

    public override bool load(string? file)
    {
        int ext = file.LastIndexOf('.');
        if (ext != -1 && CRuntime.StrICmp(file.Substring(ext + 1), "bmp") == 0)
        {
            return load_bmp(file);
        }
        return load_tga(file);
    }

    public bool load_tga(string? file)
    {
        if (image.IsTrue())
        {
            return true;
        }

        global::Liberty.Files.FileSystems.OpenDescription desc = new(tgaPath);
        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> dir = new();
        if (DALib.Data.CreateInstance(desc, out dir.Out()) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return false;
        }

        using MappedFile map = new(dir.ptr);
        if (map.open(file) < 0)
        {
            return false;
        }

        if (map.view!.Length < global::System.Runtime.CompilerServices.Unsafe.SizeOf<TGAHeader>() ||
            global::System.Runtime.InteropServices.MemoryMarshal.Read<TGAHeader>(map.view).pixels() > map.view.Length)
        {
            return false;
        }
        TGAHeader header = global::System.Runtime.InteropServices.MemoryMarshal.Read<TGAHeader>(map.view);
        PixelFormatID src = new();
        header.get_format(src);
        if (src.get_bits() < 32)
        {
            return false;
        }

        int stride = (int)(((src.get_bits() + 7) >> 3) * (uint)header.width);
        PixelFormatID dst = new(32, 8, 8, 8, 8);
        global::Liberty.Client.Ximage.BIGIMAGEDESC bigDesc = new(ClientDALib.Pipeline, ClientDALib.TextureLib, ref dst.pf, global::System.MemoryExtensions.AsSpan(map.view, header.pixels()), ref src.pf, header.width,
            header.height, stride, QuadCache.DrawImage);
        if ((image.Out() = global::Liberty.Client.Ximage.BigImage.Create(bigDesc)) == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/Intro.cpp", 422,
                "Failed to create a BigImage from an image source!\n");
            return false;
        }
        return true;
    }

    public override void draw()
    {
        if (image.ptr == null)
        {
            return;
        }

        glOrthoScreen();

        using ScopedRenderState cull = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        using ScopedRenderState zfunc = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        using ScopedRenderState zwrite = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0);
        using ScopedRenderState zenable = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZEnable, 0);
        using ScopedRenderState srcblend = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.SourceBlend, global::Liberty.Graphics.D3D8Values.BlendSourceAlpha);
        using ScopedRenderState destblend = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.DestinationBlend, global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha);
        using ScopedRenderState blend = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.AlphaBlendEnable, 1);

        set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
        set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);

        global::Liberty.Platform.Interop.Rect dst = default;
        dst.Left = 0;
        dst.Right = screenWidth;
        dst.Top = screenHeight;
        dst.Bottom = 0;
        Vector color = new(1.0f, 1.0f, 1.0f);
        image.ptr.SetAlpha(1.0f);
        image.ptr.SetColor(ref color);
        image.ptr.RenderRects(null, dst);
    }
}

public partial class MoviePicture
{

    public static global::Liberty.Platform.Interop.Rect place(int width, int height)
    {
        float scale = 1.0f;
        float scaleWidth = (float)screenWidth / width;
        if (scaleWidth < scale)
        {
            scale = scaleWidth;
        }
        float scaleHeight = (float)screenHeight / height;
        if (scaleHeight < scale)
        {
            scale = scaleHeight;
        }
        int drawnWidth = FloatToInt(width * scale);
        int drawnHeight = FloatToInt(height * scale);
        global::Liberty.Platform.Interop.Rect rect = default;
        rect.Left = (screenWidth - drawnWidth) / 2;
        rect.Top = (screenHeight - drawnHeight) / 2;
        rect.Right = rect.Left + drawnWidth;
        rect.Bottom = rect.Top + drawnHeight;
        return rect;
    }

    public void show(in global::Liberty.Video.VideoFrame frame)
    {
        PixelFormatID format = new(32, 8, 8, 8, 0);
        byte[] pixels = frame.Pixels!;
        if (image.IsTrue() && (frame.Width != width || frame.Height != height))
        {
            image.free();
        }
        if (!image.IsTrue())
        {
            global::Liberty.Client.Ximage.BIGIMAGEDESC desc = new(ClientDALib.Pipeline, ClientDALib.TextureLib, ref format.pf, pixels, ref format.pf, frame.Width, frame.Height, frame.Stride,
                QuadCache.DrawImage);
            global::Liberty.Client.Ximage.BigImage? instance = global::Liberty.Client.Ximage.BigImage.Create(desc);
            if (instance == null || (image.Out() = instance) == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/Intro.cpp", 487,
                    "Failed to create a BigImage for a movie!\n");
                return;
            }
            width = frame.Width;
            height = frame.Height;
        }
        else if (image.ptr.UpdateTextures(pixels, ref format.pf, (uint)width, (uint)height, frame.Stride) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            return;
        }

        if (!RenderMgr_BeginScene())
        {
            return;
        }
        glViewportCamera(null, "Lancer/Interface/Intro.cpp", 500);
        glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
        glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
        glOrthoScreen();

        using ScopedRenderState cull = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        using ScopedRenderState zfunc = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        using ScopedRenderState zwrite = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZWriteEnable, 0);
        using ScopedRenderState zenable = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZEnable, 0);
        using ScopedRenderState blend = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.AlphaBlendEnable, 0);
        set_texture_stage_states(ClientDALib.Pipeline, 0, modulate_stage_states);
        set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);

        global::Liberty.Platform.Interop.Rect dst = place(width, height);
        Vector color = new(1.0f, 1.0f, 1.0f);
        image.ptr.SetAlpha(1.0f);
        image.ptr.SetColor(ref color);
        image.ptr.RenderRects(null, dst);

        RenderMgr_EndScene();
        RenderMgr_SwapBuffers();
    }
}

public partial class TextMsgButton
{
    public void set_unknownE4(bool unknownE4, bool unknownE5)
    {
        unknownE3 = true;
        this.unknownE4 = unknownE4;
        this.unknownE5 = unknownE5;
    }

    public void create(Win3D? parent, string? str, float width, float height, int message)
    {
        this.message = message;
        enabled = true;
        setup(parent, 0);
        this.width = width;
        this.height = height;
        set_text(str);
        set_font("ButtonText", 1.0f);
    }
}

public static partial class Globals
{
    public static bool Intro_IsReturnPending()
    {
        return returnMode != INTRO_RETURN_NONE;
    }

    public static void Intro_SetReturnMode(int mode)
    {
        returnMode = mode;
    }

    public static bool Intro_InServerSelect()
    {
        return serverSelectOpen;
    }

    public static void Intro_ClearScreen(in RGBA color)
    {
        glClearColor(color.r / 255.0f, color.g / 255.0f, color.b / 255.0f, color.a / 255.0f);
        glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
    }

    public static IImage? Intro_CreateImage()
    {
        return new Image();
    }

    public static IEnvironment? Intro_Get()
    {
        return GetIntroFocus();
    }

    public static bool Intro_IsMenuIdle()
    {
        IntroFocus intro = GetIntroFocus();
        TypeSelect menu = GetTypeSelect();
        return currentEnvironment == intro && intro.state == INTRO_MENU && intro.prevState == INTRO_MENU &&
            menu.selection == 0 && !menu.closing && menu.time > 1.0;
    }

    public static void Intro_ChooseMenuButton(int state)
    {
        GetTypeSelect().handle_command(TEXTMSGBUTTON_CLICKED, state, 0);
    }

    public static bool Intro_GetMenuButtonCenter(int state, ref global::Liberty.Platform.Interop.Point center)
    {
        TypeSelect menu = GetTypeSelect();
        foreach (TextMsgButton button in menu.buttons)
        {
            if (button.message == state)
            {
                ref readonly Vector corner = ref button.transform.Translation;
                return WorldToPixel(new Vector(corner.X + button.get_width() * 0.5f, corner.Y - button.get_height() * 0.5f, corner.Z),
                    ref center);
            }
        }
        return false;
    }

    public static NN_Preferences? Intro_GetOptions()
    {
        return GetPageOptions().preferences;
    }

    public static void Intro_ChooseScene(int scene)
    {
        chosenScene = scene;
    }

    public static void Intro_BeginMultiplayer()
    {
        ListServer_Disconnect();
        Player_ClearGroupMission();
        loginMgr.Reset();
        SetMultiPlayer(true);
        GetIntroFocus().multiplayer = true;
        Chat_CreateMessageWindow();
    }

    public static void Intro_StartGame(in CHARACTER_ID id)
    {
        IntroFocus intro = GetIntroFocus();
        intro.character = id;
        intro.characterSet = true;
        intro.state = INTRO_START_GAME;
    }

    public static void Intro_LoadIni(string? file)
    {
        Intro_ReadIni(file);
    }

    public static void CensusIntro(CensusWriter census)
    {
        census.section("client.intro");
        using CensusScope scope = new(census, "intro");
        census.text("tga_path", tgaPath);
        census.text("screen_type", screenType);
        census.text("screen_exit", screenExit);
        census.text("screen_reset", screenReset);
        census.text("screen1", screen1);
        census.text("screen2", screen2);
        census.text("screen3", screen3);
        census.text("screen4", screen4);
        census.text("screen_logo", screenLogo);
        census.flag("draw_scripts", drawScripts);
    }
}

internal static partial class Intro_cpp
{

    public const int STYLE_DIALOG = 0xC9B7;
    public const int PAGE_BUTTON_LOAD = 0x3003;
    public const int PAGE_BUTTON_DELETE = 0x3002;
    public const int PAGE_BUTTON_NEW = 0x3001;
    public const int PAGE_BUTTON_CANCELLED = 0xF003;
    public const int PAGE_BUTTON_BACK = 1001;
    public const int PAGE_BUTTON_MAIN_MENU = 1002;

    public const int SERVER_BUTTON_FILTER = 1002;
    public const int SERVER_BUTTON_BACK = 1001;
    public const int SERVER_BUTTON_REFRESH = 1003;

    public const int ACCOUNT_BUTTON_SELECT_SERVER = 1002;
    public const int ACCOUNT_BUTTON_BACK = 1001;
    internal static string tgaPath { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screenType { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screenExit { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screenReset { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screen1 { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screen2 { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screen3 { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screen4 { get; set => field = Text.Fit(value, 63); } = "";
    internal static string screenLogo { get; set => field = Text.Fit(value, 63); } = "";
    internal static bool drawScripts = true;
    internal static int introScene;
    internal static int chosenScene = -1;
    internal static int returnMode;
    internal static bool serverSelectOpen;

    internal static void Intro_ReadIni(string? file)
    {
        string path = "";
        GetFileSysPath(ref path, file, DALib.Data);

        using INI_Reader ini = new();
        if (!ini.open(path, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Images"))
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("TgaPath"))
                {
                    tgaPath = ini.get_value_ptr();
                }
                else if (ini.is_value("ScreenType"))
                {
                    screenType = ini.get_value_ptr();
                }
                else if (ini.is_value("ScreenExit"))
                {
                    screenExit = ini.get_value_ptr();
                }
                else if (ini.is_value("ScreenReset"))
                {
                    screenReset = ini.get_value_ptr();
                }
                else if (ini.is_value("Screen1"))
                {
                    screen1 = ini.get_value_ptr();
                }
                else if (ini.is_value("Screen2"))
                {
                    screen2 = ini.get_value_ptr();
                }
                else if (ini.is_value("Screen3"))
                {
                    screen3 = ini.get_value_ptr();
                }
                else if (ini.is_value("Screen4"))
                {
                    screen4 = ini.get_value_ptr();
                }
                else if (ini.is_value("bDrawScripts"))
                {
                    drawScripts = ini.get_bool(0);
                }
                else
                {
                    ini.log_link("unknown ini parameter");
                }
            }
        }
        screenLogo = "FRONT_freelancerlogo.tga";
        introScene = CRuntime.rand() * 3 / 32768;
        if (chosenScene != -1)
        {
            introScene = chosenScene;
        }
    }

    internal static int CountBits(uint mask)
    {
        int count = 0;
        for (int i = 0; i < 32; i++)
        {
            if ((mask & 1) != 0)
            {
                count++;
            }
            mask >>= 1;
        }
        return count;
    }

    internal static bool ServerLess_Ip(ServerInfo? a, ServerInfo? b)
    {
        return a.ip < b.ip;
    }

    internal static bool ServerLess_Login(ServerInfo? a, ServerInfo? b)
    {
        bool loginA = loginMgr.HasLogin(a);
        bool loginB = loginMgr.HasLogin(b);
        if (loginA != loginB)
        {
            return loginA;
        }
        if (loginA)
        {
            return (uint)loginMgr.GetLoginTime(a) > (uint)loginMgr.GetLoginTime(b);
        }
        return string.CompareOrdinal(a.name, b.name) < 0;
    }

    internal static bool ServerLess_Name(ServerInfo? a, ServerInfo? b)
    {
        return CRuntime.WcsICmp(a.name, b.name) < 0;
    }

    internal static bool ServerLess_Ping(ServerInfo? a, ServerInfo? b)
    {
        return a.ping < b.ping;
    }

    internal static bool ServerLess_Players(ServerInfo? a, ServerInfo? b)
    {
        if (a.players == b.players)
        {
            return a.maxPlayers < b.maxPlayers;
        }
        return a.players < b.players;
    }

    internal static bool ServerLess_Version(ServerInfo? a, ServerInfo? b)
    {
        return a.version < b.version;
    }

    internal static bool ServerLess_Lan(ServerInfo? a, ServerInfo? b)
    {
        if (a.lan != b.lan)
        {
            return a.lan;
        }
        return ObjectSerial.Of(a) < ObjectSerial.Of(b);
    }

    internal static bool ServerLess_Password(ServerInfo? a, ServerInfo? b)
    {
        if (a.password != b.password)
        {
            return a.password;
        }
        if (a.allowPvp != b.allowPvp)
        {
            return a.allowPvp;
        }
        return ObjectSerial.Of(a) < ObjectSerial.Of(b);
    }

    internal static bool ServerGreater_Ip(ServerInfo? a, ServerInfo? b)
    {
        return a.ip > b.ip;
    }

    internal static bool ServerGreater_Login(ServerInfo? a, ServerInfo? b)
    {
        bool loginA = loginMgr.HasLogin(a);
        bool loginB = loginMgr.HasLogin(b);
        if (loginA != loginB)
        {
            return loginB;
        }
        if (loginA)
        {
            return (uint)loginMgr.GetLoginTime(a) < (uint)loginMgr.GetLoginTime(b);
        }
        return string.CompareOrdinal(a.name, b.name) > 0;
    }

    internal static bool ServerGreater_Name(ServerInfo? a, ServerInfo? b)
    {
        return CRuntime.WcsICmp(a.name, b.name) > 0;
    }

    internal static bool ServerGreater_Ping(ServerInfo? a, ServerInfo? b)
    {
        return a.ping > b.ping;
    }

    internal static bool ServerGreater_Players(ServerInfo? a, ServerInfo? b)
    {
        if (a.players == b.players)
        {
            return a.maxPlayers > b.maxPlayers;
        }
        return a.players > b.players;
    }

    internal static bool ServerGreater_Version(ServerInfo? a, ServerInfo? b)
    {
        return a.version > b.version;
    }

    internal static bool ServerGreater_Lan(ServerInfo? a, ServerInfo? b)
    {
        if (a.lan != b.lan)
        {
            return b.lan;
        }
        return ObjectSerial.Of(a) > ObjectSerial.Of(b);
    }

    internal static bool ServerGreater_Password(ServerInfo? a, ServerInfo? b)
    {
        if (a.password != b.password)
        {
            return b.password;
        }
        if (a.allowPvp != b.allowPvp)
        {
            return b.allowPvp;
        }
        return ObjectSerial.Of(a) > ObjectSerial.Of(b);
    }

    internal static readonly ServerCompare?[] serverLess = new ServerCompare?[]
    {
        ServerLess_Name,
        ServerLess_Ip,
        ServerLess_Login,
        ServerLess_Ping,
        ServerLess_Players,
        ServerLess_Version,
        ServerLess_Lan,
        ServerLess_Password,
    };
    internal static readonly ServerCompare?[] serverGreater = new ServerCompare?[]
    {
        ServerGreater_Name,
        ServerGreater_Ip,
        ServerGreater_Login,
        ServerGreater_Ping,
        ServerGreater_Players,
        ServerGreater_Version,
        ServerGreater_Lan,
        ServerGreater_Password,
    };

    internal static void ReadInfocard(uint ids, RenderDisplayList list)
    {
        if (RichText_ReadInfocard(ids, list))
        {
            RichText_RemoveLastParagraph(list);
        }
    }

    internal static bool skipNetworkCheck = true;

    internal static int GetIEVersion(ref uint major, ref uint minor)
    {
        major = 0;
        minor = 0;

        object? browser = Modules.Find("shdocvw.dll");
        if (browser == null)
        {
            return unchecked((int)0x80004005);
        }

        return unchecked((int)0x80004005);
    }

    internal static void CloseChildren(Win3D? window)
    {
        Win3D? next;
        for (Win3D? child = window.child; child != null; child = next)
        {
            next = child.next;
            string type = Text.Fit(child.type, 31);
            child.on_close();
            if (string.CompareOrdinal(type, "StaticControl") == 0)
            {
                child.Delete();
            }
        }
    }

    internal static TypeSelect? GetTypeSelect_typeSelect;

    internal static TypeSelect GetTypeSelect()
    {
        GetTypeSelect_typeSelect ??= new TypeSelect();
        return GetTypeSelect_typeSelect;
    }

    internal static NewCharacter createCharacter = new();
    internal static readonly CHARACTER_ID noCharacter = new();

    internal static void SetOffset(WinControl? control, in Vector offset)
    {
        control.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
    }

    internal static void SetTableCell(UIFastTable? table, uint row, uint column, RenderDisplayList? list, bool active, bool selected, uint sortColumn, bool ascending, TextRenderContext.Image? sortImage, TextRenderContext.Image? sortImageAscending)
    {
        RenderDisplayList? cell = null;
        if (!table.get_cell(row, column, ref cell))
        {
            return;
        }

        cell.nodes.clear();
        bool sorted = false;
        if (row == 0)
        {
            if (column == sortColumn)
            {
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_COLUMN_SORTED_STYLE)));
                sorted = true;
            }
            else
            {
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_COLUMN_STYLE)));
            }
            cell.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
        }
        else
        {
            if (!active)
            {
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_INACTIVE_STYLE)));
            }
            else if (selected)
            {
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_SELECTED_STYLE)));
            }
            else
            {
                cell.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_ROW_STYLE)));
            }
            cell.nodes.push_back(new RDLNodePtr(new JustifyNode(column == 0 ? JUSTIFY_LEFT : JUSTIFY_CENTER)));
        }

        foreach (RDLNodePtr node in list.nodes)
        {
            cell.nodes.push_back(node.Clone());
        }

        if (sorted)
        {
            cell.nodes.push_back(new RDLNodePtr(new ImageNode(ascending ? sortImageAscending : sortImage)));
        }
        table.update_cell(row, column);
    }

    internal static bool LoadTableState(UITableState state, string? name)
    {
        bool result = false;
        using RegKeyStack keys = new();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.open(registryKey, KEY_READ) != null && keys.open(name, KEY_READ) != null)
        {
            result = state.load(keys);
            keys.close_top();
        }
        keys.close_top();
        return result;
    }

    internal static bool SaveTableState(UITableState state, string? name)
    {
        bool result = false;
        using RegKeyStack keys = new();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.create(registryKey) != null && keys.create(name) != null)
        {
            result = state.save(keys);
            keys.close_top();
        }
        return result;
    }

    internal static RenderDisplayList TextList(string? text)
    {
        RenderDisplayList list = new();
        list.nodes.push_back(new RDLNodePtr(new TextNode(text, -1)));
        return list;
    }

    internal static StaticControl? CreateFrame(Win3D? parent, string? name, string? model, in Vector position)
    {
        StaticControl? frame = (StaticControl?)Win3D_CreateWindow(name, "StaticControl", parent, 0);
        if (frame != null)
        {
            frame.init(model, position, null, new Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, true, 0,
                0, false, new Vector(0.0f, 0.0f, 0.0f));
        }
        return frame;
    }

    internal static void SlideIn(ref double time, double speed)
    {
        double dt = Timing_GetDelta();
        if (dt > 0.5)
        {
            dt = 0.5;
        }
        time += dt * speed;
    }

    internal static readonly uint[] characterHeadings = new uint[] { 0xAF1, 0x6002F, 0xAF2, 0x6004A, 0x60049 };
    internal static readonly uint[] characterTips = new uint[] { 0xAD2, 0x1B64, 0xAD3, 0x1B65, 0x1B66 };
    internal static readonly float[] characterColumns = new float[] { 0.0f, 0.22849f, 0.316979f, 0.413802f, 0.640625f };

    internal static int CompareCharacterNames(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b)
    {
        return CRuntime.WcsICmp(a.name, b.name);
    }

    internal static int CompareCharacterShips(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b)
    {
        RenderDisplayList second = Chat_GetShipName(b.unknown230);
        RenderDisplayList first = Chat_GetShipName(a.unknown230);
        return lex_compare(first, second, false);
    }

    internal static int CompareCharacterSystems(CCharacterSet.CharacterInfo? a, CCharacterSet.CharacterInfo? b)
    {
        RenderDisplayList second = Chat_GetSystemName(b.unknown260);
        RenderDisplayList first = Chat_GetSystemName(a.unknown260);
        return lex_compare(first, second, false);
    }

    internal static int CompareCharacterValues(uint a, uint b)
    {
        return (int)(a - b);
    }

    internal static PageCharacterSelect? GetPageCharacterSelect_page;

    internal static PageCharacterSelect GetPageCharacterSelect()
    {
        GetPageCharacterSelect_page ??= new PageCharacterSelect();
        return GetPageCharacterSelect_page;
    }

    internal static PageCharacterSelectSingle? GetPageCharacterSelectSingle_page;

    internal static PageCharacterSelectSingle GetPageCharacterSelectSingle()
    {
        GetPageCharacterSelectSingle_page ??= new PageCharacterSelectSingle();
        return GetPageCharacterSelectSingle_page;
    }

    internal static readonly uint[] serverHeadings = new uint[] { 1863, 1861, 1862, 1864, 1865, 1866, 1867, 1868 };
    internal static readonly uint[] serverTips = new uint[] { 2752, 2750, 2751, 2753, 2754, 2755, 2756, 2757 };
    internal static readonly float[] serverColumns = new float[] { 0.0f, 0.371596f, 0.553895f, 0.664526f, 0.756824f, 0.875789f, 0.992122f, 1.06442f };

    internal static PageServerSelect? GetPageServerSelect_page;

    internal static PageServerSelect GetPageServerSelect()
    {
        GetPageServerSelect_page ??= new PageServerSelect();
        return GetPageServerSelect_page;
    }

    internal static PageAccountSelect? GetPageAccountSelect_page;

    internal static PageAccountSelect GetPageAccountSelect()
    {
        GetPageAccountSelect_page ??= new PageAccountSelect();
        return GetPageAccountSelect_page;
    }

    internal static PagePilotSelect? GetPagePilotSelect_page;

    internal static PagePilotSelect GetPagePilotSelect()
    {
        GetPagePilotSelect_page ??= new PagePilotSelect(createCharacter);
        return GetPagePilotSelect_page;
    }

    internal static PageOptions? GetPageOptions_page;

    internal static PageOptions GetPageOptions()
    {
        GetPageOptions_page ??= new PageOptions();
        return GetPageOptions_page;
    }

    internal const int SOUND_VIEW_CUT_SCENE = 3;

    internal static IntroFocus? GetIntroFocus_introFocus;

    internal static IntroFocus GetIntroFocus()
    {
        GetIntroFocus_introFocus ??= new IntroFocus();
        return GetIntroFocus_introFocus;
    }
}
