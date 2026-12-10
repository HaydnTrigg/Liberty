
namespace Liberty.Client;
using static Liberty.Client.UIScroll_cpp;

public partial class UIScroll
{
    public UIScroll()
    {
        enabled = true;
        useColor = false;
        color = colorGrey;
        page = 0.0f;
        width = height = 0.0f;
        minimum = maximum = scrollPosition = step = 0.0f;
        arrow = 0.0f;
        discrete = false;
        dragging = false;
        dragOffset = 0.0f;
        origin = new Vector(0.0f, 0.0f, 0.0f);
        savedPage = page;
        horizontal = false;
        repeat = -1;
        repeatDelay = 0.0f;

        Shapes().init();

        set_colors(colorLightBlue, colorLightBlue);
        set_hot_colors(colorLightBlue, colorLightBlue);

        parts.reserve(5);
        parts.push_back(up);
        parts.push_back(down);
        parts.push_back(thumb);
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void layout()
    {
        float breadth = horizontal ? height : width;
        float extent = horizontal ? width : height;

        float start = breadth + arrow;
        float end = extent - breadth - arrow;
        float length;
        if (discrete)
        {
            maximum -= 1.0f;
            length = extent - breadth * 4.0f - arrow * 2.0f;
        }
        else
        {
            length = extent - breadth * 2.0f - arrow * 2.0f;
        }

        float pos;
        float size;
        if (maximum != minimum)
        {
            pos = (scrollPosition - minimum) * length / (maximum - minimum);
            size = length * page / (maximum - minimum);
            if (size < 0.01f)
                size = 0.01f;
            if (discrete)
                size = 0.0f;
            if (size + pos > length)
                pos = length - size;
        }
        else
        {
            pos = 0.0f;
            size = length;
        }

        float thumbEnd = discrete ? breadth * 2.0f + pos + start : size + pos + start;
        if (horizontal)
        {
            thumb.set(pos + start, 0.0f, thumbEnd, -height);
            up.set(0.0f, 0.0f, height, -height);
            down.set(width - height, 0.0f, width, -height);
            before.set(start, 0.0f, thumb.left, -height);
            after.set(thumb.right, 0.0f, end, -height);
        }
        else
        {
            thumb.set(0.0f, -(pos + start), width, -thumbEnd);
            up.set(0.0f, 0.0f, width, -width);
            down.set(0.0f, -(height - width), width, -height);
            before.set(0.0f, -start, width, thumb.top);
            after.set(0.0f, thumb.bottom, width, -end);
        }

        if (discrete)
            maximum += 1.0f;
    }

    public void clamp()
    {
        if (minimum > maximum)
            minimum = maximum;

        float range = maximum - minimum;
        if (range < page)
            page = discrete ? 1.0f : range;
        if (page < 0.0f)
            page = 0.0f;

        if (scrollPosition < minimum)
            scrollPosition = minimum;
        float last = maximum - page;
        if (last < scrollPosition)
            scrollPosition = last;
    }

    public void set_range(float first, float last)
    {
        minimum = first;
        maximum = last;
        clamp();
        layout();
    }

    public void get_range(ref float first, ref float last)
    {
        first = minimum;
        last = maximum;
    }

    public bool set_pos(float pos)
    {
        scrollPosition = pos;
        clamp();
        layout();
        return true;
    }

    public float get_pos()
    {
        return scrollPosition;
    }

    public bool set_page(float size)
    {
        savedPage = page = size;
        clamp();
        layout();
        return true;
    }

    public bool set_step(float size)
    {
        step = size;
        clamp();
        layout();
        return true;
    }

    public void set_size(float w, float h)
    {
        width = w;
        height = h;
        arrow = (height < width ? height : width) * 0.2f;
        layout();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.ScrollParams? desc = param.AsObject<UIPage.ScrollParams>();

        bool result = base.setup(parent, 0);
        if (desc != null)
        {
            width = desc.width;
            height = desc.height;
            minimum = desc.first;
            maximum = desc.last;
            page = desc.page;
            step = desc.step;
            horizontal = desc.horizontal;
            savedPage = page;
        }
        arrow = (height < width ? height : width) * 0.2f;
        layout();
        return result;
    }

    public void set_colors(in RGBA frame, in RGBA fill)
    {
        frameColor[0] = frame.r;
        frameColor[1] = frame.g;
        frameColor[2] = frame.b;
        frameColor[3] = frame.a;
        fillColor[0] = fill.r;
        fillColor[1] = fill.g;
        fillColor[2] = fill.b;
        fillColor[3] = fill.a;
    }

    public void set_hot_colors(in RGBA frame, in RGBA fill)
    {
        hotFrameColor[0] = frame.r;
        hotFrameColor[1] = frame.g;
        hotFrameColor[2] = frame.b;
        hotFrameColor[3] = frame.a;
        hotFillColor[0] = fill.r;
        hotFillColor[1] = fill.g;
        hotFillColor[2] = fill.b;
        hotFillColor[3] = fill.a;
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position + offset + origin);

        float w;
        inverse = transform.GeneralInverse(out w);
    }

