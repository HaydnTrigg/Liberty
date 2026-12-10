
namespace Liberty.Client;
using static Liberty.Client.ScrollControl_cpp;

public partial class ScrollControl
{
    public ScrollControl()
    {
        backOffset = new Vector(0.0f, 0.0f, 0.0f);
        backTransform = Transform.Identity;
        backMouse = new WinSize(0.0f, 0.0f, 0.0f);
        backNoMeshRender = false;
        nextbOffset = new Vector(0.0f, 0.0f, 0.0f);
        nextbTransform = Transform.Identity;
        nextbMouse = new WinSize(0.0f, 0.0f, 0.0f);
        nextbNoMeshRender = false;
        prevbOffset = new Vector(0.0f, 0.0f, 0.0f);
        prevbTransform = Transform.Identity;
        prevbMouse = new WinSize(0.0f, 0.0f, 0.0f);
        prevbNoMeshRender = false;
        thumbTransform0 = Transform.Identity;
        thumbTransform1 = Transform.Identity;
        thumbOffset0 = new Vector(0.0f, 0.0f, 0.0f);
        thumbOffset1 = new Vector(0.0f, 0.0f, 0.0f);
        thumbTransform = Transform.Identity;
        thumbMouse = new WinSize(0.0f, 0.0f, 0.0f);
        thumbNoMeshRender = false;
        minRange = 0;
        maxRange = 0;
        pageSize = 1;
        scrollPosition = 0;
        lineSize = 1;
        sliderBehavior = false;
        zEnable = false;
        thumbVisible = false;
        dragging = false;
        paging = false;
        nextbPressed = false;
        prevbPressed = false;
        thumbHover = false;
        nextbHover = false;
        prevbHover = false;
    }

    protected override void Destruct()
    {
        backMesh.release();
        prevbMesh.release();
        nextbMesh.release();
        thumbMesh.release();
        if (dragging || paging || nextbPressed || prevbPressed)
        {
            Win3D_ReleaseCapture(this);
        }
        thumbMesh.Delete();
        prevbMesh.Delete();
        nextbMesh.Delete();
        backMesh.Delete();
        base.Destruct();
    }

    public void update_thumb()
    {
        if (minRange < maxRange && minRange <= scrollPosition && maxRange >= scrollPosition)
        {
            thumbVisible = true;
            thumbTransform = thumbTransform0;
            float t = (float)(scrollPosition - minRange) / (maxRange - minRange);
            thumbTransform.Translation = thumbTransform0.Translation +
                (thumbTransform1.Translation - thumbTransform0.Translation) * t;
            PlaceModel(thumbMesh, thumbTransform);
        }
        else
        {
            thumbVisible = false;
        }
    }

    public void place_parts()
    {
        if (parent != null && parent.as_control() != null)
        {
            Vector position = transform.Translation + offset;
            backTransform = backHp;
            backTransform.Translation += backOffset + position;
            nextbTransform = nextbHp;
            nextbTransform.Translation += nextbOffset + position;
            prevbTransform = prevbHp;
            prevbTransform.Translation += prevbOffset + position;
            thumbTransform0 = thumbHp0;
            thumbTransform0.Translation += thumbOffset0 + position;
            thumbTransform1 = thumbHp1;
            thumbTransform1.Translation += thumbOffset1 + position;
        }

        PlaceModel(backMesh, backTransform);
        PlaceModel(nextbMesh, nextbTransform);
        PlaceModel(prevbMesh, prevbTransform);
        update_thumb();
    }

    public void set_page_direction(uint x, uint y)
    {
        Vector thumb = thumbTransform * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;

        if (global::System.Math.Abs(maxRange - scrollPosition) < global::System.Math.Abs(minRange - scrollPosition))
        {
            Vector first = thumbTransform0 * new Vector(0.0f, 0.0f, 0.0f);
            if (MeasureAlong(first, thumb, (float)x, (float)y, ref along, ref length))
            {
                pageBack = along < length;
            }
            else
            {
                pageBack = true;
            }
        }
        else
        {
            Vector last = thumbTransform1 * new Vector(0.0f, 0.0f, 0.0f);
            if (MeasureAlong(last, thumb, (float)x, (float)y, ref along, ref length))
            {
                pageBack = !(along < length);
            }
            else
            {
                pageBack = true;
            }
        }
    }

