
namespace Liberty.Client;
using static Liberty.Client.CharCreate_cpp;

public partial class PagePilotSelect
{
    public PagePilotSelect(NewCharacter? character) : base(null)
    {
        this.character = character!;
        desc = loader.get_page();
        nextState = 0;
    }

    protected override void Destruct()
    {
        titleText.Delete();
        packageText.Delete();
        moneyHeading.Delete();
        loadoutHeading.Delete();
        shipHeading.Delete();
        baseHeading.Delete();
        nameLabelText.Delete();
        unknown120.Delete();
        selectText.Delete();
        backText.Delete();
        loader.Delete();
        base.Destruct();
    }

    public int get_next()
    {
        return nextState;
    }

    public bool load(string? filename)
    {
        if (loader.load(filename))
        {
            setup(null, 0);
            return true;
        }
        return false;
    }

    public bool is_done()
    {
        return nextState != 0;
    }

    public override void on_close()
    {
        ((Event.Handler)this).remove(USER_CANCEL);
        base.on_close();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, 0);
        nextState = 0;

        dataFrame.CopyFrom(find("DataFrame"));
        baseCostume.CopyFrom(find("BaseCostume"));
        back.CopyFrom(find("Back"));
        selectShip.CopyFrom(find("SelectShip"));
        characterName.CopyFrom(find("CharacterName"));
        startingDesc.CopyFrom(find("StartingDesc"));
        title.CopyFrom(find("Title"));
        nameLabel.CopyFrom(find("NameLabel"));
        ((Event.Handler)this).add(USER_CANCEL);

        characterName.Arrow()!.get_tool_tip()!.ids = IDS_NAME_TIP;
        back.Arrow()!.get_tool_tip()!.ids = IDS_BACK_TIP;
        selectShip.Arrow()!.get_tool_tip()!.ids = IDS_SELECT_TIP;

        ReadText(IDS_BACK, backText);
        ReadText(IDS_SELECT, selectText);
        ReadText(IDS_NAME_LABEL, nameLabelText);
        ReadText(IDS_BASE_HEADING, baseHeading);
        ReadText(IDS_SHIP_HEADING, shipHeading);
        ReadText(IDS_LOADOUT_HEADING, loadoutHeading);
        ReadText(IDS_MONEY_HEADING, moneyHeading);
        ReadText(IDS_TITLE, titleText);

        nameLabel.Arrow()!.append(new JustifyNode(JUSTIFY_CENTER));
        nameLabel.Arrow()!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
        nameLabel.Arrow()!.append(new RDLRefNode(nameLabelText));

        title.Arrow()!.clear();
        title.Arrow()!.append(new StyleNode(RICHTEXT_TITLE_STYLE));
        title.Arrow()!.append(new RDLRefNode(titleText));

        baseCostume.Arrow()!.distance = -6.0f;
        baseCostume.Arrow()!.floorHeight = -0.9f;
        int width = interfaceCamera.Pane.X1 - interfaceCamera.Pane.X0;
        EngineCamera camera = baseCostume.Arrow()!.camera;
        global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
        camera.set_fovx((pane.X1 - pane.X0) * interfaceCamera.FovX / width);
        camera.set_clip(1.0f, 100.0f);

        back.Arrow()!.text.nodes.clear();
        back.Arrow()!.text.nodes.push_back(new RDLNodePtr(new RDLRefNode(backText)));
        back.Arrow()!.rebuild();

        startingDesc.Arrow()!.set_auto_scroll_bar(true);
        update_text(true);

