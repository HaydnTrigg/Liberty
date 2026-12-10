
namespace Liberty.Client;
using static Liberty.Client.RichDisplay_cpp;

public partial class RichTextDC
{
    public void release()
    {
        if (dc != 0)
        {
            if (old != 0)
            {
                global::Liberty.Platform.Gdi.SelectObject(dc, old);
            }
            if (bitmap != 0)
            {
                global::Liberty.Platform.Gdi.DeleteObject(bitmap);
            }
            global::Liberty.Platform.Gdi.DeleteDC(dc);
        }
        width = height = -1;
        old = 0;
        bitmap = 0;
        dc = 0;
    }
}

public partial class BaseRichTextWin
{
    public BaseRichTextWin()
    {
        outline = false;
        frozen = false;
        defaultOutlineColor.CopyTo(outlineColor, 0);
        scrollX = scrollY = 0;
        set_origin(0, 0);
        scrollV = scrollH = null;
        autoScrollBar = false;
        scrollSize = 0.02f;
        margin = 0.002f;
        textHeight = 0;
        pitch = 0;
        verticalAlign = RICHTEXT_ALIGN_SCROLL;
        noHit = false;
        hasTip = false;
        tip.clear();
        tip.id = ToolTip_ObjectId(this);
        tip.ids = 0;
        set_follow_end(false);
        width = height = 0.0f;
        left = top = right = bottom = 0.0f;
        rect.Left = rect.Right = rect.Top = rect.Bottom = pixelWidth = pixelHeight = 0;
        alpha = 1.0f;
        textOffset = default;
        dirtyLayout = dirtyImage = false;
        invalidate(true, true);
    }

    protected override void Destruct()
    {
        tip.Delete();
        image.Dispose();
        dc.Delete();
        trc.Delete();
        lines.Delete();
        unknown368.Delete();
        base.Destruct();
    }

    public void set_outline(bool value)
    {
        outline = value;
    }

    public void set_outline_color(in RGBA color)
    {
        outlineColor[0] = color.r;
        outlineColor[1] = color.g;
        outlineColor[2] = color.b;
        outlineColor[3] = color.a;
    }

    public void set_no_hit(bool value)
    {
        noHit = value;
    }

    public void set_has_tip(bool value)
    {
        hasTip = value;
    }

    public virtual ToolTipInfo? get_tool_tip()
    {
        return tip;
    }

    public void set_scroll(int x, int y)
    {
        bool changed = false;
        if (x != scrollX && x >= 0)
        {
            scrollX = x;
            changed = true;
        }
        if (y != scrollY && y >= 0)
        {
            scrollY = y;
            changed = true;
        }
        if (changed)
        {
            set_origin(-scrollY, -scrollX);
            invalidate(true, false);
            if (scrollV != null)
            {
                scrollV.set_pos((float)scrollY);
            }
            if (scrollH != null)
            {
                scrollH.set_pos((float)scrollX);
            }
        }
    }

    public void get_scroll(ref int x, ref int y)
    {
        x = scrollX;
        switch (verticalAlign)
        {
            case RICHTEXT_ALIGN_SCROLL:
                y = scrollY;
                break;
            case RICHTEXT_ALIGN_TOP:
                y = 0;
                break;
            case RICHTEXT_ALIGN_CENTER:
                y = -((pixelHeight - textHeight) / 2);
                break;
            case RICHTEXT_ALIGN_BOTTOM:
                y = textHeight - pixelHeight;
                break;
            default:
                y = 0;
                break;
        }
    }

    public void set_auto_scroll_bar(bool value)
    {
        autoScrollBar = value;
        invalidate(true, true);
    }

    public void scroll_to_end()
    {
        set_scroll(scrollX, textHeight > pixelHeight ? textHeight - pixelHeight : 0);
    }

    public void scroll_to_start()
    {
        set_scroll(scrollX, 0);
    }

    public void set_follow_end(bool value)
    {
        followEnd = value;
    }

    public void set_vertical_align(int value)
    {
        verticalAlign = value;
        invalidate(true, false);
    }

    public void set_frozen(bool value)
    {
        frozen = value;
    }

    public UIScroll? create_scroll_bar()
    {
        UIPage.ScrollParams desc = new();
        desc.height = height;
        desc.width = scrollSize;
        desc.first = 0.0f;
        desc.last = (float)(textHeight < pixelHeight ? pixelHeight : textHeight);
        desc.step = (float)(pixelHeight / 10);
        desc.page = (float)pixelHeight;
        desc.horizontal = false;

        UIScroll? scroll = (UIScroll?)Win3D_CreateWindow(CFormat.Sprintf("ScrollV_%d", scrollBarCount++), "UIScroll",
            this, MsgArg.Of(desc));
        if (scroll != null)
        {
            scroll.set_offset(transform.Orientation * new Vector(margin + width, 0.0f, 0.0f));
            scroll.place(transform);
        }
        return scroll;
    }