    public void step_back(int step)
    {
        scrollPosition -= step;
        if (scrollPosition < minRange)
        {
            scrollPosition = minRange;
        }
        update_thumb();
        notify();
    }

    public void step_forward(int step)
    {
        scrollPosition += step;
        if (scrollPosition > maxRange)
        {
            scrollPosition = maxRange;
        }
        update_thumb();
        notify();
    }

    public void page()
    {
        Vector thumb = thumbTransform * new Vector(0.0f, 0.0f, 0.0f);
        Vector end = (pageBack ? thumbTransform0 : thumbTransform1) * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;
        if (MeasureAlong(end, thumb, (float)MousePosition.X, (float)MousePosition.Y, ref along,
            ref length) && along < length)
        {
            if (pageBack)
            {
                step_back(pageSize);
            }
            else
            {
                step_forward(pageSize);
            }
        }
    }

    public void drag(uint x, uint y)
    {
        Vector first = thumbTransform0 * new Vector(0.0f, 0.0f, 0.0f);
        Vector last = thumbTransform1 * new Vector(0.0f, 0.0f, 0.0f);
        float along = 0.0f;
        float length = 0.0f;
        if (MeasureAlong(first, last, (float)x, (float)y, ref along, ref length))
        {
            float t = along / length;
            scrollPosition = minRange + DoubleToInt(global::System.Math.Floor(t * (maxRange - minRange) + 0.5));
            if (scrollPosition > maxRange)
            {
                scrollPosition = maxRange;
            }
            if (scrollPosition < minRange)
            {
                scrollPosition = minRange;
            }
            update_thumb();
            notify();
        }
    }

    public void notify()
    {
        notify_parent(SCROLL_CHANGED, scrollPosition);
    }