    public override void update()
    {
        base.update();

        Vector point = to_plane(Win3D_GetMousePosition());
        foreach (ScrollRect? part in parts)
            part!.hot = part.contains(point);
        if (dragging)
            thumb.hot = true;
    }

    public void draw_arrow(ScrollRect rect, bool fill, bool first)
    {
        glBindTexture(Shapes().arrow!.get_rp_handle(0));
        if (fill)
        {
            SetFillColor(fillColor, hotFillColor, rect.hot);

            glBegin(GL_TRIANGLES);
            if (first)
            {
                glTexCoord2f(1.0f, 1.0f);
                glVertex3f(rect.right, rect.bottom, 0.0f);
                glTexCoord2f(0.0f, 1.0f);
                glVertex3f(rect.left, rect.bottom, 0.0f);
                glTexCoord2f(1.0f, 0.0f);
                glVertex3f((rect.right + rect.left) * 0.5f, rect.top, 0.0f);
            }
            else
            {
                glTexCoord2f(0.0f, 1.0f);
                glVertex3f(rect.left, rect.top, 0.0f);
                glTexCoord2f(1.0f, 0.0f);
                glVertex3f(rect.right, rect.top, 0.0f);
                glTexCoord2f(1.0f, 1.0f);
                glVertex3f((rect.right + rect.left) * 0.5f, rect.bottom, 0.0f);
            }
            glEnd();
        }

        glColor4ubv(rect.hot ? hotFrameColor : frameColor);
    }