        characterName.Arrow()!.focus();
        characterName.Arrow()!.set_max_length(24 - 1);
        characterName.Arrow()!.add_invalid_chars(invalidChars, invalidChars.Length + 1);
        characterName.Arrow()!.set_use_style(true);
        characterName.Arrow()!.get_style().nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_TEXT_STYLE)));
        characterName.Arrow()!.get_prefix().nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
        characterName.Arrow()!.get_prefix().nodes.push_back(new RDLNodePtr(new TextNode(" ", -1)));
        characterName.Arrow()!.set_outline(true);
        characterName.Arrow()!.set_outline_color(colorLightBlueAlpha);
        characterName.Arrow()!.set_vertical_align(RICHTEXT_ALIGN_CENTER);
        characterName.Arrow()!.set_wrap(false);

        time = -1.0;
        choice = 0;
        closing = false;
        framePosition = dataFrame.Arrow()!.transform.Translation;

        characterName.Arrow()!.hide();
        baseCostume.Arrow()!.hide();
        nameLabel.Arrow()!.hide();
        startingDesc.Arrow()!.hide();
        title.Arrow()!.hide();
        back.Arrow()!.set_frozen(true);
        selectShip.Arrow()!.set_frozen(true);
        return true;
    }

    public void update_text(bool costume)
    {
        characterName.Arrow()!.reset_text(CharacterName(ref info));

        startingDesc.Arrow()!.clear();
        startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
        startingDesc.Arrow()!.append(new RDLRefNode(baseHeading));
        startingDesc.Arrow()!.append(new ParagraphNode());
        startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
        startingDesc.Arrow()!.append(new JustifyNode(JUSTIFY_CENTER));
        startingDesc.Arrow()!.append(new RDLRefNode(Chat_GetBaseName(info.@base)));
        startingDesc.Arrow()!.append(new ParagraphNode());
        startingDesc.Arrow()!.append(new ParagraphNode());

        NewChar.Package? package = NewChar.TheDB!.find_package(info.package);
        if (package != null)
        {
            startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
            startingDesc.Arrow()!.append(new RDLRefNode(moneyHeading));
            startingDesc.Arrow()!.append(new ParagraphNode());
            startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
            startingDesc.Arrow()!.append(new JustifyNode(JUSTIFY_CENTER));
            string money = CFormat.Sprintf("%d", package.money);
            startingDesc.Arrow()!.append(new TextNode(money, -1));
            startingDesc.Arrow()!.append(new ParagraphNode());
            startingDesc.Arrow()!.append(new ParagraphNode());

            startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
            startingDesc.Arrow()!.append(new RDLRefNode(shipHeading));
            startingDesc.Arrow()!.append(new ParagraphNode());
            startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
            startingDesc.Arrow()!.append(new JustifyNode(JUSTIFY_CENTER));
            startingDesc.Arrow()!.append(new RDLRefNode(Chat_GetShipName(Archetype.GetShipID(new ID_String(package.ship)))));
            startingDesc.Arrow()!.append(new ParagraphNode());
            startingDesc.Arrow()!.append(new ParagraphNode());

            packageText.nodes.clear();
            if (RichText_ReadInfocard((uint)package.stridDesc, packageText))
            {
                startingDesc.Arrow()!.append(new StyleNode(RICHTEXT_TEXT_STYLE));
                startingDesc.Arrow()!.append(new JustifyNode(JUSTIFY_LEFT));
                startingDesc.Arrow()!.append(new RDLRefNode(packageText));
            }
        }

        if (costume)
        {
            NewChar.Pilot? pilot = NewChar.TheDB!.find_pilot(info.pilot);
            if (pilot != null)
            {
                baseCostume.Arrow()!.set_costume(pilot.baseCostume);
                RestartAnimations(baseCostume.Arrow()!.character, pilot.bodyAnims);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : WARNING:General:%s",
                    "Lancer/Interface/CharCreate.cpp", 288, "Failed to retrieve pilot information.\n");
            }
        }
    }

    public void create()
    {
        ReadName(characterName.ToT(), ref info);
        if (info.name[0] == 0)
        {
            return;
        }

        switch (loginMgr.CreateNewCharacter(info))
        {
            case ANSWER_RECEIVED:
                choice = 1;
                closing = true;
                slide_out();
                break;

            case CREATE_NAME_TAKEN:
                NN_GeneralDialogs_ShowError(IDS_NAME_IN_USE, false, null);
                break;

            default:
                choice = 2;
                closing = true;
                slide_out();
                break;
        }
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == TEXTMSGBUTTON_CLICKED)
        {
            InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
            ReadName(characterName.ToT(), ref info);
            switch (arg1.Value)
            {
                case TEXTMSGBUTTON_BACK:
                    choice = -1;
                    slide_out();
                    return true;

                case TEXTMSGBUTTON_NEXT:
                    create();
                    return true;
            }
            return false;
        }

        switch (command)
        {
            case RICHTEXTEDIT_CANCEL:
                choice = -1;
                slide_out();
                return true;

            case RICHTEXTEDIT_ENTER:
                create();
                return true;
        }
        return false;
    }

    public override bool handle(int @event)
    {
        if (@event == USER_CANCEL)
        {
            choice = -1;
            slide_out();
            return true;
        }
        return base.handle(@event);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.type == WINEVENT_PRESSED)
        {
            characterName.Arrow()!.unfocus(false);
            if (characterName.Arrow()!.hit_test(Win3D_GetMousePosition()))
            {
                characterName.Arrow()!.focus();
            }
        }
        return false;
    }

    public override void update()
    {
        selectShip.Arrow()!.active = characterName.Arrow()!.has_text();
        selectShip.Arrow()!.enabled = selectShip.Arrow()!.active;

        if (time <= 1.0 && !closing)
        {
            float dt = (float)Timing_GetDelta();
            if (dt < 0.5)
            {
                time += dt * 1.5;
            }
            if (time < 0.0)
            {
                Vector left = new Vector((float)time, 0.0f, 0.0f);
                Vector right = new Vector((float)(-time), 0.0f, 0.0f);
                Vector down = new Vector(0.0f, (float)time, 0.0f);
                back.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(left), 0);
                selectShip.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(right), 0);
                dataFrame.Arrow()!.move_to(framePosition + down);
            }
            else
            {
                Vector none = new Vector(0.0f, 0.0f, 0.0f);
                back.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(none), 0);
                selectShip.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(none), 0);
                dataFrame.Arrow()!.move_to(framePosition);
                characterName.Arrow()!.show();
                baseCostume.Arrow()!.show();
                nameLabel.Arrow()!.show();
                startingDesc.Arrow()!.show();
                title.Arrow()!.show();
                back.Arrow()!.set_frozen(false);
                selectShip.Arrow()!.set_frozen(false);
                characterName.Arrow()!.set_has_tip(true);
                back.Arrow()!.set_has_tip(true);
                selectShip.Arrow()!.set_has_tip(true);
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
            Vector left = new Vector((float)time, 0.0f, 0.0f);
            Vector right = new Vector((float)(-time), 0.0f, 0.0f);
            Vector down = new Vector(0.0f, (float)time, 0.0f);
            back.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(left), 0);
            selectShip.Arrow()!.handle_message(WIN_SET_OFFSET, MsgArg.Of(right), 0);
            dataFrame.Arrow()!.move_to(framePosition + down);
            if (time <= -0.9)
            {
                switch (choice)
                {
                    case 2:
                        nextState = INTRO_SERVERS;
                        break;

                    case 3:
                        NN_GeneralDialogs_ShowError(IDS_NAME_IN_USE, false, null);
                        goto case -1;
                    case -1:
                    case 1:
                        nextState = INTRO_CHARACTER_MADE;
                        break;
                }
                closing = false;
            }
        }

        base.update();
    }

    public void slide_out()
    {
        closing = true;
        time = 0.0;
        characterName.Arrow()!.hide();
        baseCostume.Arrow()!.hide();
        nameLabel.Arrow()!.hide();
        startingDesc.Arrow()!.hide();
        title.Arrow()!.hide();
        back.Arrow()!.enabled = false;
        selectShip.Arrow()!.enabled = false;
        back.Arrow()!.set_frozen(true);
        selectShip.Arrow()!.set_frozen(true);
        characterName.Arrow()!.set_has_tip(false);
        back.Arrow()!.set_has_tip(false);
        selectShip.Arrow()!.set_has_tip(false);
        InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
    }
}