    public void set_mesh(string? file, Object3D mesh, in Transform transform)
    {
        mesh.release();
        if (file!.Length != 0)
        {
            mesh.load(file, null, false);
        }
        PlaceModel(mesh, transform);
        update_hardpoint();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();

        setup_Own(parent, param);

        if (ini != null)
        {
            while (ini.read_value())
            {
                if (ini.is_value("back_mesh"))
                {
                    set_mesh(ini.get_value_string(), backMesh, backTransform);
                }
                else if (ini.is_value("back_offset"))
                {
                    backOffset = ini.get_vector();
                    place_parts();
                    MoveModel(backMesh, backTransform.Translation);
                }
                else if (ini.is_value("back_hp"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref backHp);
                }
                else if (ini.is_value("back_mouse"))
                {
                    backMouse = ini.get_vector();
                }
                else if (ini.is_value("back_no_mesh_render"))
                {
                    backNoMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("nextb_mesh"))
                {
                    set_mesh(ini.get_value_string(), nextbMesh, nextbTransform);
                }
                else if (ini.is_value("nextb_offset"))
                {
                    nextbOffset = ini.get_vector();
                    place_parts();
                    MoveModel(nextbMesh, nextbTransform.Translation);
                }
                else if (ini.is_value("nextb_hp"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref nextbHp);
                }
                else if (ini.is_value("nextb_mouse"))
                {
                    nextbMouse = ini.get_vector();
                }
                else if (ini.is_value("nextb_no_mesh_render"))
                {
                    nextbNoMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("prevb_mesh"))
                {
                    set_mesh(ini.get_value_string(), prevbMesh, prevbTransform);
                }
                else if (ini.is_value("prevb_offset"))
                {
                    prevbOffset = ini.get_vector();
                    place_parts();
                    MoveModel(prevbMesh, prevbTransform.Translation);
                }
                else if (ini.is_value("prevb_hp"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref prevbHp);
                }
                else if (ini.is_value("prevb_mouse"))
                {
                    prevbMouse = ini.get_vector();
                }
                else if (ini.is_value("prevb_no_mesh_render"))
                {
                    prevbNoMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("thumb_mesh"))
                {
                    set_mesh(ini.get_value_string(), thumbMesh, thumbTransform);
                }
                else if (ini.is_value("thumb_offset0"))
                {
                    thumbOffset0 = ini.get_vector();
                    place_parts();
                    MoveModel(thumbMesh, thumbTransform.Translation);
                }
                else if (ini.is_value("thumb_offset1"))
                {
                    thumbOffset1 = ini.get_vector();
                    place_parts();
                    MoveModel(thumbMesh, thumbTransform.Translation);
                }
                else if (ini.is_value("thumb_hp0"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref thumbHp0);
                }
                else if (ini.is_value("thumb_hp1"))
                {
                    get_parent_hardpoint(ini.get_value_string(), ref thumbHp1);
                }
                else if (ini.is_value("thumb_mouse"))
                {
                    thumbMouse = ini.get_vector();
                }
                else if (ini.is_value("thumb_no_mesh_render"))
                {
                    thumbNoMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("min_range"))
                {
                    minRange = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("max_range"))
                {
                    maxRange = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("page_size"))
                {
                    pageSize = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("slider_behavior"))
                {
                    sliderBehavior = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_z_enable"))
                {
                    zEnable = ini.value_num(0) != 0;
                }
            }
        }

        if (this.parent != null)
        {
            this.parent.move_to(this.parent.transform.Translation);
        }
        return true;
    }

    public void init(string? backMesh, in Vector backOffset, string? backHp, in Vector backMouse, bool backNoMeshRender, string? nextbMesh, in Vector nextbOffset, string? nextbHp, in Vector nextbMouse, bool nextbNoMeshRender, string? prevbMesh, in Vector prevbOffset, string? prevbHp, in Vector prevbMouse, bool prevbNoMeshRender, string? thumbMesh, in Vector thumbOffset0, in Vector thumbOffset1, string? thumbHp0, string? thumbHp1, in Vector thumbMouse, bool thumbNoMeshRender, int minRange, int maxRange, int pageSize, bool sliderBehavior, bool zEnable)
    {
        if (backMesh != null)
        {
            set_mesh(backMesh, this.backMesh, backTransform);
        }
        this.backOffset = backOffset;
        place_parts();
        MoveModel(this.backMesh, backTransform.Translation);
        if (backHp != null)
        {
            get_parent_hardpoint(backHp, ref this.backHp);
        }
        this.backMouse = backMouse;
        this.backNoMeshRender = backNoMeshRender;

        if (nextbMesh != null)
        {
            set_mesh(nextbMesh, this.nextbMesh, nextbTransform);
        }
        this.nextbOffset = nextbOffset;
        place_parts();
        MoveModel(this.nextbMesh, nextbTransform.Translation);
        if (nextbHp != null)
        {
            get_parent_hardpoint(nextbHp, ref this.nextbHp);
        }
        this.nextbMouse = nextbMouse;
        this.nextbNoMeshRender = nextbNoMeshRender;

        if (prevbMesh != null)
        {
            set_mesh(prevbMesh, this.prevbMesh, prevbTransform);
            this.prevbOffset = prevbOffset;
            place_parts();
            MoveModel(this.prevbMesh, prevbTransform.Translation);
            if (prevbHp != null)
            {
                get_parent_hardpoint(prevbHp, ref this.prevbHp);
            }
            this.prevbMouse = prevbMouse;
            this.prevbNoMeshRender = prevbNoMeshRender;
        }

        if (thumbMesh != null)
        {
            set_mesh(thumbMesh, this.thumbMesh, thumbTransform);
        }
        this.thumbOffset0 = thumbOffset0;
        place_parts();
        MoveModel(this.thumbMesh, thumbTransform.Translation);
        this.thumbOffset1 = thumbOffset1;
        place_parts();
        MoveModel(this.thumbMesh, thumbTransform.Translation);
        if (thumbHp0 != null)
        {
            get_parent_hardpoint(thumbHp0, ref this.thumbHp0);
        }
        if (thumbHp1 != null)
        {
            get_parent_hardpoint(thumbHp1, ref this.thumbHp1);
        }
        this.thumbMouse = thumbMouse;
        this.thumbNoMeshRender = thumbNoMeshRender;
        this.minRange = minRange;
        this.maxRange = maxRange;
        this.pageSize = pageSize;
        this.sliderBehavior = sliderBehavior;
        this.zEnable = zEnable;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_NEURONET) == 0)
        {
            return;
        }

        draw_Own();
        if (!thumbVisible)
        {
            return;
        }

        RGBA color = colorLightBlue;
        RGBA highlight = new(245, 234, 82, 255);
        RGBA wire = colorLightBlue;
        RGBA wireHighlight = new(245, 234, 82, 255);