    public void draw_side_arrow(ScrollRect rect, bool fill, bool first)
    {
        glBindTexture(Shapes().arrow!.get_rp_handle(0));
        if (fill)
        {
            SetFillColor(fillColor, hotFillColor, rect.hot);

            glBegin(GL_TRIANGLES);
            if (first)
            {
                glTexCoord2f(1.0f, 1.0f);
                glVertex3f(rect.right, rect.top, 0.0f);
                glTexCoord2f(0.0f, 1.0f);
                glVertex3f(rect.right, rect.bottom, 0.0f);
                glTexCoord2f(1.0f, 0.0f);
                glVertex3f(rect.left, (rect.top + rect.bottom) * 0.5f, 0.0f);
            }
            else
            {
                glTexCoord2f(1.0f, 0.0f);
                glVertex3f(rect.left, rect.top, 0.0f);
                glTexCoord2f(1.0f, 1.0f);
                glVertex3f(rect.left, rect.bottom, 0.0f);
                glTexCoord2f(0.0f, 1.0f);
                glVertex3f(rect.right, (rect.top + rect.bottom) * 0.5f, 0.0f);
            }
            glEnd();
        }

        glColor4ubv(rect.hot ? hotFrameColor : frameColor);
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_DRAW_SCROLL_BAR_CONTROLS) == 0)
            return;

        if (useColor)
        {
            set_colors(color, color);
            set_hot_colors(color, color);
        }
        else
        {
            set_colors(colorLightBlue, colorLightBlue);
            set_hot_colors(colorLightBlue, colorLightBlue);
        }

        glBeginFlatDraw(transform);

        ScrollShapes shapes = Shapes();
        ScrollRect r = thumb;
        if (horizontal)
        {
            draw_side_arrow(down, true, false);
            draw_side_arrow(up, true, true);

            SetFillColor(fillColor, hotFillColor, thumb.hot && enabled);

            float x0 = r.left + THUMB_END;
            float x1 = r.right - THUMB_END;

            glBindTexture(shapes.middle!.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(1.0f, 0.0f);
            glVertex3f(x0, r.top, 0.0f);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(x1, r.top, 0.0f);
            glTexCoord2f(0.0f, 1.0f);
            glVertex3f(x1, r.bottom, 0.0f);
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(x0, r.bottom, 0.0f);
            glEnd();

            glBindTexture(shapes.ends!.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(x0, r.top, 0.0f);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(r.left, r.top, 0.0f);
            glTexCoord2f(1.0f, 0.75f);
            glVertex3f(r.left, r.bottom, 0.0f);
            glTexCoord2f(1.0f, 0.75f);
            glVertex3f(x0, r.bottom, 0.0f);
            glEnd();

            glBindTexture(shapes.ends.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(0.0f, 0.25f);
            glVertex3f(x1, r.top, 0.0f);
            glTexCoord2f(1.0f, 0.25f);
            glVertex3f(r.right, r.top, 0.0f);
            glTexCoord2f(1.0f, 0.0f);
            glVertex3f(r.right, r.bottom, 0.0f);
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(x1, r.bottom, 0.0f);
            glEnd();

            glColor4ubv(frameColor);
            glBegin(GL_LINE_LOOP);
            glVertex3f(before.left, after.top, 0.0f);
            glVertex3f(after.right, after.top, 0.0f);
            glVertex3f(after.right, after.bottom, 0.0f);
            glVertex3f(before.left, after.bottom, 0.0f);
            glEnd();
        }
        else
        {
            draw_arrow(down, true, false);
            draw_arrow(up, true, true);

            glColor4ubv(frameColor);
            glBegin(GL_LINE_LOOP);
            glVertex3f(after.left, before.top, 0.0f);
            glVertex3f(after.right, before.top, 0.0f);
            glVertex3f(after.right, after.bottom, 0.0f);
            glVertex3f(after.left, after.bottom, 0.0f);
            glEnd();

            SetFillColor(fillColor, hotFillColor, thumb.hot && enabled);

            float y0 = r.top - THUMB_END;
            float y1 = r.bottom + THUMB_END;

            glBindTexture(shapes.middle!.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(r.left, y0, 0.0f);
            glTexCoord2f(1.0f, 0.0f);
            glVertex3f(r.right, y0, 0.0f);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(r.right, y1, 0.0f);
            glTexCoord2f(0.0f, 1.0f);
            glVertex3f(r.left, y1, 0.0f);
            glEnd();

            glBindTexture(shapes.ends!.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(r.left, y0, 0.0f);
            glTexCoord2f(1.0f, 1.0f);
            glVertex3f(r.right, y0, 0.0f);
            glTexCoord2f(1.0f, 0.75f);
            glVertex3f(r.right, r.top, 0.0f);
            glTexCoord2f(1.0f, 0.75f);
            glVertex3f(r.left, r.top, 0.0f);
            glEnd();

            glBindTexture(shapes.ends.get_rp_handle(0));
            glBegin(GL_QUADS);
            glTexCoord2f(0.0f, 0.25f);
            glVertex3f(r.left, r.bottom, 0.0f);
            glTexCoord2f(1.0f, 0.25f);
            glVertex3f(r.right, r.bottom, 0.0f);
            glTexCoord2f(1.0f, 0.0f);
            glVertex3f(r.right, y1, 0.0f);
            glTexCoord2f(0.0f, 0.0f);
            glVertex3f(r.left, y1, 0.0f);
            glEnd();
        }

        if (repeat != -1)
        {
            if (repeatDelay < 0.0f && (repeat == 0 || repeat == 1))
            {
                scrollPosition += repeat == 1 ? step : -step;
                clamp();
                layout();
                notify();
                repeatDelay = REPEAT_INTERVAL;
            }
            else
            {
                repeatDelay -= (float)Timing_GetDelta();
            }
        }
    }

    public override void on_mouse_over(in Vector mouse)
    {
        if (!dragging || !enabled)
            return;

        Vector p = to_plane(mouse);

        float at;
        float pos;
        if (horizontal)
        {
            at = discrete ? p.X : p.X + dragOffset;
            pos = (maximum - minimum) * (before.left - at) / (before.left - after.right) + minimum;
        }
        else
        {
            at = discrete ? p.Y : p.Y + dragOffset;
            pos = (maximum - minimum) * (before.top - at) / (before.top - after.bottom) + minimum;
        }
        if (discrete)
            pos = (float)FloatToInt(pos);

        if (pos != scrollPosition)
        {
            set_pos(pos);
            notify();
        }
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        repeat = -1;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!enabled || @event!.key != KEY_BUTTON0)
            return false;

        bool handled = false;
        Vector point = to_plane(Win3D_GetMousePosition());

        repeat = -1;
        if (!IsClick(@event))
            tell_parent(WIN_RELEASED_OUTSIDE);

        if (on_bar(point))
        {
            if (thumb.contains(point))
            {
                if (IsClick(@event))
                {
                    dragging = true;
                    dragOffset = horizontal ? thumb.left - point.X : thumb.top - point.Y;
                    if (Win3D_GetCapture() != this)
                        Win3D_SetCapture(this);
                }
            }
            else if (IsClick(@event))
            {
                bool hit = true;
                float pos = 0.0f;
                if (up.contains(point))
                {
                    repeat = 0;
                    repeatDelay = REPEAT_DELAY;
                    pos = scrollPosition - step;
                }
                else if (down.contains(point))
                {
                    repeat = 1;
                    repeatDelay = REPEAT_DELAY;
                    pos = scrollPosition + step;
                }
                else if (before.contains(point))
                {
                    if (discrete)
                    {
                        pos = (float)FloatToInt(scrollPosition - (maximum - minimum) * 0.1f);
                        if (pos == scrollPosition)
                            pos = scrollPosition - 1.0f;
                    }
                    else
                    {
                        pos = scrollPosition - page;
                    }
                }
                else if (after.contains(point))
                {
                    if (discrete)
                    {
                        pos = (float)FloatToInt(scrollPosition + (maximum - minimum) * 0.1f);
                        if (pos == scrollPosition)
                            pos = scrollPosition + 1.0f;
                    }
                    else
                    {
                        pos = scrollPosition + page;
                    }
                }
                else
                {
                    hit = false;
                }

                if (hit)
                {
                    set_pos(pos);
                    notify();
                }
            }
            handled = true;
        }

        if (!IsClick(@event) && dragging)
        {
            dragging = false;
            if (Win3D_GetCapture() == this)
                Win3D_ReleaseCapture(this);
            handled = true;
        }

        if (!handled)
            return base.on_mouse_button(@event);
        return true;
    }

    public override bool hit_test(in Vector mouse)
    {
        if (!on_bar(to_plane(mouse)))
            return false;

        tell_parent(WIN_MOUSE_OVER);
        return true;
    }

    public void set_origin(in Vector position)
    {
        Vector old = origin;
        origin = position;
        base.move_to(transform.Translation - old + origin);
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_OFFSET:
            {
                set_origin((Vector)arg1.Ref!);

                float w;
                inverse = transform.GeneralInverse(out w);
                return 1;
            }

            case SCROLL_SET_RANGE:
            {
                int first = arg1.AsInt();
                int last = arg2.AsInt();
                page = savedPage;
                if (last - first < page)
                {
                    hide();
                }
                else
                {
                    show();
                    last = FloatToInt(last + 1.0f);
                }
                set_range((float)first, (float)last);
                return 1;
            }

            case SCROLL_SET_POS:
                set_pos((float)arg1.AsInt());
                return 1;

            case SCROLL_GET_POS:
                return FloatToInt(get_pos());
        }
        return base.handle_message(message, arg1, arg2);
    }

    public void set_horizontal(bool value)
    {
        horizontal = value;
    }
}

public partial class UICycle
{
    public override void draw()
    {
        glBeginFlatDraw(transform);

        if (horizontal)
        {
            draw_side_arrow(down, true, false);
            draw_side_arrow(up, true, true);
        }
        else
        {
            draw_arrow(down, true, false);
            draw_arrow(up, true, true);
        }

        if (repeat == -1)
            return;

        if (repeatDelay < 0.0f)
        {
            if (repeat == 0 || repeat == 1)
            {
                scrollPosition += repeat == 1 ? step : -step;
                if (discrete)
                    maximum -= 1.0f;
                clamp();
                if (discrete)
                    maximum += 1.0f;
                layout();
                notify();
            }
            repeatDelay = REPEAT_INTERVAL;
        }
        else
        {
            repeatDelay -= (float)Timing_GetDelta();
        }
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!enabled || @event!.key != KEY_BUTTON0)
            return false;

        Vector point = to_plane(Win3D_GetMousePosition());

        repeat = -1;
        if (!on_bar(point))
            return on_mouse_button_Own(@event);

        if (@event.type == WINEVENT_PRESSED)
        {
            if (up.contains(point))
            {
                repeat = 0;
                scrollPosition -= step;
            }
            else if (down.contains(point))
            {
                repeat = 1;
                scrollPosition += step;
            }
            else
            {
                return true;
            }

            repeatDelay = REPEAT_DELAY;
            if (discrete)
                maximum -= 1.0f;
            clamp();
            if (discrete)
                maximum += 1.0f;
            layout();
            notify();
        }
        return true;
    }
}