    public void show_scroll_bar(bool value)
    {
        if (value)
        {
            if (scrollV == null)
            {
                scrollV = create_scroll_bar();
                if (scrollV != null)
                {
                    scrollV.set_pos((float)scrollY);
                }
            }
        }
        else if (scrollV != null)
        {
            scrollV.Delete();
            scrollV = null;
        }
    }

    public float get_margin()
    {
        return margin;
    }

    public void set_position(in Vector position)
    {
        Vector old = textOffset;
        textOffset = position;
        base.move_to(transform.Translation - old + textOffset);
    }

    public void set_size(float width, float height)
    {
        this.width = width;
        this.height = height;
        if (scrollV != null)
        {
            scrollV.set_size(scrollSize, height);
            Transform t = Transform.Identity;
            t.Translation = new Vector(this.width, 0.0f, 0.0f);
            scrollV.place(transform * t);
        }
        if (scrollH != null)
        {
            scrollH.set_size(this.width, scrollSize);
            Transform t = Transform.Identity;
            t.Translation = new Vector(0.0f, this.height, 0.0f);
            scrollH.place(transform * t);
        }
    }

    public void update_rect()
    {
        ClientDALib.Pipeline.GetViewport(out int vx, out int vy, out int vw, out int vh);
        global::Liberty.Rendering.PipelineExtensions.GetProjection(ClientDALib.Pipeline, out Matrix4 projection);

        Vector corner = transform.RotateTranslate(new Vector(0.0f, 0.0f, 0.0f));
        Vector4 p = projection * new Vector4(corner.X, corner.Y, corner.Z, 1.0f);
        if (p.W == 0.0f)
        {
            return;
        }
        p *= 1.0f / p.W;

        Vector corner2 = transform.RotateTranslate(new Vector(width, -height, 0.0f));
        Vector4 p2 = projection * new Vector4(corner2.X, corner2.Y, corner2.Z, 1.0f);
        if (p2.W == 0.0f)
        {
            return;
        }
        left = corner.X;
        right = corner2.X;
        top = corner.Y;
        bottom = corner2.Y;
        p2 *= 1.0f / p2.W;

        rect.Left = FloatToInt((1.0f - p.X) * vw * 0.5f + vx);
        rect.Top = FloatToInt((p.Y + 1.0f) * vh * 0.5f + vy);
        rect.Right = FloatToInt((1.0f - p2.X) * vw * 0.5f + vx);
        rect.Bottom = FloatToInt((p2.Y + 1.0f) * vh * 0.5f + vy);

        int oldWidth = pixelWidth;
        int oldHeight = pixelHeight;
        pixelWidth = rect.Right - rect.Left;
        pixelHeight = rect.Bottom - rect.Top;
        int w2 = PowerOfTwo(pixelWidth);
        int h2 = PowerOfTwo(pixelHeight);
        if (h2 > 0 && w2 > 0 && (dc.get_height() != h2 || dc.get_width() != w2))
        {
            dc.release();
            dc.create(w2, h2);
            dirtyImage = true;
            pitch = dc.get_width() * sizeof(ushort);
            if ((pitch & 3) != 0)
            {
                pitch = pitch - (pitch & 3) + 4;
            }

            byte[] pixels = new byte[pitch * dc.get_height()];
            PixelFormatID sourceFormat = new(16, 5, 5, 5, 1);
            PixelFormatID textureFormat = new(16, 5, 5, 5, 1);
            global::Liberty.Client.Ximage.BIGIMAGEDESC desc = new(ClientDALib.Pipeline, ClientDALib.TextureLib, ref textureFormat.pf, pixels, ref sourceFormat.pf, dc.get_width(),
                dc.get_height(), pitch, QuadCache.DrawImage);
            global::Liberty.Client.Ximage.BigImage? instance = global::Liberty.Client.Ximage.BigImage.Create(desc);
            if (instance != null)
            {
                if ((image.Out() = instance) == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/RichDisplay.cpp", 363,
                        "Failed to query IBigImage2 interface.\n");
                }
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/RichDisplay.cpp", 367,
                    "Failed to create BigImage instance.\n");
            }
        }
        if (oldWidth != pixelWidth || oldHeight != pixelHeight)
        {
            invalidate(true, true);
        }
        trc.bind_to_dc(dc.get_dc());
    }

    public DeviceTRC get_context()
    {
        return trc;
    }

    public void invalidate(bool image, bool layout)
    {
        dirtyLayout = dirtyLayout || layout;
        if (dirtyLayout)
        {
            dirtyImage = true;
        }
        else
        {
            dirtyImage = dirtyImage || image;
        }
    }

    public void layout()
    {
        if (dc.get_dc() == 0 || !dirtyLayout)
        {
            return;
        }

        trc.reset_to_default();
        trc.set_pos_v(0);
        trc.set_pos_h(0);
        lines.nodes.clear();
        textHeight = pixelHeight;
        layout_lines();
        if (autoScrollBar)
        {
            if (scrollV != null)
            {
                if (textHeight <= pixelHeight)
                {
                    show_scroll_bar(false);
                }
            }
            else if (textHeight > pixelHeight)
            {
                show_scroll_bar(true);
            }
        }
        if (scrollV != null)
        {
            scrollV.set_range(0.0f, (float)(textHeight > pixelHeight ? textHeight : pixelHeight));
        }
        if (followEnd && (float)(textHeight - pixelHeight) - scrollY <= 60.0f)
        {
            scroll_to_end();
        }
        dirtyLayout = false;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        bool result = base.setup(parent, 0);
        left = top = right = bottom = 0.0f;
        rect.Left = rect.Right = rect.Top = rect.Bottom = pixelWidth = pixelHeight = 0;
        textOffset = default;
        invalidate(true, true);
        width = 0.4f;
        height = 0.3f;
        update_rect();
        return result;
    }

    public override bool hit_test(in Vector mouse)
    {
        if (noHit)
        {
            return false;
        }

        Vector p = mouse * (transform.Translation.Z / mouse.Z);
        float x = p.X - transform.Translation.X;
        if (x < 0.0f || x > right - left)
        {
            return false;
        }
        float y = transform.Translation.Y - p.Y;
        return y >= 0.0f && y <= top - bottom;
    }

    public override void draw()
    {
        if (!visible)
        {
            return;
        }

        update_rect();
        if ((dirtyImage || dirtyLayout) && pixelWidth > 0 && pixelHeight > 0)
        {
            global::Liberty.Platform.Gdi.SelectClipRgn(dc.get_dc(), 0);
            global::Liberty.Platform.Interop.Rect all = default;
            all.Top = 0;
            all.Bottom = dc.get_height();
            all.Left = 0;
            all.Right = dc.get_width();
            nint brush = global::Liberty.Platform.Gdi.CreateSolidBrush(0x000000);
            global::Liberty.Platform.Gdi.FillRect(dc.get_dc(), in all, brush);
            if (brush != 0)
            {
                global::Liberty.Platform.Gdi.DeleteObject(brush);
            }

            if (scrollV != null)
            {
                scrollV.set_page((float)pixelHeight);
                scrollV.set_step((float)(pixelHeight / 10));
            }
            layout();
            switch (verticalAlign)
            {
                case RICHTEXT_ALIGN_BOTTOM:
                    set_origin(pixelHeight - textHeight, -scrollX);
                    break;
                case RICHTEXT_ALIGN_CENTER:
                    set_origin((pixelHeight - textHeight) / 2, -scrollX);
                    break;
                case RICHTEXT_ALIGN_TOP:
                    set_origin(0, -scrollX);
                    break;
            }
            trc.reset_to_default();
            trc.set_pos_v(0);
            trc.set_pos_h(0);
            lines.execute(trc, true);

            int rows = dc.get_height();
            int size = rows * pitch;
            byte[] pixels = new byte[size];
            global::Liberty.Platform.Gdi.BITMAPINFO info = default;
            info.bmiHeader.biSize = (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<global::Liberty.Platform.Gdi.BITMAPINFOHEADER>();
            info.bmiHeader.biWidth = dc.get_width();
            info.bmiHeader.biHeight = -rows;
            info.bmiHeader.biPlanes = 1;
            info.bmiHeader.biBitCount = 16;
            info.bmiHeader.biCompression = 0;
            info.bmiHeader.biSizeImage = (uint)size;
            global::Liberty.Platform.Gdi.SelectObject(dc.dc, dc.old);
            int copied = global::Liberty.Platform.Gdi.GetDIBits(dc.dc, dc.bitmap, 0, (uint)rows, pixels, ref info, 0);
            global::Liberty.Platform.Gdi.SelectObject(dc.dc, dc.bitmap);
            if (copied != 0)
            {
                for (int y = 0; y < rows; y++)
                {
                    global::System.Span<ushort> row = global::System.Runtime.InteropServices.MemoryMarshal.Cast<byte, ushort>(global::System.MemoryExtensions.AsSpan(pixels, y * pitch));
                    for (int x = 0; x < dc.get_width(); x++)
                    {
                        if (row[x] != 0)
                        {
                            row[x] |= 0x8000;
                        }
                    }
                }
            }

            if (!frozen && image.ptr != null)
            {
                PixelFormatID format = new(16, 5, 5, 5, 1);
                if (image.ptr.UpdateTextures(pixels, ref format.pf, (uint)dc.get_width(), (uint)dc.get_height(), pitch) == global::Liberty.Files.FileSystems.GenResult.Ok)
                {
                    dirtyImage = false;
                }
                else
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : ERROR:General:%s", "Lancer/Interface/RichDisplay.cpp", 528,
                        "Failed to set BigImage from a buffer.\n");
                }
            }
        }

        draw_model();
        if (image.ptr != null)
        {
            Vector white = new(1.0f, 1.0f, 1.0f);
            image.ptr.SetAlpha(alpha);
            image.ptr.SetColor(ref white);

            global::Liberty.Platform.Interop.Rect dest = default;
            dest.Top = rect.Top;
            dest.Left = rect.Left;
            dest.Bottom = rect.Bottom + 1;
            dest.Right = rect.Right + 1;
            global::Liberty.Platform.Interop.Rect source = default;
            source.Top = 0;
            source.Left = 0;
            source.Bottom = rect.Bottom - rect.Top + 1;
            source.Right = rect.Right - rect.Left + 1;
            image.ptr.RenderRects(source, dest);

            if (outline)
            {
                glDisable(GL_DEPTH_TEST);
                glDisable(GL_CULL_FACE);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
                ClientDALib.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
                glWorldTransform(null, transform);
                glColor4ubv(outlineColor);
                glDisable(GL_TEXTURE_2D);
                glBegin(GL_LINE_LOOP);
                glVertex3f(0.0f, 0.0f, 0.0f);
                glVertex3f(get_width(), 0.0f, 0.0f);
                glVertex3f(get_width(), -height, 0.0f);
                glVertex3f(0.0f, -height, 0.0f);
                glEnd();
                glEnable(GL_DEPTH_TEST);
                glDepthMask(1);
            }
        }
        draw_Own();
        post_draw();
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == SCROLL_MOVED)
        {
            UIScroll? scroll = arg1.Ref as UIScroll;
            if (scroll == scrollV || scroll == scrollH)
            {
                int x = 0;
                int y = 0;
                get_scroll(ref x, ref y);
                if (scroll == scrollV)
                {
                    y = FloatToInt(scroll.get_pos());
                }
                else
                {
                    x = FloatToInt(scroll.get_pos());
                }
                set_scroll(x, y);
                return true;
            }
        }
        return base.handle_command(command, arg1, arg2);
    }

    public override void move_to(in Vector position)
    {
        base.move_to(textOffset + position);
    }

    public override void update()
    {
        RequestToolTip(this);
        base.update();
    }

    public override void update_disabled()
    {
        RequestToolTip(this);
        base.update_disabled();
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message != WIN_SET_OFFSET)
        {
            return base.handle_message(message, arg1, arg2);
        }
        set_position((Vector)arg1.Ref!);
        return 1;
    }
}