        if (backMesh.instance != -1)
        {
            if (!backNoMeshRender)
            {
                backMesh.set_color(color);
                backMesh.draw(interfaceCamera, false, 1.0f, 0);
            }
            glDisable(GL_DEPTH_TEST);
            Wireframe_Draw(interfaceCamera, backMesh.instance, true, wire, true, 1.0f, 0);
        }

        if (nextbMesh.instance != -1)
        {
            if (!nextbNoMeshRender)
            {
                nextbMesh.set_color(nextbPressed || nextbHover ? highlight : color);
                nextbMesh.draw(interfaceCamera, false, 1.0f, 0);
            }
            glDisable(GL_DEPTH_TEST);
        }

        if (prevbMesh.instance != -1)
        {
            if (!prevbNoMeshRender)
            {
                prevbMesh.set_color(prevbPressed || prevbHover ? highlight : color);
                prevbMesh.draw(interfaceCamera, false, 1.0f, 0);
            }
            glDisable(GL_DEPTH_TEST);
        }

        if (thumbMesh.instance != -1)
        {
            if (!thumbNoMeshRender)
            {
                thumbMesh.set_color(color);
                thumbMesh.draw(interfaceCamera, false, 1.0f, 0);
                glDisable(GL_DEPTH_TEST);
            }
            RGBA thumbWire = dragging || thumbHover ? wireHighlight : wire;
            Wireframe_Draw(interfaceCamera, thumbMesh.instance, true, thumbWire, true, 1.0f, 0);
            glDisable(GL_DEPTH_TEST);
        }
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);
        place_parts();
    }

    public override void turn_to(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
        place_parts();
    }

    public override void update()
    {
        update_Own();

        if (!thumbVisible)
        {
            Win3D_ReleaseCapture(this);
            dragging = false;
            paging = false;
            nextbPressed = false;
            prevbPressed = false;
            return;
        }

        if (dragging)
        {
            drag((uint)MousePosition.X, (uint)MousePosition.Y);
        }
        else if (paging)
        {
            if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
            {
                page();
                repeatTime = (float)Timing_GetTotalTime();
            }
        }
        else if (nextbPressed)
        {
            if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
            {
                if (scrollPosition < maxRange)
                {
                    step_forward(lineSize);
                }
                repeatTime = (float)Timing_GetTotalTime();
            }
        }
        else if (prevbPressed)
        {
            if (Timing_GetTotalTime() - repeatTime > REPEAT_TIME)
            {
                if (scrollPosition > minRange)
                {
                    step_back(lineSize);
                }
                repeatTime = (float)Timing_GetTotalTime();
            }
        }
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!thumbVisible)
        {
            return false;
        }

        bool released = @event!.key == KEY_BUTTON0 && @event.type == WINEVENT_RELEASED;
        if (dragging || nextbPressed || prevbPressed || paging)
        {
            if (released)
            {
                Win3D_ReleaseCapture(this);
                if (dragging)
                {
                    dragging = false;
                }
                else if (nextbPressed)
                {
                    nextbPressed = false;
                }
                else if (prevbPressed)
                {
                    prevbPressed = false;
                }
                else
                {
                    paging = false;
                }
            }
            return true;
        }

        if (@event.key != KEY_BUTTON0 || @event.type != WINEVENT_PRESSED)
        {
            return true;
        }

        Vector direction = default;
        PixelDirection(ref direction);

        if (thumbMouse.hit(thumbTransform, direction))
        {
            Win3D_SetCapture(this);
            dragging = true;
            drag((uint)MousePosition.X, (uint)MousePosition.Y);
        }
        else if (nextbMouse.hit(nextbTransform, direction))
        {
            Win3D_SetCapture(this);
            if (scrollPosition < maxRange)
            {
                step_forward(lineSize);
            }
            nextbPressed = true;
            repeatTime = (float)Timing_GetTotalTime();
        }
        else if (prevbMouse.hit(prevbTransform, direction))
        {
            Win3D_SetCapture(this);
            if (scrollPosition > minRange)
            {
                step_back(lineSize);
            }
            prevbPressed = true;
            repeatTime = (float)Timing_GetTotalTime();
        }
        else if (backMouse.hit(backTransform, direction))
        {
            Win3D_SetCapture(this);
            if (sliderBehavior)
            {
                dragging = true;
                drag((uint)MousePosition.X, (uint)MousePosition.Y);
            }
            else
            {
                paging = true;
                repeatTime = (float)Timing_GetTotalTime();
                set_page_direction((uint)MousePosition.X, (uint)MousePosition.Y);
                page();
            }
        }
        return true;
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        nextbHover = nextbMouse.hit(nextbTransform, mouse);
        prevbHover = prevbMouse.hit(prevbTransform, mouse);
        thumbHover = false;
        if (thumbVisible)
        {
            thumbHover = thumbMouse.hit(thumbTransform, mouse);
            if (thumbHover)
            {
                nextbHover = false;
                prevbHover = false;
            }
        }
    }

    public override void on_mouse_over(in Vector mouse)
    {
        on_mouse_enter(mouse);
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        on_mouse_enter(mouse);
    }

    public override bool hit_test(in Vector mouse)
    {
        return backMouse.hit(backTransform, mouse) || nextbMouse.hit(nextbTransform, mouse) ||
            prevbMouse.hit(prevbTransform, mouse) || (thumbVisible && thumbMouse.hit(thumbTransform, mouse));
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_OFFSET:
                offset = (Vector)arg1.Ref!;
                place_parts();
                return 0;

            case SCROLL_SET_RANGE:
                minRange = arg1.AsInt();
                maxRange = arg2.AsInt();
                if (arg1.AsInt() > arg2.AsInt())
                {
                    maxRange = arg1.AsInt();
                    minRange = arg2.AsInt();
                }
                if (scrollPosition > maxRange)
                {
                    scrollPosition = maxRange;
                }
                if (scrollPosition < minRange)
                {
                    scrollPosition = minRange;
                }
                update_thumb();
                notify();
                return 0;

            case SCROLL_SET_POS:
                scrollPosition = arg1.AsInt();
                if (scrollPosition < minRange)
                {
                    scrollPosition = minRange;
                }
                if (scrollPosition > maxRange && maxRange > minRange)
                {
                    scrollPosition = maxRange;
                }
                update_thumb();
                return 0;

            case SCROLLCONTROL_GET_MAX:
                return maxRange;

            case SCROLLCONTROL_GET_MIN:
                return minRange;

            case SCROLL_GET_POS:
                return scrollPosition;

            case SCROLLCONTROL_SET_PAGE_SIZE:
                pageSize = arg1.AsInt();
                lineSize = arg2 != 0 ? arg2.AsInt() : 1;
                return 0;

            case SCROLLCONTROL_GET_PAGE_SIZE:
                return pageSize;

            default:
                return base.handle_message(message, arg1, arg2);
        }
    }

    public override void move_hardpoint(in Vector delta)
    {
        backHp.Translation += delta;
        nextbHp.Translation += delta;
        prevbHp.Translation += delta;
        thumbHp0.Translation += delta;
        thumbHp1.Translation += delta;
    }

    public override void update_hardpoint()
    {
    }
}

