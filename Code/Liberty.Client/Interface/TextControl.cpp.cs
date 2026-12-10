
namespace Liberty.Client;
using static Liberty.Client.TextControl_cpp;

public partial class TextControl
{
    public TextControl()
    {
        width = 0.0f;
        height = 0.0f;
        highlight = false;
        justification = 0;
        color = colorLightBlue;
        color.a = 255;
        lineCount = 0;
        cutLeft = 0.0f;
        cutRight = 0.0f;
        toolTipIds = 0;
        clickable = false;
        customColor = false;
        typing = false;
        typedChars = 1;
        typeTime = 0.0f;
        typeInterval = 0.05f;
        topLeft = false;
        blinking = false;
        blinkState = false;
        blinkTime = 0.0f;
        mouseBlink = true;
        typingSound = false;
        if (textTypingCount < 0)
        {
            textTypingCount = 0;
        }
        block = new TextBlock();
        cachedValid = false;
        keepPlace = false;
        captured = false;
    }

    protected override void Destruct()
    {
        stop_typing();
        block!.clear();
        block.Delete();
        block = null;
        if (captured)
        {
            Win3D_ReleaseCapture(this);
        }
        fullText.Delete();
        base.Destruct();
    }

    public void stop_typing()
    {
        if (typingSound)
        {
            typingSound = false;
            if (--textTypingCount <= 0)
            {
                InterfaceSound_Stop(INTERFACE_SOUND_TYPING);
            }
            set_text(fullText.str);
        }
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();

        setup_Own(parent, param);

        if (ini != null)
        {
            while (ini.read_value())
            {
                if (ini.is_value("font"))
                {
                    set_font(ini.get_value_string());
                }
                else if (ini.is_value("offset"))
                {
                    offset = ini.get_vector();
                }
                else if (ini.is_value("hardpoint"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref hardpointTransform);
                }
                else if (ini.is_value("width"))
                {
                    width = (float)ini.value_num(0);
                }
                else if (ini.is_value("height"))
                {
                    height = (float)ini.value_num(0);
                }
                else if (ini.is_value("stringID"))
                {
                    set_text_ids((uint)DoubleToLong(ini.value_num(0)));
                }
                else if (ini.is_value("justification"))
                {
                    justification = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("tooltip"))
                {
                    toolTipIds = DoubleToInt(ini.value_num(0));
                }
            }
        }

        if (this.parent != null)
        {
            this.parent.move_to(this.parent.transform.Translation);
        }
        return true;
    }

    public void init(string? font, in Vector position, string? hardpoint, float width, float height, float unused, uint ids, int justification, int toolTip, bool topLeft)
    {
        this.topLeft = topLeft;
        if (font != null)
        {
            set_font(font);
        }
        offset = position;

        if (hardpoint != null)
        {
            this.hardpoint = hardpoint;
            get_parent_hardpoint(hardpoint, ref hardpointTransform);
        }

        this.width = width;
        this.height = height;
        set_text_ids(ids);
        this.justification = justification;
        toolTipIds = toolTip;
    }

    public override bool hit_test(in Vector mouse)
    {
        if (toolTipIds == 0 && !clickable)
        {
            return false;
        }

        Vector halfSize = default;
        get_half_size(ref halfSize);
        WinSize half = halfSize;
        Vector center = get_position();
        center.X += half.x;
        center.Y -= half.y;
        if (!half.hit(new Transform(center), mouse))
        {
            return false;
        }

        if (toolTipIds != 0)
        {
            using ToolTipInfo tip = new();
            tip.id = toolTipIds;
            tip.ids = (uint)tip.id;
            tip.pos = center;
            tip.offset = half;
            tip.hasPos = true;
            ToolTip_Request(tip);
        }

        notify_parent(TEXT_MOUSE_OVER, 0);
        return true;
    }

    public string? get_text()
    {
        return block!.text.str;
    }

    public void set_text(string? text)
    {
        block!.set_size(width, get_position().Z);
        block.set_text(text);
    }

    public void set_text_ascii(string? text)
    {
        block!.set_size(width, get_position().Z);
        block.set_number(text);
    }