public partial class RichTextWin
{
    public RichTextWin()
    {
        dirtyLayout = dirtyImage = false;
        wrap = true;
    }

    protected override void Destruct()
    {
        list.Delete();
        base.Destruct();
    }

    public override bool layout_lines()
    {
        LayoutRichText(trc, list, pixelWidth - TEXT_MARGIN * 2, lines, TEXT_MARGIN, 0, false, ref textHeight, wrap);
        return true;
    }

    public void clear()
    {
        if (!list.nodes.empty())
        {
            list.nodes.clear();
            invalidate(true, true);
        }
    }

    public void append(RenderDisplayList other)
    {
        if (!other.nodes.empty())
        {
            foreach (RDLNodePtr node in other.nodes)
            {
                list.nodes.push_back(node.Clone());
            }
            invalidate(true, true);
        }
    }

    public void append(RDLNode node)
    {
        list.nodes.push_back(new RDLNodePtr(node));
        invalidate(true, true);
    }

    public void set_wrap(bool value)
    {
        wrap = value;
    }

    public override void update()
    {
        list.update((float)Timing_GetDelta());
        base.update();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        bool result = base.setup(parent, param);
        list.nodes.clear();
        return result;
    }

    public virtual void setup_text(Win3D? parent, string? text, float width, float height)
    {
        setup(parent, 0);
        this.width = width;
        this.height = height;
        list.nodes.push_back(new RDLNodePtr(new TextNode()));
        list.nodes.back().node!.ToTextNode()!.set_text(text!, -1);
    }
}