public static partial class Globals
{
    public static void UIScroll_FreeShapes()
    {
        ScrollShapes shapes = Shapes();
        if (shapes.loaded)
            shapes.unload();
    }

    public static void CensusScrollShapes(CensusWriter census)
    {
        ScrollShapes shapes = Shapes();
        shapes.init();
        census.section("client.scroll");
        CensusShapeMap(census, "scroll.shape", shapes);
    }
}

internal static partial class UIScroll_cpp
{
    internal static WINFACTORY<UIScroll> scrollFactory;
    internal static WINFACTORY<UICycle> cycleFactory;
    internal const float REPEAT_DELAY = 0.3f;
    internal const float REPEAT_INTERVAL = 0.1f;
    internal const float THUMB_END = 0.002f;

    public partial class ScrollShapes : ShapeMap
    {
        public void init()
        {
            if (loaded)
                return;
            loaded = true;
            load("Interface\\UI\\UITextures.ini", DALib.Data);
            arrow = find_shape("HUD_sliderarrow");
            ends = find_shape("HUD_slidertextopbottom");
            middle = find_shape("HUD_slidertexmid");
        }

        public bool loaded = false;
        public Shape? arrow;
        public Shape? ends;
        public Shape? middle;
    }

    internal static ScrollShapes? Shapes_shapes;

    internal static ScrollShapes Shapes()
    {
        Shapes_shapes ??= new ScrollShapes();
        return Shapes_shapes;
    }

    internal static bool IsClick(WinEvent? @event)
    {
        return @event!.type == WINEVENT_PRESSED || @event.type == WINEVENT_DOUBLE_CLICKED;
    }

    internal static void SetFillColor(global::System.ReadOnlySpan<byte> fill, global::System.ReadOnlySpan<byte> hotFill, bool hot)
    {
        if (hot)
        {
            RGBA blink = BlinkColor(new RGBA(hotFill[0], hotFill[1], hotFill[2], hotFill[3]));
            global::System.Span<byte> blinkBytes = stackalloc byte[] { blink.r, blink.g, blink.b, blink.a };
            glColor4ubv(blinkBytes);
        }
        else
        {
            glColor4ubv(fill);
        }
    }
}