    public TextBlock? get_block()
    {
        return block;
    }

    public void set_block(TextBlock? block)
    {
        this.block = block;
    }

    public void set_text_ids(uint ids)
    {
        if (ids != 0)
        {
            WString text = new();
            AssignResource(text, ids);
            set_text(text.str);
        }
        else
        {
            set_text("");
        }
    }

    public void set_font(IFont? font)
    {
        block!.set_font(font);
    }

    public void set_font(string? nickname)
    {
        IFont? font = Font.FindFont(nickname);
        if (font != null)
        {
            block!.set_font(font);
        }
    }

    public void place_box(TextBox box, in Vector pos, in ScreenPoint extent)
    {
        if (keepPlace)
        {
            if (cachedWidth != screenWidth)
            {
                cachedValid = false;
            }
            if (!cachedValid)
            {
                cachedValid = true;
                cachedPos = Font.ToScreen(pos);
                cachedPos.x += (extent.x - block!.get_size().width) * 0.5f;
                cachedWidth = screenWidth;
            }
            box.x = cachedPos.x;
            box.y = cachedPos.y;
            box.halign = TextBox.ALIGN_NEAR;
        }
        else
        {
            box.halign = justification;
            ScreenPoint at = Font.ToScreen(pos);
            box.x = at.x;
            box.y = at.y;
        }
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_NEURONET) == 0 ||
            GetConfigOption((int)CONFIG_DRAW_TEXT_CONTROLS) == 0)
        {
            return;
        }
        draw_Own();

        if (typing)
        {
            if (fullText.empty())
            {
                fullText.CopyFrom(get_text());
            }
            if (!fullText.empty())
            {
                if (typedChars > MAX_TYPED_CHARS)
                {
                    typedChars = MAX_TYPED_CHARS;
                    typing = false;
                    stop_typing();
                }
                string buffer = Text.Fit(fullText.str, typedChars);
                set_text(buffer);
            }
        }

        Vector pos = get_position();
        block!.set_size(width, pos.Z);
        if (block.get_line_count() == 0)
        {
            return;
        }
        if (block.font == null)
        {
            set_font(Font.FindFont("Normal"));
        }

        if (block.font != null)
        {
            if (-pos.Z < 0.001f)
            {
                return;
            }

            if (customColor)
            {
                Font.SetColor(customRGBA);
            }
            else if (highlight)
            {
                Font.SetColor(colorYellow);
            }
            else if (!active)
            {
                Font.SetColor(new RGBA(128, 128, 128, 255));
            }
            else
            {
                Font.SetColor(color);
                if (clickable)
                {
                    Vector ray = default;
                    MouseDirection(ref ray);
                    if (hit_test(ray) && mouseBlink)
                    {
                        Font.SetColor(BlinkColor());
                    }
                }
            }

            lineCount = block.get_line_count();

            ScreenPoint extent = Font.SizeToScreen(width, height, pos.Z);
            TextBox box = new();
            box.w = extent.x;
            box.h = extent.y;
            box.valign = TextBox.ALIGN_NEAR;
            place_box(box, pos, extent);
            box.draw(block, cutLeft, cutRight);
        }
        glDisable(GL_DEPTH_TEST);
    }

    public void keep_place(bool keep, bool reset)
    {
        keepPlace = keep;
        if (reset)
        {
            cachedValid = false;
        }
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!clickable)
        {
            return false;
        }

        bool left = @event!.key == KEY_BUTTON0;
        if (left && @event.type == WINEVENT_DOUBLE_CLICKED)
        {
            notify_parent(WIN_DOUBLE_CLICKED, 0);
        }

        if (captured)
        {
            captured = false;
            Win3D_ReleaseCapture(this);
            if (left && @event.type == WINEVENT_RELEASED)
            {
                notify_parent(WIN_CLICKED, 0);
                return true;
            }
        }

        if (left && @event.type != WINEVENT_RELEASED)
        {
            captured = true;
            Win3D_SetCapture(this);
            return true;
        }
        return false;
    }

    public override void move_to(in Vector position)
    {
        this.position = position;
        hardpointFound = true;
        Vector at = get_hardpoint_position();
        if (!topLeft)
        {
            at.X -= width * 0.5f;
            at.Y += height * 0.5f;
        }
        base.move_to(attached ? at + position : position);
        if (width > 0.0f)
        {
            block!.set_size(width, get_position().Z);
        }
    }

    public override void turn_to(in Matrix3 orientation)
    {
        hardpointFound = true;
        transform.Orientation = orientation * get_hardpoint_orientation();
    }

    public override void update_disabled()
    {
        base.update_disabled();
        stop_typing();
    }

    public override void update()
    {
        base.update();

        if (typing && !block!.lines.empty() && visible && !Timing_IsGameSuspended())
        {
            if (fullText.empty())
            {
                fullText.CopyFrom(get_text());
            }
            if (!fullText.empty())
            {
                if (typeTime == 0.0f)
                {
                    InterfaceSound_PlayLooped(INTERFACE_SOUND_TYPING);
                    if (!typingSound)
                    {
                        typingSound = true;
                        textTypingCount++;
                    }
                }
                typeTime = (float)(typeTime + Timing_GetDelta());
                int length = (int)fullText.length();
                while (typeTime > typeInterval)
                {
                    typeTime -= typeInterval;
                    typedChars++;
                    if (typedChars >= length)
                    {
                        typing = false;
                        stop_typing();
                    }
                }
            }
        }
        else if (typingSound && (!visible || block!.lines.empty()))
        {
            stop_typing();
        }

        if (blinking)
        {
            blinkTime = (float)(blinkTime + Timing_GetDelta());
            while (blinkTime > 1.0f)
            {
                blinkTime -= 1.0f;
                blinkState = !blinkState;
            }
            customRGBA = blinkState ? blinkColor1 : blinkColor2;
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_BLINK:
                blinking = arg1 != 0;
                if (blinking)
                {
                    customColor = true;
                }
                return 0;

            case TEXT_TYPE:
                stop_typing();
                typing = false;
                typedChars = 1;
                typeTime = 0.0f;
                fullText.clear();
                if (arg1 == 1)
                {
                    typing = true;
                    typeInterval = arg2.AsUInt() * 0.001f;
                }
                return 0;

            case WIN_SET_COLOR:
                customRGBA = (RGBA)arg1.Ref!;
                customColor = arg2 == 1;
                return 0;

            case WIN_SET_OFFSET:
                offset = (Vector)arg1.Ref!;
                if (@object.instance != -1)
                {
                    Vector at = get_hardpoint_position();
                    if (!topLeft)
                    {
                        at.X -= width * 0.5f;
                        at.Y += height * 0.5f;
                    }
                    base.move_to(attached ? at + offset : offset);
                }
                return 0;

            case TEXT_SET_CLICKABLE:
                clickable = arg1 != 0;
                return 0;

            case TEXT_SET_IDS:
                set_text_ids(arg1.AsUInt());
                fullText.clear();
                return 0;

            case TEXT_SET_TEXT:
                set_text(arg1.AsObject<string>());
                fullText.clear();
                return 0;

            case TEXT_GET_LENGTH:
                return (int)block!.text.length();

            case WIN_SET_SELECTED:
                highlight = arg1 != 0;
                return 0;

            case TEXT_GET_LINES:
                return lineCount;

            case TEXT_SET_CUT:
                cutLeft = global::System.BitConverter.UInt32BitsToSingle(arg1.AsUInt());
                cutRight = global::System.BitConverter.UInt32BitsToSingle(arg2.AsUInt());
                return 0;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public void set_width(float width)
    {
        this.width = width;
        block!.set_size(width, get_position().Z);
    }

    public void set_max_lines(uint count)
    {
        block!.max_lines = count;
    }
}

internal static partial class TextControl_cpp
{
    internal const int MAX_TYPED_CHARS = 1023;

    public partial class EditControl : TextControl
    {
        public void tell_parent(string? text, uint enter)
        {
            if (parent == null)
            {
                return;
            }
            WinControl? control = parent.as_control();
            if (control != null)
            {
                control.handle_message(EDIT_CHANGED, MsgArg.Of(text), enter);
            }
        }

        public void append_char(char c)
        {
            WString text = new();
            text.CopyFrom(get_text());
            uint length = text.length();
            text.reserve(length + 2);
            text.str += c;
            set_text(text.str);
        }

        public float cursorTime = 0.0f;
        public bool cursorShown = false;
        public int maxLength = -1;
        public bool editing = true;
        public bool digitsOnly = false;
    }

    internal static WINFACTORY<TextControl> textFactory;
    internal static WINFACTORY<EditControl> editFactory;

    public partial class EditControl
    {
        public override bool on_key(int key, in WinKey state)
        {
            if (!active || !editing)
            {
                return false;
            }

            if (key == VK_RETURN)
            {
                if (state.up)
                {
                    if (parent != null)
                    {
                        hide_cursor();
                        cursorTime = 0.0f;
                        tell_parent(block!.text.str, 1);
                    }
                    return true;
                }
            }
            else if (key == VK_BACK)
            {
                if (state.down)
                {
                    return true;
                }
                hide_cursor();
                cursorTime = 0.0f;

                WString text = new();
                text.CopyFrom(get_text());
                int length = (int)text.length();
                if (length > 0)
                {
                    text.str = text.str!.Substring(0, length - 1);
                    set_text(text.str);
                }
                tell_parent(length - 1 > 0 ? block!.text.str : null, 0);
                return true;
            }

            char c = (char)0;
            if (key >= VK_NUMPAD0 && key <= VK_NUMPAD9)
            {
                c = (char)('0' + (key - VK_NUMPAD0));
            }
            else
            {
                global::System.Span<byte> keys = stackalloc byte[256];
                global::System.Span<char> chars = stackalloc char[2];
                if (global::Liberty.Platform.Keyboard.GetKeyboardState(keys) &&
                    global::Liberty.Platform.Keyboard.ToUnicode((uint)key,
                        global::Liberty.Platform.Keyboard.MapVirtualKey((uint)key, MAPVK_VK_TO_VSC), keys, chars, 4) == 1 &&
                    chars[0] >= ' ')
                {
                    c = chars[0];
                }
            }

            if (digitsOnly && (c < '0' || c > '9'))
            {
                return false;
            }
            if (state.down)
            {
                return true;
            }
            if (maxLength > 0)
            {
                WString text = new(get_text());
                if (text.str!.Length + 1 > maxLength)
                {
                    return true;
                }
            }

            if (c != 0)
            {
                hide_cursor();
                cursorTime = 0.0f;
                append_char(c);
                tell_parent(block!.text.str, 0);
            }
            return true;
        }

        public void hide_cursor()
        {
            if (!cursorShown)
            {
                return;
            }

            WString text = new();
            text.CopyFrom(get_text());
            uint length = text.length();
            if (length > 0)
            {
                text.str = text.str!.Substring(0, (int)length - 1);
                set_text(text.str);
            }
            cursorShown = false;
        }

        public override void update()
        {
            if (!editing)
            {
                return;
            }

            cursorTime = (float)(cursorTime + Timing_GetDelta());
            while (cursorTime >= 0.5f)
            {
                cursorTime -= 0.5f;
                if (!cursorShown)
                {
                    append_char('|');
                    cursorShown = true;
                }
                else
                {
                    hide_cursor();
                }
            }
            base.update();
        }

        public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
        {
            switch (message)
            {
                case EDIT_SET_DIGITS:
                    digitsOnly = (arg1.Value & 1) != 0;
                    return 1;

                case EDIT_SET_ACTIVE:
                    if (arg1 == 0)
                    {
                        editing = false;
                        hide_cursor();
                    }
                    else
                    {
                        editing = true;
                        if (arg2.Value != 0)
                        {
                            maxLength = arg2.AsInt();
                        }
                    }
                    return 1;

                case TEXT_SET_TEXT:
                    cursorShown = false;
                    break;
            }
            return base.handle_message(message, arg1, arg2);
        }
    }
}