public partial class RichTextEditWin
{
    public RichTextEditWin()
    {
        cursor = selectionStart = selectionEnd = 0;
        cursorOn = true;
        blinkPeriod = CURSOR_BLINK_TIME;
        blinkTime = CURSOR_BLINK_TIME;
        unknown4A8 = 4;
        cursorColor = new RGBA(255, 255, 255, 255);
        attributes.CopyFrom(new TextRenderAttributes(0, 0xFFFFFF));
        cursorScale = CURSOR_SCALE;
        styleKeys = -1;
        password = false;
        useStyle = false;
        maxLength = 0;
        passCancel = true;
        replacement = '_';
        whitelist = false;
        caseMode = RICHTEXT_CASE_NONE;
        imeEnabled = true;
    }

    protected override void Destruct()
    {
        style.Delete();
        text.Delete();
        prefix.Delete();
        Event.Handler.Destruct(this);
        base.Destruct();
    }

    public void set_max_length(int length)
    {
        if (length >= 0)
        {
            maxLength = length;
        }
    }

    public void set_use_style(bool value)
    {
        bool changed = value != useStyle;
        useStyle = value;
        if (changed)
        {
            rebuild();
        }
    }

    public void set_password(bool value)
    {
        bool changed = value != password;
        password = value;
        if (changed)
        {
            rebuild();
        }
    }

    public void set_ime(bool value)
    {
        imeEnabled = value;
        if (KeyMap_GetHandler() == this)
        {
            global::Liberty.Platform.Ime.Enable(value);
        }
    }