internal static partial class ScrollControl_cpp
{
    internal static WINFACTORY<ScrollControl> factory;
    internal const double REPEAT_TIME = 0.3;

    internal static void PlaceModel(Object3D mesh, in Transform transform)
    {
        if (mesh.instance != -1)
        {
            DALib.Engine.SetTransform(mesh.get_instance(), transform);
            DALib.Engine.UpdateInstance(mesh.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    internal static void MoveModel(Object3D mesh, in Vector position)
    {
        if (mesh.instance != -1)
        {
            DALib.Engine.SetPosition(mesh.get_instance(), position);
            DALib.Engine.UpdateInstance(mesh.get_instance(), global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    internal static bool MeasureAlong(in Vector from, in Vector to, float x, float y, ref float along, ref float length)
    {
        Vector fromScreen = default;
        Vector toScreen = default;
        if (!interfaceCamera.PointToScreen(ref fromScreen.X, ref fromScreen.Y, ref fromScreen.Z, from) ||
            !interfaceCamera.PointToScreen(ref toScreen.X, ref toScreen.Y, ref toScreen.Z, to))
        {
            return false;
        }

        Vector d = toScreen - fromScreen;
        float dLength = fast_length(d);
        Vector e = new Vector(x, y, 0.0f) - fromScreen;
        float eLength = fast_length(e);
        if (dLength == 0.0f || eLength == 0.0f)
        {
            return false;
        }

        d = d / dLength;
        e = e / eLength;
        along = Vector.Dot(d, e) * eLength;
        length = dLength;
        return true;
    }
}