internal static partial class CharCreate_cpp
{
    internal const uint IDS_NAME_TIP = 0xAD8;
    internal const uint IDS_BACK_TIP = 0xADC;
    internal const uint IDS_SELECT_TIP = 0xADD;
    internal const uint IDS_NAME_IN_USE = 0x738;
    internal const uint IDS_BACK = 0x60029;
    internal const uint IDS_SELECT = 0x60028;
    internal const uint IDS_NAME_LABEL = 0x6006C;
    internal const uint IDS_BASE_HEADING = 0x6006B;
    internal const uint IDS_SHIP_HEADING = 0x6006E;
    internal const uint IDS_LOADOUT_HEADING = 0x6006A;
    internal const uint IDS_MONEY_HEADING = 0x60063;
    internal const uint IDS_TITLE = 0x60034;
    internal static string invalidChars { get; set => field = Text.Fit(value, 4); } = " \t\r\n";
    internal static string higeneko { get; set => field = Text.Fit(value, 4); } = "\x3072\x3052\x306D\x3053";

    internal static string? CharacterName(ref SCreateCharacterInfo info)
    {
        return Text.FromWide((global::System.ReadOnlySpan<ushort>)info.name);
    }

    internal static void ReadName(UITextEdit? edit, ref SCreateCharacterInfo info)
    {
        string name = CharacterName(ref info)!;
        edit!.get_text(ref name, 24);
        global::System.Span<ushort> buffer = info.name;
        for (int i = 0; i < name.Length; i++)
            buffer[i] = name[i];
        buffer[name.Length] = 0;
        if (string.CompareOrdinal(name, "higeneko") == 0)
        {
            name = higeneko;
            for (int i = 0; i < name.Length; i++)
                buffer[i] = name[i];
            buffer[name.Length] = 0;
            edit.reset_text(name);
        }
    }

    internal static void ReadText(uint ids, RenderDisplayList list)
    {
        list.nodes.clear();
        RichText_ReadInfocard(ids, list);
        RichText_RemoveLastParagraph(list);
    }

    internal static void PlayAnimations(EngineCharacter character, StdVector<string> names)
    {
        foreach (string name in names)
        {
            character.play(name, 0.0f, 0.0f, 1.0f, global::Liberty.Engine.Scene.Animation.AnimationFlags.Loop);
        }
    }

    internal static void RestartAnimations(EngineCharacter character, StdVector<string> names)
    {
        PlayAnimations(character, names);
        character.advance(0.1f);
        character.stop();
        PlayAnimations(character, names);
    }
}