    public void set_pass_cancel(bool value)
    {
        if (passCancel == value)
        {
            return;
        }

        passCancel = value;
        if (KeyMap_GetHandler() == this)
        {
            if (passCancel)
            {
                ((Event.Handler)this).remove(USER_CANCEL);
            }
            else
            {
                ((Event.Handler)this).add(USER_CANCEL);
            }
        }
    }

    public void clear_text()
    {
        chars.clear();
        cursor = selectionStart = selectionEnd = 0;
        rebuild();
    }

    public void set_text(string? text, in RGBA color)
    {
        chars.clear();
        RichTextEditChar c = new();
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in color))
        {
            c.attributes.value = (uint)(color.r | (color.g << 8) | (color.b << 16) | (color.a << 24));
        }
        else
        {
            c.attributes.CopyFrom(attributes);
        }
        for (int p = 0; CRuntime.CharAt(text!, p) != 0; p++)
        {
            if (maxLength != 0 && (uint)chars.size() >= (uint)maxLength)
            {
                break;
            }
            c.ch = ConvertChar(this, text![p]);
            chars.push_back(c.Clone());
        }
        cursor = selectionStart = selectionEnd = chars.size();
        rebuild();
    }

    public int get_text(ref string buffer, int size)
    {
        int length = chars.size();
        if (size <= 0)
        {
            return length;
        }

        int count = size - 1 < length ? size - 1 : length;
        char[] copy = new char[count];
        for (int i = 0; i < count; i++)
        {
            copy[i] = chars[i].ch;
        }
        buffer = new string(copy);
        return count + 1;
    }

    public virtual void setup_edit(Win3D? parent, float width, float height)
    {
        setup(parent, 0);
        this.width = width;
        this.height = height;
    }

    public override void update()
    {
        base.update();
        blinkTime -= (float)Timing_GetDelta();
        if (blinkTime <= 0.0f)
        {
            cursorOn = !cursorOn;
            while (blinkTime < 0.0f)
            {
                blinkTime += blinkPeriod;
            }
        }
    }

    public override void draw()
    {
        base.draw();
        if (!visible || KeyMap_GetHandler() != this)
        {
            return;
        }

        glDepthMask(0);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_CULL_FACE);
        glDisable(GL_BLEND);
        glPushProjection();
        glOrthoScreen();
        trc.reset_to_default();
        trc.set_pos_v(0);
        trc.set_pos_h(0);
        float x = 0.0f;
        float y = 0.0f;
        float h = 0.0f;
        if (lines.get_element_pos(trc, prefix.get_element_count() + cursor, ref x, ref y, ref h))
        {
            int scrollLeft = 0;
            int scrollTop = 0;
            get_scroll(ref scrollLeft, ref scrollTop);
            x -= scrollLeft;
            h = h * cursorScale - CURSOR_INSET * 2;
            y = y - scrollTop + CURSOR_INSET;
            if (x >= 0.0f && pixelWidth > x && y < pixelHeight && -h < y)
            {
                if (y < 0.0f)
                {
                    h += y;
                    y = 0.0f;
                }
                else if (y + h >= pixelHeight)
                {
                    h = pixelHeight - y;
                }
                x += rect.Left;
                y += rect.Top;
                if (imeEnabled)
                {
                    global::Liberty.Platform.Ime.SetCaret(FloatToInt(x), FloatToInt(y), FloatToInt(h));
                }
                if (cursorOn)
                {
                    glColor4ubv(stackalloc byte[] { cursorColor.r, cursorColor.g, cursorColor.b, cursorColor.a });
                    glDisable(GL_TEXTURE_2D);
                    glBegin(GL_LINES);
                    glVertex3f(x, y, 0.0f);
                    glVertex3f(x, y + h, 0.0f);
                    glEnd();
                }
            }
        }
        glPopProjection();
        glEnable(GL_DEPTH_TEST);
        glDepthMask(1);
    }

    public void focus()
    {
        show();
        KeyMap_PushHandler(this);
        ((Event.Handler)this).add(USER_KEY);
        ((Event.Handler)this).add(USER_CHAR);
        if (passCancel)
        {
            ((Event.Handler)this).remove(USER_CANCEL);
        }
        else
        {
            ((Event.Handler)this).add(USER_CANCEL);
        }
        global::Liberty.Platform.Ime.Enable(imeEnabled);
        on_focus();
    }

    public void unfocus(bool hide)
    {
        on_unfocus();
        ((Event.Handler)this).remove(USER_KEY);
        ((Event.Handler)this).remove(USER_CHAR);
        ((Event.Handler)this).remove(USER_CANCEL);
        KeyMap_RemoveHandler(this);
        if (hide)
        {
            base.hide();
        }
        global::Liberty.Platform.Ime.Enable(false);
    }

    public void set_case_mode(int mode)
    {
        caseMode = mode;
    }

    public void set_whitelist(bool value)
    {
        whitelist = value;
    }

    public void add_invalid_chars(string? chars, int count)
    {
        if (chars != null)
        {
            while (count-- != 0)
            {
                charSet.insert(CRuntime.CharAt(chars, count));
            }
        }
    }

    public void set_replacement(char ch)
    {
        replacement = ch;
    }

    public virtual bool handle(int @event)
    {
        switch (@event)
        {
            case USER_CANCEL:
                if (KeyMap_GetState()!.message != 0)
                {
                    KeyMap_SendEvent(USER_CANCEL, false);
                    return true;
                }
                return false;
            case USER_CHAR:
                return handle_char(KeyMap_GetState());
            case USER_KEY:
                return handle_key(KeyMap_GetState());
            default:
                return false;
        }
    }

    public virtual bool handle_key(KeyMapState? state)
    {
        if (!active)
        {
            return false;
        }
        if (!state.down)
        {
            return false;
        }

        bool handled = false;
        if (selectionStart == selectionEnd)
        {
            bool styleKey = !useStyle && (state.modifiers & CONTROL_HELD) != 0;
            handled = true;
            switch (state.key)
            {
                case 'B':
                    if (styleKey && (styleKeys & 1) != 0)
                    {
                        attributes.bold_ = (byte)(attributes.bold_ == 0 ? 1 : 0);
                    }
                    else
                    {
                        handled = false;
                    }
                    break;
                case 'I':
                    if (styleKey && (styleKeys & 2) != 0)
                    {
                        attributes.italic_ = (byte)(attributes.italic_ == 0 ? 1 : 0);
                    }
                    else
                    {
                        handled = false;
                    }
                    break;
                case 'U':
                    if (styleKey && (styleKeys & 4) != 0)
                    {
                        attributes.underline_ = (byte)(attributes.underline_ == 0 ? 1 : 0);
                    }
                    else
                    {
                        handled = false;
                    }
                    break;
                case VK_ADD:
                    if (styleKey && (styleKeys & 0xF8) != 0)
                    {
                        if (attributes.face < 31)
                        {
                            attributes.face++;
                        }
                    }
                    else
                    {
                        handled = false;
                    }
                    break;
                case VK_SUBTRACT:
                    if (styleKey && (styleKeys & 0xF8) != 0)
                    {
                        if (attributes.face > 0)
                        {
                            attributes.face--;
                        }
                    }
                    else
                    {
                        handled = false;
                    }
                    break;
                case VK_LEFT:
                    set_cursor(cursor - 1);
                    break;
                case VK_RIGHT:
                    set_cursor(cursor + 1);
                    break;
                case VK_BACK:
                    if (cursor > 0)
                    {
                        set_cursor(cursor - 1);
                        chars.erase(CharAt(chars, cursor));
                        rebuild();
                    }
                    break;
                case VK_TAB:
                case VK_INSERT:
                    handled = false;
                    break;
                case VK_HOME:
                    set_cursor(0);
                    break;
                case VK_END:
                    set_cursor(chars.size());
                    break;
                case VK_DELETE:
                {
                    StdVector<RichTextEditChar>.Iterator it = CharAt(chars, cursor);
                    if (it != chars.end())
                    {
                        chars.erase(it);
                        set_cursor(cursor);
                        rebuild();
                    }
                    break;
                }
                case VK_ESCAPE:
                    if (parent != null)
                    {
                        parent.handle_command(RICHTEXTEDIT_CANCEL, MsgArg.Of(this), 0);
                    }
                    return true;
                case VK_RETURN:
                    if (parent != null)
                    {
                        parent.handle_command(RICHTEXTEDIT_ENTER, MsgArg.Of(this), 0);
                    }
                    return true;
                default:
                    handled = false;
                    break;
            }
        }
        return handled;
    }

    public virtual bool handle_char(KeyMapState? state)
    {
        if (!active)
        {
            return false;
        }

        char ch = (char)state.wParam;
        if (CRuntime.iswcntrl(ch))
        {
            return true;
        }

        ch = ConvertChar(this, ch);
        if (selectionStart == selectionEnd && (maxLength == 0 || (uint)chars.size() < (uint)maxLength))
        {
            RichTextEditChar c = new();
            c.attributes.CopyFrom(attributes);
            c.ch = ch;
            chars.insert(CharAt(chars, cursor), c);
            set_cursor(cursor + 1);
            rebuild();
        }
        return true;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (parent != null)
        {
            return parent.on_mouse_button(@event);
        }
        return base.on_mouse_button(@event);
    }

    public void append_text(int start, int count)
    {
        if (count <= 0)
        {
            return;
        }

        char[] buffer = new char[count + 1];
        for (int i = 0; i < count; i++)
        {
            buffer[i] = password ? '*' : chars[start + i].ch;
        }
        text.nodes.push_back(new RDLNodePtr(new TextNode(new string(buffer, 0, global::System.Array.IndexOf(buffer, '\0')), -1)));
    }

    public void rebuild()
    {
        clear();
        append(new RDLRefNode(prefix));
        append(new RDLRefNode(text));
        text.nodes.clear();
        if (chars.empty())
        {
            return;
        }

        TextRenderAttributes current = chars[0].attributes.Clone();
        if (useStyle)
        {
            text.nodes.push_back(new RDLNodePtr(new RDLRefNode(style)));
        }
        else
        {
            text.nodes.push_back(new RDLNodePtr(new TRANode(current, 0xFFFFFFFF, 0)));
        }

        int start = 0;
        if (!useStyle)
        {
            for (int i = 0; i < chars.size(); i++)
            {
                if (chars[i].attributes.value != current.value)
                {
                    append_text(start, i - start);
                    current.CopyFrom(chars[i].attributes);
                    text.nodes.push_back(new RDLNodePtr(new TRANode(current, 0xFFFFFFFF, 0)));
                    start = i;
                }
            }
        }
        if (start < chars.size())
        {
            append_text(start, chars.size() - start);
        }
    }

    public void set_cursor(int position)
    {
        int upper = chars.size() < position ? chars.size() : position;
        cursor = 0 < upper ? upper : 0;
        if (chars.empty())
        {
            return;
        }
        if (cursor == chars.size())
        {
            attributes.CopyFrom(chars.back().attributes);
        }
        else if (cursor > 0)
        {
            attributes.CopyFrom(chars[cursor - 1].attributes);
        }
        else
        {
            attributes.CopyFrom(chars[0].attributes);
        }
    }
}

public static partial class Globals
{
    public static uint RichDisplay_AddTextModule(string? path)
    {
        return global::Liberty.Files.Text.TextLibrary.AddModule(path);
    }

    public static bool RichDisplay_FindString(uint ids, ref string? text, ref uint length)
    {
        return global::Liberty.Files.Text.TextLibrary.FindString(ids, out text, out length);
    }

    public static bool RichDisplay_FindInfocard(uint ids, ref string? text, ref uint length)
    {
        return global::Liberty.Files.Text.TextLibrary.FindInfocard(ids, out text, out length);
    }

    public static bool RichText_ReadInfocard(uint ids, RenderDisplayList list)
    {
        string? text = null;
        uint length = 0;
        if (RichDisplay_FindInfocard(ids, ref text, ref length))
        {
            if (CRuntime.CharAt(text!, 0) == 0xFEFF)
            {
                length--;
                text = text!.Substring(1);
            }
        }
        else if (!RichDisplay_FindString(ids, ref text, ref length))
        {
            return false;
        }

        XMLReader reader = new();
        if (!reader.read_buffer(list, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(text, 0, (int)length)), length * 2))
        {
            RichText_ReadText(text, length, list, true);
        }
        return true;
    }

    public static bool RichText_ReadText(string? text, uint length, RenderDisplayList list, bool pointers)
    {
        int start = 0;
        int p = 0;
        int end = (int)length;
        while (p < end)
        {
            char c = text![p];
            if (c != '\r' && c != '\n' && c != '\v')
            {
                p++;
                continue;
            }

            if (start != p)
            {
                AddLine(list, text, start, p, pointers);
            }
            else if (c != '\r')
            {
                list.nodes.push_back(new RDLNodePtr(new TextNode(" ", -1)));
            }
            list.nodes.push_back(new RDLNodePtr(new ParagraphNode()));
            p++;
            if (c == '\r' && p < end && text[p] == '\n')
            {
                p++;
            }
            else if (c == '\n' && p < end && text[p] == '\r')
            {
                p++;
            }
            start = p;
        }
        if (start < p)
        {
            AddLine(list, text!, start, p, pointers);
        }
        return true;
    }

    public static bool RichText_Read(string? text, uint length, RenderDisplayList list, bool pointers)
    {
        XMLReader reader = new();
        if (reader.read_buffer(list, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(global::System.MemoryExtensions.AsSpan(text, 0, (int)length)), length * 2))
        {
            return true;
        }
        return RichText_ReadText(text, length, list, pointers);
    }

    public static void RichDisplay_LoadFonts(string? name, global::Liberty.Files.FileSystems.FileSystem? fileSystem)
    {
        string path = "";
        GetFileSysPath(ref path, name, fileSystem);
        using INI_Reader reader = new();
        if (!reader.open(path, false))
        {
            return;
        }

        while (reader.read_header())
        {
            if (reader.is_header("TrueType"))
            {
                string face = "";
                while (reader.read_value())
                {
                    if (reader.is_value("font"))
                    {
                        uint index = (uint)reader.get_value_int(0);
                        face = Text.Fit(reader.get_indexed_value(1), 127);
                        TextRenderContext.FontDesc desc = new();
                        desc.name = face;
                        desc.height = reader.get_value_int(2);
                        desc.bold = false;
                        desc.italic = false;
                        desc.underline = false;
                        if (index < 32)
                        {
                            SetStandardFont((int)index, desc);
                        }
                    }
                }
            }
            else if (reader.is_header("Style"))
            {
                TextRenderAttributes attributes = new(0, 0xFFFFFF);
                uint mask = 0;
                RenderDisplayList list = new();
                ushort id = 0;
                while (reader.read_value())
                {
                    if (reader.is_value("name"))
                    {
                        id = StyleId(reader.get_value_ptr());
                    }
                    else if (reader.is_value("font"))
                    {
                        attributes.face = (byte)reader.get_value_int(0);
                        mask |= 0xF8;
                    }
                    else if (reader.is_value("bold"))
                    {
                        attributes.set_bold(reader.get_bool(0));
                        mask |= 1;
                    }
                    else if (reader.is_value("italic"))
                    {
                        attributes.set_italic(reader.get_bool(0));
                        mask |= 2;
                    }
                    else if (reader.is_value("underline"))
                    {
                        attributes.set_underline(reader.get_bool(0));
                        mask |= 4;
                    }
                    else if (reader.is_value("color"))
                    {
                        attributes.r = (byte)reader.get_value_int(0);
                        attributes.g = (byte)reader.get_value_int(1);
                        attributes.b = (byte)reader.get_value_int(2);
                        mask |= 0xFFFFFF00;
                    }
                    else if (reader.is_value("justify"))
                    {
                        string? value = reader.get_value_ptr();
                        if (CRuntime.StrICmp(value, "left") == 0)
                        {
                            list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_LEFT)));
                        }
                        else if (CRuntime.StrICmp(value, "center") == 0)
                        {
                            list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
                        }
                        else if (CRuntime.StrICmp(value, "right") == 0)
                        {
                            list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_RIGHT)));
                        }
                    }
                }
                list.nodes.push_back(new RDLNodePtr(new TRANode(attributes, mask, 0)));
                StyleCollection.set_style(id, list);
                list.Delete();
            }
        }
    }

    public static void RichText_RemoveLastParagraph(RenderDisplayList list)
    {
        if (list.nodes.empty())
        {
            return;
        }

        StdList<RDLNodePtr>.Iterator it = list.nodes.end();
        do
        {
            --it;
            if (it != list.nodes.end() && it.Value.node!.ToParagraphNode() != null)
            {
                list.nodes.erase(it);
                break;
            }
        } while (it != list.nodes.begin());
    }
}

internal static partial class RichDisplay_cpp
{
    internal static WINFACTORY<RichTextWin> richTextWinFactory;
    internal static WINFACTORY<RichTextEditWin> richTextEditWinFactory;
    internal const int TEXT_MARGIN = 2;
    internal const float CURSOR_BLINK_TIME = 0.5f;
    internal const float CURSOR_SCALE = 1.0f;
    internal const float CURSOR_INSET = 2.0f;
    internal const int CONTROL_HELD = 12;
    internal static readonly byte[] defaultOutlineColor = new byte[] { 0, 255, 0, 255 };
    internal static int scrollBarCount = 1;

    internal static int PowerOfTwo(int size)
    {
        int result = 1;
        if (size < 0)
        {
            return result;
        }
        bool exact = (size & (size - 1)) == 0;
        while (size != 0)
        {
            size >>= 1;
            result <<= 1;
        }
        return exact ? result >> 1 : result;
    }

    internal static void RequestToolTip(BaseRichTextWin? window)
    {
        if (window.hasTip)
        {
            ToolTipInfo? info = window.get_tool_tip();
            if (info != null && window.hit_test(Win3D_GetMousePosition()))
            {
                ToolTip_Request(info);
            }
        }
    }

    internal static char ConvertChar(RichTextEditWin? edit, char ch)
    {
        if (edit.caseMode == RICHTEXT_CASE_UPPER)
        {
            ch = CRuntime.toupper(ch);
        }
        else if (edit.caseMode == RICHTEXT_CASE_LOWER)
        {
            ch = CRuntime.tolower(ch);
        }

        bool inSet = edit.charSet.find(ch) != edit.charSet.end();
        if (edit.whitelist ? !inSet : inSet)
        {
            ch = edit.replacement;
        }
        return ch;
    }

    internal static StdVector<RichTextEditChar>.Iterator CharAt(StdVector<RichTextEditChar> chars, int index)
    {
        int lower = index < 0 ? 0 : index;
        return chars.begin() + (chars.size() < lower ? chars.size() : lower);
    }

    internal static void AddLine(RenderDisplayList list, string text, int start, int end, bool pointers)
    {
        int length = end - start;
        string line = text.Substring(start, length);
        if (pointers)
        {
            list.nodes.push_back(new RDLNodePtr(new TextPtrNode(line, length)));
        }
        else
        {
            list.nodes.push_back(new RDLNodePtr(new TextNode(line, length)));
        }
    }

    internal static ushort StyleId(string? name)
    {
        ushort crc = 0xFFFF;
        for (int i = 0; CRuntime.CharAt(name!, i) != 0; i++)
        {
            crc = (ushort)((byte)(crc >> 8) | (crc << 8));
            crc ^= CRuntime.AnsiByte(name![i]);
            crc ^= (ushort)((byte)(crc & 0xFF) >> 4);
            crc ^= (ushort)((crc << 8) << 4);
            crc ^= (ushort)(((crc & 0xFF) << 4) << 1);
        }
        return crc;
    }
}
