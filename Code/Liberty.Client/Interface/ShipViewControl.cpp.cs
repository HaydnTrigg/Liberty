
namespace Liberty.Client;
using static Liberty.Client.ShipViewControl_cpp;

public partial struct HardpointTypeName
{
    public int type;
    public int ids;
}

public partial class ShipViewControl
{
    public ShipViewControl()
    {
        models = null;
        radius = 0.0f;
        hardpointKind = 2;
        reset();

        hardpointPos = viewSize = viewOffset = new Vector(0.0f, 0.0f, 0.0f);
        orientation = Matrix3.Identity;
        wireColor = colorLightBlueAlpha;
        rectColor = colorLightBlueAlpha;
        unknown4C4 = new RGBA(195, 184, 32, 255);
        fovy = 25.0f;
        rotation = rotSpeed = new Vector(0.0f, 0.0f, 0.0f);
        ambient = new RGBA(0, 0, 0, 255);

        global::System.ReadOnlySpan<Vector> directions = [new Vector(1.0f, 1.0f, -1.0f), new Vector(-0.965f, 0.259f, 0.965f), new Vector(-1.0f, -1.0f, 1.0f)];
        global::System.ReadOnlySpan<RGBA> colors = [new RGBA(255, 255, 255, 255), new RGBA(50, 70, 100, 255), new RGBA(50, 70, 100, 255)];
        lightCount = 3;
        for (int i = 0; i < lightCount; i++)
        {
            lights[i] = new EngineLight(-1);
            lights[i]!.set_type(EngineLight.DIRECTIONAL, false);
            Vector direction = directions[i];
            direction.Normalize();
            lights[i]!.set_direction(-direction);
            lights[i]!.set_color(colors[i]);
            lights[i]!.enable();
        }
        unknown55C = false;
    }

    public void reset()
    {
        hpType = 0;
        gun = null;
        shield = null;
        unknown4F4 = 0;
        unknown4F8 = 0;
        unknown4F0 = selected = instance = -1;
        unknown518_0 = false;
        unknown518_1 = false;
        showRect = false;
        showWireframe = false;
        unknown518_4 = false;
        unknown518_5 = false;
        unknown518_6 = false;
        unknown518_7 = false;
        lastMouse = new Vector(0.0f, 0.0f, 0.0f);
        dragYpr = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void release_icons()
    {
        foreach (var icon in icons)
        {
            if (icon!.get_instance() != -1)
                icon.release();
            icon.Delete();
        }
        icons.clear();
    }

    protected override void Destruct()
    {
        release_icons();

        for (int i = 0; i < lightCount; i++)
            lights[i]!.Delete();

        models?.Delete();
        models = null;
        model.release();

        equipment.Delete();
        model.Delete();
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();

        base.setup(parent, param);

        if (ini != null)
        {
            while (ini.read_value())
            {
                if (ini.is_value("rot_speed"))
                {
                    rotSpeed = ini.get_vector();
                }
                else if (ini.is_value("offset"))
                {
                    viewOffset = ini.get_vector();
                }
                else if (ini.is_value("object_ypr"))
                {
                    ypr = ini.get_vector();
                    orientation.SetOrientation(ypr.Y, ypr.Z, ypr.X);
                }
                else if (ini.is_value("viewSize"))
                {
                    viewSize = ini.get_vector();
                }
                else if (ini.is_value("hardpoint"))
                {
                    FindHardpoint(this, ini.get_value_string());
                }
                else if (ini.is_value("show_rect"))
                {
                    showRect = ini.value_num(0) != 0;
                }
                else if (ini.is_value("show_wireframe"))
                {
                    showWireframe = ini.value_num(0) != 0;
                }
                else if (ini.is_value("rect_color"))
                {
                    SetColor(ref rectColor, ini.value_num(0), ini.value_num(1), ini.value_num(2), ini.value_num(3));
                }
                else if (ini.is_value("wire_color"))
                {
                    SetColor(ref wireColor, ini.value_num(0), ini.value_num(1), ini.value_num(2), ini.value_num(3));
                }
            }
        }
        return true;
    }

    public void init(in Vector rotSpeed, in Vector offset, in Vector ypr, in Vector viewSize, string? hardpoint, bool showRect, bool showWireframe, in RGBA rectColor, in RGBA wireColor)
    {
        this.rotSpeed = rotSpeed;
        viewOffset = offset;
        this.ypr = ypr;
        orientation.SetOrientation(this.ypr.Y, this.ypr.Z, this.ypr.X);
        this.viewSize = viewSize;
        if (hardpoint != null)
            FindHardpoint(this, hardpoint);
        this.showRect = showRect;
        this.showWireframe = showWireframe;
        this.rectColor = rectColor;
        this.wireColor = wireColor;
    }

    public override void draw()
    {
        draw_Own();
        if (instance == -1)
            return;
        if (rect.X0 == 0 && rect.Y0 == 0 && rect.X1 == 0 && rect.Y1 == 0)
            return;

        EngineLight.disable_all();
        RGB color = default;
        color.r = ambient.r;
        color.g = ambient.g;
        color.b = ambient.b;
        EngineLight.set_ambient(color);
        global::Liberty.Engine.Cameras.IRenderCamera view = camera;
        EngineLight.update_all(lights, (uint)lightCount, view, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());

        camera.set_fovy(fovy);
        camera.set_pane(rect, true);
        global::System.Span<int> viewport = stackalloc int[4];
        glGetIntegerv(GL_VIEWPORT, viewport);
        glViewportCamera(view, "Lancer/Interface/ShipViewControl.cpp", 503);

        global::Liberty.Engine.Cameras.ViewPane pane = view.Pane;
        global::Liberty.Platform.Interop.Rect area = default;
        area.Left = 0;
        area.Top = 0;
        area.Right = pane.X1 - pane.X0 - 1;
        area.Bottom = pane.Y1 - pane.Y0 - 1;
        ClientDALib.Pipeline!.Clear(global::Liberty.Graphics.ClearFlags.Depth,
            new global::Liberty.Graphics.PixelRectangle { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom });
        glPerspectiveCamera(view);

        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 1u);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareLessEqual);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
        ClientDALib.Renderer!.RenderInstance(view, instance, 1.0f, global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum | global::Liberty.Rendering.Meshes.RenderFlags.DontCullFaces, null, null);
        glDisable(GL_DEPTH_TEST);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZEnable, 0u);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction, global::Liberty.Graphics.D3D8Values.CompareAlways);
        ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 0u);
        glDisable(GL_DEPTH_TEST);

        glCamera(interfaceCamera);
        glViewport(viewport[0], viewport[1], viewport[2], viewport[3], "Lancer/Interface/ShipViewControl.cpp", 525);

        RGB white = default;
        white.r = 255;
        white.g = 255;
        white.b = 255;
        EngineLight.disable_all();
        EngineLight.set_ambient(white);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        return base.on_mouse_button(@event);
    }

    public override bool can_place_at(in Vector position)
    {
        update_rect(position, false);
        int screenWidth = interfaceCamera.pane.X1 - interfaceCamera.pane.X0 + 1;
        int screenHeight = interfaceCamera.pane.Y1 - interfaceCamera.pane.Y0 + 1;
        return rect.X0 > 0 && rect.X1 < screenWidth && rect.Y0 > 0 && rect.Y1 < screenHeight;
    }

    public bool get_long_axis(ref Vector axis)
    {
        if (model.instance == -1 || models != null)
            return false;
        int archetype = DALib.Engine.GetInstanceArchetype(model.instance);
        if (archetype == -1)
            return false;

        global::System.Span<float> box = [0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f];
        ClientDALib.Renderer!.GetBoundingBox(archetype, 1.0f, box);
        DALib.Engine.ReleaseArchetype(archetype);
        float dx = box[0] - box[1];
        float dy = box[2] - box[3];
        float dz = box[4] - box[5];
        if (dx > dy && dx > dz && (dz + dy) / (dz + dy + dx) < 0.5f)
            axis.X = 1.0f;
        else if (dy > dx && dy > dz && (dz + dx) / (dz + dy + dx) < 0.5f)
            axis.Y = 1.0f;
        else if (dz > dx && dz > dy && (dy + dx) / (dz + dy + dx) < 0.5f)
            axis.Z = 1.0f;
        else
            return false;
        return true;
    }

    public override void update()
    {
        if (model.is_valid())
        {
            if (!rotSpeed.Equal(new Vector(0.0f, 0.0f, 0.0f), 0.0f))
            {
                rotation += rotSpeed * (float)Timing_GetDelta();

                Matrix3 m = default;
                m.SetOrientation(rotation.Y + ypr.Y, rotation.Z + ypr.Z, ypr.X + rotation.X);
                model.set_orientation(m);
                model.update();

                Vector axis = new Vector(0.0f, 0.0f, 0.0f);
                if (get_long_axis(ref axis))
                {
                    float r;
                    Vector c;
                    DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out r, out c);
                    Vector turned = new Transform(m, c).RotateTranslate(axis * r);
                    Vector half = (turned - c) * 0.5f;
                    DALib.Engine.SetTransform(model.instance, new Transform(m, half));
                    DALib.Engine.UpdateInstance(model.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
            }
            else
            {
                model.set_orientation(orientation);
                model.update();
            }
        }
        update_rect(transform.Translation, true);
    }

    public override bool hit_test(in Vector mouse)
    {
        Vector screen = default;
        interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, mouse * 1000.0f);
        return rect.X0 < screen.X && rect.X1 > screen.X && rect.Y0 < screen.Y && rect.Y1 > screen.Y;
    }

    public void drag(bool start)
    {
        Vector screen = default;
        interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, Win3D_GetMousePosition() * 1000.0f);
        if (!(screen.X > rect.X0 && rect.X1 > screen.X && screen.Y > rect.Y0 && rect.Y1 > screen.Y))
            return;

        float halfWidth = (rect.X1 - rect.X0) * 0.5f;
        float halfHeight = (rect.Y1 - rect.Y0) * 0.5f;
        float across = (rect.X0 + halfWidth - screen.X) / global::System.MathF.Abs(halfWidth);
        float down = (rect.Y0 + halfHeight - screen.Y) / global::System.MathF.Abs(halfHeight);
        Vector angles = new Vector(180.0f - across * 90.0f, -90.0f - down * 90.0f, 0.0f);
        if (start)
        {
            lastMouse = angles;
            return;
        }

        Vector delta = angles - lastMouse;
        if (dragYpr.Y > 180.0f || dragYpr.Y < -180.0f)
            delta.X = -delta.X;
        dragYpr += delta;
        lastMouse = angles;
        while (dragYpr.X < -360.0f)
            dragYpr.X += 360.0f;
        while (dragYpr.Y < -360.0f)
            dragYpr.Y += 360.0f;
        while (dragYpr.X > 360.0f)
            dragYpr.X -= 360.0f;
        while (dragYpr.Y > 360.0f)
            dragYpr.Y -= 360.0f;

        ypr = dragYpr;
        orientation.SetOrientation(ypr.Y, ypr.Z, ypr.X);
    }

    public void set_drag_ypr(in Vector ypr)
    {
        dragYpr = ypr;
    }

    public void set_equipment(EquipDescList? list)
    {
        if (models != null)
        {
            models.release();
            models.Delete();
            models = null;
        }
        if (list == null)
            return;

        equipment.equip.clear();
        equipment.CopyFrom(list);
        models = new ShipEquipmentModels();
        models.load(instance);

        HardpointSummary? summary = models.hardpoints;
        for (var it = equipment.equip.begin(); it != equipment.equip.end();)
        {
            if (it.Value.is_internal() || summary!.find_name(it.Value.get_hardpoint().get_string()) == -1)
                it = equipment.equip.erase(it);
            else
                ++it;
        }
        models.attach(equipment);
        release_icons();

        icons.reserve(models.count);
        for (int i = 0; i < models.count; i++)
        {
            Object3D icon = new();
            icon.load(MOUNT_POINT_MODEL, null, true);
            icons.push_back(icon);
        }
    }

    public void set_instance(int instance, bool @fixed)
    {
        if (instance == -1)
        {
            this.instance = -1;
            if (model.is_valid())
                model.release();
            return;
        }

        this.instance = instance;
        InstanceBox box = new();
        box.set(instance, DALib.Engine.GetTransform(instance), true);
        box.get_sphere(ref center);
        float width = box.get_max().X - box.get_min().X;
        float depth = box.get_max().Z - box.get_min().Z;
        radius = (width > depth ? width : depth) * 0.5f;
        float size;
        Vector sphereCenter;
        DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out size, out sphereCenter);
        radius += sphereCenter.Magnitude();
        if (@fixed)
            radius = 14.0f;
        place_camera(1);
        rect.X0 = rect.Y0 = rect.X1 = rect.Y1 = 0;
    }

    public void place_camera(int mode)
    {
        if (instance == -1)
            return;

        float scale = (float)(1.0 / global::System.Math.Tan(fovy * MathConstants.Pi / 180.0));
        float distance;
        if (radius < 1.0f)
            distance = radius * 2.0f;
        else
            distance = scale * radius < 2.0 ? 2.0f : scale * radius;

        if (mode == 1)
        {
            Transform t = DALib.Engine.GetTransform(instance);
            t.Orientation.XRotateRight(-MathConstants.Pi / 2);
            Vector position = DALib.Engine.GetTransform(instance).RotateTranslate(center);
            t.Translation = position + t.Orientation.GetK() * distance;
            camera.set_transform(t);
        }
        else if (mode == 0)
        {
            Transform t = DALib.Engine.GetTransform(instance);
            Vector position = t.RotateTranslate(center);
            t.Translation = position + t.Orientation.GetK() * distance;
            camera.set_transform(t);
        }
    }

    public bool load(string? file, string? materials, bool @fixed, bool damaged)
    {
        if (file != null && file.Length != 0)
        {
            model.release();
            model.load(file, materials, false);
            if (damaged)
                ShipObject_ApplyDamage(model.instance);

            set_instance(model.instance, @fixed);
            float r;
            Vector c;
            DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out r, out c);
            Transform world = DALib.Engine.GetTransform(instance);
            Matrix3 m = world.Orientation;
            Transform t = Transform.Identity;
            t.Translation = Matrix3.TransposeMultiply(m, c - world.Translation);
            DALib.Engine.SetTransform(model.instance, t);
            DALib.Engine.UpdateInstance(model.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        return instance != -1;
    }

    public bool set_ship(uint archID, bool @fixed, bool damaged)
    {
        set_equipment(null);
        shipID.id = archID;
        Archetype.Ship? ship = Archetype.GetShip(shipID.id);
        MaterialLibEntry?[] libs = new MaterialLibEntry?[4];
        int count = MaterialLib_LoadList(((Archetype_Client.CliRoot)ship!.cliObj!).materialLibs, libs, 4);
        load(ship.archName.get_string(), null, @fixed, damaged);
        for (int i = 0; i < count; i++)
            MaterialLib_Release(ref libs[i]);
        return true;
    }

    public void select(int instance, bool unknown, uint archID)
    {
        if (instance == -1)
            return;

        selected = instance;
        unknown518_4 = unknown;
        float r;
        Vector c;
        DALib.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out r, out c);
        selectedRadius = selectedSize = r;

        int archetype = DALib.Engine.GetInstanceArchetype(instance);
        if (archetype != -1)
        {
            global::System.Span<float> box = [0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f];
            ClientDALib.Renderer!.GetBoundingBox(archetype, 1.0f, box);
            float width = box[0] - box[1];
            selectedSize = r < width ? r : width;
            DALib.Engine.ReleaseArchetype(archetype);
        }
    }

    public void set_type(int type, Archetype.Gun? gun, Archetype.ShieldGenerator? shield, bool unknown)
    {
        hpType = type;
        this.gun = gun;
        this.shield = shield;
        selected = -1;
        unknown518_5 = unknown;
        unknown518_4 = false;
    }

    public void set_type(EquipDesc? item, bool unknown)
    {
        Archetype.Gun? gun = null;
        Archetype.ShieldGenerator? shield = null;
        int type = GetEquipmentHardpointType(item!.get_arch_id(), ref gun, ref shield);
        set_type(type, gun, shield, unknown);
    }

    public void set_type(uint good, bool unknown)
    {
        Archetype.Gun? gun = null;
        Archetype.ShieldGenerator? shield = null;
        int type = good != 0 ? GetGoodHardpointType(good, ref gun, ref shield) : 0;
        set_type(type, gun, shield, unknown);
    }

    public string? find_hardpoint(int instance)
    {
        if (instance != -1 && models != null)
        {
            for (int i = 0; i < models.count; i++)
            {
                if (models.get_instance(i) == instance && models.hardpoints != null)
                    return models.hardpoints.get_name(i);
            }
        }
        return null;
    }

    public int find_instance(string? hardpoint)
    {
        if (models != null)
        {
            HardpointSummary? summary = models.hardpoints;
            for (int i = 0; summary != null && i < summary.get_count(); i++)
            {
                if (CRuntime.StrICmp(summary.get_name(i), hardpoint) == 0)
                    return models.get_instance(i);
            }
        }
        return -1;
    }

    public string? find_free_hardpoint(EquipDesc? item, bool any)
    {
        if (item == null)
            return null;
        return find_free_hardpoint(Arch2Good(item.archID), any);
    }

    public string? find_free_hardpoint(uint good, bool any)
    {
        if (models == null || good == 0)
            return null;

        StdVector<string?> found = new();
        Archetype.Gun? gun = null;
        Archetype.ShieldGenerator? shield = null;
        int type = GetGoodHardpointType(good, ref gun, ref shield);

        Archetype.Ship? ship = Archetype.GetShipByName(shipID);
        HardpointSummary? summary = models.hardpoints;
        foreach (var hp in ship!.hpTypes)
        {
            bool gunFits = type == (int)HP_GUN && gun != null && FitsType(gun, (int)hp.type);
            bool shieldFits = shield != null && IsShieldGeneratorType(type) && FitsType(shield, (int)hp.type);
            if ((int)hp.type != type && !gunFits && !shieldFits)
                continue;

            foreach (ref var name in hp.hardpoints)
            {
                for (int h = 0; summary != null && h < summary.get_count(); h++)
                {
                    string? hardpoint = summary.get_name(h);
                    if (hardpoint != null && CRuntime.StrICmp(hardpoint, name.get_string()) == 0)
                    {
                        if (any)
                            return hardpoint;
                        if (models.get_instance(h) == -1)
                        {
                            if (!gunFits)
                                return hardpoint;
                            found.push_back(hardpoint);
                        }
                    }
                }
            }
            if (!gunFits && !shieldFits)
                break;
        }

        if (found.empty())
            return null;
        if (found.size() == 1)
            return found[0];

        int best = 0;
        int bestIndex = 9999;
        int listed = get_hardpoint_count();
        for (int i = 0; i < found.size(); i++)
        {
            for (int j = 0; j < listed; j++)
            {
                if (CRuntime.StrICmp(get_hardpoint(j)!.name, found[i]) == 0)
                {
                    if (j < bestIndex)
                    {
                        bestIndex = j;
                        best = i;
                    }
                    break;
                }
            }
        }
        return found[best];
    }

    public void update_rect(in Vector position, bool camera)
    {
        Vector at = hardpointPos + viewOffset + position;
        Vector screen = new Vector(0.0f, 0.0f, 0.0f);
        interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, at - viewSize);
        rect.X0 = FloatToInt(screen.X);
        rect.Y0 = FloatToInt(screen.Y);
        interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, at + viewSize);
        rect.X1 = FloatToInt(screen.X);
        rect.Y1 = FloatToInt(screen.Y);

        if (rect.X0 < 0 || rect.Y0 < 0 || rect.X1 < 0 || rect.Y1 < 0)
        {
            rect.X0 = rect.Y0 = rect.X1 = rect.Y1 = 0;
            return;
        }
        if (camera)
        {
            this.camera.set_pane(rect, true);
            this.camera.set_clip(0.1f, 10000.0f);
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case SHIPVIEW_SET_HARDPOINT_KIND:
                hardpointKind = arg1.AsInt();
                return 0;
            case WIN_SET_RENDER_FLAGS:
                showWireframe = (ushort)arg1.Value != 0;
                return 0;
            default:
                return base.handle_message(message, arg1, arg2);
        }
    }

    public bool has_type(int type)
    {
        return Std.find(types.begin(), types.end(), (HpAttachmentType)type) != types.end();
    }

    public void get_types(string? hardpoint)
    {
        types.clear();
        if (hardpoint == null || shipID.IsEmpty())
            return;

        Archetype.Ship? ship = Archetype.GetShipByName(shipID);
        foreach (var hp in ship!.hpTypes)
        {
            foreach (ref var name in hp.hardpoints)
            {
                if (CRuntime.StrICmp(hardpoint, name.get_string()) == 0)
                    types.push_back(hp.type);
            }
        }
    }

    public bool has_kind(int kind)
    {
        foreach (var type in types)
        {
            if (GetHardpointKind((int)type) == kind)
                return true;
        }
        return false;
    }

    public void set_view_size(in Vector size)
    {
        viewSize = size;
    }

    public void set_rot_speed(in Vector speed)
    {
        rotSpeed = speed;
    }

    public void set_ypr(in Vector ypr)
    {
        this.ypr = ypr;
        orientation.SetOrientation(this.ypr.Y, this.ypr.Z, this.ypr.X);
    }

    public void set_hardpoint_pos(in Vector pos)
    {
        hardpointPos = pos;
    }

    public void set_show_rect(bool show)
    {
        showRect = show;
    }

    public void set_show_wireframe(bool show)
    {
        showWireframe = show;
    }

    public void set_rect_color(global::System.ReadOnlySpan<float> color)
    {
        SetColor(ref rectColor, color[0], color[1], color[2], color[3]);
    }

    public void set_wire_color(global::System.ReadOnlySpan<float> color)
    {
        SetColor(ref wireColor, color[0], color[1], color[2], color[3]);
    }

    public void list_hardpoints()
    {
        hardpoints.clear();
        if (models == null)
            return;

        HardpointSummary? summary = models.hardpoints;
        StdVector<ShipViewHardpoint> list = new();
        for (int i = 0; summary != null && i < summary.get_count(); i++)
        {
            string? name = summary.get_name(i);
            get_types(name);
            if (types.empty())
                continue;

            int best = -1;
            int bestType = 0;
            for (int j = 0; j < GetHardpointTypeCount(); j++)
            {
                int type = hardpointTypes[j].type;
                foreach (var allowed in types)
                {
                    if (type == (int)allowed && type > bestType)
                    {
                        bestType = type;
                        best = j;
                    }
                }
            }
            if (best >= 0)
            {
                list.push_back(new ShipViewHardpoint(hardpointTypes[best].ids, name!, GetHardpointKind(bestType),
                    GetHardpointGroup(bestType), best));
            }
        }

        Std.stable_sort<ShipViewHardpoint>(list.begin(), list.end(), (a, b) =>
        {
            return b.order < a.order || (b.order == a.order && CRuntime.StrICmp(b.name, a.name) < 0);
        });
        for (var it = list.rbegin(); it != list.rend(); ++it)
            hardpoints.push_back(new ShipViewHardpoint(it.Value.ids, it.Value.name, it.Value.kind, it.Value.group));
    }

    public int get_hardpoint_count()
    {
        return hardpoints.size();
    }

    public ShipViewHardpoint? get_hardpoint(int index)
    {
        if (index < 0 || index >= hardpoints.size())
            return null;
        return hardpoints[index];
    }
}

public static partial class Globals
{
    public static int GetEquipmentHardpointType(uint archID, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        gun = null;
        shield = null;

        Archetype.Equipment? equipment = Archetype.GetEquipment(archID);
        if (equipment == null)
            return 0;

        int type = (int)equipment.get_hp_type();
        if (type == (int)HP_NONE)
            return (int)HP_CARGO;
        if (type == (int)HP_GUN || type == (int)HP_TURRET || type == (int)HP_TORPEDO)
            type = (int)HP_GUN;
        if (type == (int)HP_GUN)
            gun = (Archetype.Gun)equipment;
        else if (IsShieldGeneratorType(type) && equipment.get_class_type() == Archetype.AClassType.SHIELD_GENERATOR)
            shield = (Archetype.ShieldGenerator)equipment;
        return type;
    }

    public static int GetEquipmentHardpointType(EquipDesc? item, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        return GetEquipmentHardpointType(item!.get_arch_id(), ref gun, ref shield);
    }

    public static int GetHardpointTypeCount()
    {
        return hardpointTypes.Length;
    }

    public static int GetHardpointType(int index)
    {
        if (index >= 0 && index < GetHardpointTypeCount())
            return hardpointTypes[index].type;
        return 0;
    }

    public static int GetHardpointGroup(int type)
    {
        switch ((HpAttachmentType)type)
        {
            case HP_TORPEDO:
            case HP_TORPEDO_SPECIAL_1:
                return 1;
            case HP_TORPEDO_SPECIAL_2:
                return 2;
            case HP_MINE_DROPPER:
                return 3;
            case HP_TURRET:
            case HP_TURRET_SPECIAL_1:
            case HP_TURRET_SPECIAL_2:
            case HP_TURRET_SPECIAL_3:
            case HP_TURRET_SPECIAL_4:
            case HP_TURRET_SPECIAL_5:
            case HP_TURRET_SPECIAL_6:
            case HP_TURRET_SPECIAL_7:
            case HP_TURRET_SPECIAL_8:
            case HP_TURRET_SPECIAL_9:
            case HP_TURRET_SPECIAL_10:
                return 4;
            case HP_COUNTERMEASURE_DROPPER:
                return 5;
            case HP_SHIELD_GENERATOR:
            case HP_FIGHTER_SHIELD_GENERATOR:
            case HP_FIGHTER_SHIELD_SPECIAL_1:
            case HP_FIGHTER_SHIELD_SPECIAL_2:
            case HP_FIGHTER_SHIELD_SPECIAL_3:
            case HP_FIGHTER_SHIELD_SPECIAL_4:
            case HP_FIGHTER_SHIELD_SPECIAL_5:
            case HP_FIGHTER_SHIELD_SPECIAL_6:
            case HP_FIGHTER_SHIELD_SPECIAL_7:
            case HP_FIGHTER_SHIELD_SPECIAL_8:
            case HP_FIGHTER_SHIELD_SPECIAL_9:
            case HP_FIGHTER_SHIELD_SPECIAL_10:
                return 6;
            case HP_ELITE_SHIELD_GENERATOR:
            case HP_ELITE_SHIELD_SPECIAL_1:
            case HP_ELITE_SHIELD_SPECIAL_2:
            case HP_ELITE_SHIELD_SPECIAL_3:
            case HP_ELITE_SHIELD_SPECIAL_4:
            case HP_ELITE_SHIELD_SPECIAL_5:
            case HP_ELITE_SHIELD_SPECIAL_6:
            case HP_ELITE_SHIELD_SPECIAL_7:
            case HP_ELITE_SHIELD_SPECIAL_8:
            case HP_ELITE_SHIELD_SPECIAL_9:
            case HP_ELITE_SHIELD_SPECIAL_10:
                return 7;
            case HP_FREIGHTER_SHIELD_GENERATOR:
            case HP_FREIGHTER_SHIELD_SPECIAL_1:
            case HP_FREIGHTER_SHIELD_SPECIAL_2:
            case HP_FREIGHTER_SHIELD_SPECIAL_3:
            case HP_FREIGHTER_SHIELD_SPECIAL_4:
            case HP_FREIGHTER_SHIELD_SPECIAL_5:
            case HP_FREIGHTER_SHIELD_SPECIAL_6:
            case HP_FREIGHTER_SHIELD_SPECIAL_7:
            case HP_FREIGHTER_SHIELD_SPECIAL_8:
            case HP_FREIGHTER_SHIELD_SPECIAL_9:
            case HP_FREIGHTER_SHIELD_SPECIAL_10:
                return 8;
            case HP_THRUSTER:
                return 9;
            default:
                return 0;
        }
    }

    public static bool FitsType(Archetype.Gun? arch, int type)
    {
        int count = arch!.get_number_of_hp_types();
        for (int i = 0; i < count; i++)
        {
            if (type == (int)arch.get_hp_type_by_index(i))
                return true;
        }
        return false;
    }

    public static bool FitsType(Archetype.ShieldGenerator? arch, int type)
    {
        int count = arch!.get_number_of_hp_types();
        for (int i = 0; i < count; i++)
        {
            if (type == (int)arch.get_hp_type_by_index(i))
                return true;
        }
        return false;
    }
}

internal static partial class ShipViewControl_cpp
{
    internal static readonly HardpointTypeName[] hardpointTypes =
    {
        new() { type = (int)HP_GUN_SPECIAL_1, ids = 1525 },
        new() { type = (int)HP_GUN_SPECIAL_2, ids = 1526 },
        new() { type = (int)HP_GUN_SPECIAL_3, ids = 1527 },
        new() { type = (int)HP_GUN_SPECIAL_4, ids = 1528 },
        new() { type = (int)HP_GUN_SPECIAL_5, ids = 1529 },
        new() { type = (int)HP_GUN_SPECIAL_6, ids = 1530 },
        new() { type = (int)HP_GUN_SPECIAL_7, ids = 1531 },
        new() { type = (int)HP_GUN_SPECIAL_8, ids = 1532 },
        new() { type = (int)HP_GUN_SPECIAL_9, ids = 1533 },
        new() { type = (int)HP_GUN_SPECIAL_10, ids = 1534 },
        new() { type = (int)HP_TURRET, ids = 1524 },
        new() { type = (int)HP_TURRET_SPECIAL_1, ids = 1731 },
        new() { type = (int)HP_TURRET_SPECIAL_2, ids = 1732 },
        new() { type = (int)HP_TURRET_SPECIAL_3, ids = 1733 },
        new() { type = (int)HP_TURRET_SPECIAL_4, ids = 1734 },
        new() { type = (int)HP_TURRET_SPECIAL_5, ids = 1735 },
        new() { type = (int)HP_TURRET_SPECIAL_6, ids = 1736 },
        new() { type = (int)HP_TURRET_SPECIAL_7, ids = 1737 },
        new() { type = (int)HP_TURRET_SPECIAL_8, ids = 1738 },
        new() { type = (int)HP_TURRET_SPECIAL_9, ids = 1739 },
        new() { type = (int)HP_TURRET_SPECIAL_10, ids = 1740 },
        new() { type = (int)HP_TORPEDO, ids = 1521 },
        new() { type = (int)HP_TORPEDO_SPECIAL_1, ids = 1741 },
        new() { type = (int)HP_TORPEDO_SPECIAL_2, ids = 1742 },
        new() { type = (int)HP_MINE_DROPPER, ids = 1522 },
        new() { type = (int)HP_COUNTERMEASURE_DROPPER, ids = 1523 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_1, ids = 1700 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_2, ids = 1701 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_3, ids = 1702 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_4, ids = 1704 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_5, ids = 1705 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_6, ids = 1706 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_7, ids = 1707 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_8, ids = 1708 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_9, ids = 1709 },
        new() { type = (int)HP_FIGHTER_SHIELD_SPECIAL_10, ids = 1710 },
        new() { type = (int)HP_FIGHTER_SHIELD_GENERATOR, ids = 1517 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_1, ids = 1711 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_2, ids = 1712 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_3, ids = 1713 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_4, ids = 1714 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_5, ids = 1715 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_6, ids = 1716 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_7, ids = 1717 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_8, ids = 1718 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_9, ids = 1719 },
        new() { type = (int)HP_ELITE_SHIELD_SPECIAL_10, ids = 1720 },
        new() { type = (int)HP_ELITE_SHIELD_GENERATOR, ids = 1518 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_1, ids = 1721 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_2, ids = 1722 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_3, ids = 1723 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_4, ids = 1724 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_5, ids = 1725 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_6, ids = 1726 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_7, ids = 1727 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_8, ids = 1728 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_9, ids = 1729 },
        new() { type = (int)HP_FREIGHTER_SHIELD_SPECIAL_10, ids = 1730 },
        new() { type = (int)HP_FREIGHTER_SHIELD_GENERATOR, ids = 1519 },
        new() { type = (int)HP_THRUSTER, ids = 1520 }
    };
    internal static WINFACTORY<ShipViewControl> factory;
    internal static string MOUNT_POINT_MODEL { get; set => field = Text.Fit(value, 43); } = "Interface\\NeuroNet\\Inventory\\mountpoint.3db";

    internal static bool IsShieldGeneratorType(int type)
    {
        return type == (int)HP_SHIELD_GENERATOR || type == (int)HP_FIGHTER_SHIELD_GENERATOR || type == (int)HP_ELITE_SHIELD_GENERATOR ||
            type == (int)HP_FREIGHTER_SHIELD_GENERATOR;
    }

    internal static int GetGoodHardpointType(uint good, ref Archetype.Gun? gun, ref Archetype.ShieldGenerator? shield)
    {
        GoodInfo? info = GoodList.find_by_id(good);
        if (info != null)
            return GetEquipmentHardpointType(info.archID, ref gun, ref shield);
        return 0;
    }

    internal static int GetHardpointKind(int type)
    {
        switch ((HpAttachmentType)type)
        {
            case HP_GUN:
            case HP_TORPEDO:
            case HP_MINE_DROPPER:
            case HP_COUNTERMEASURE_DROPPER:
            case HP_TURRET:
            case HP_GUN_SPECIAL_1:
            case HP_GUN_SPECIAL_2:
            case HP_GUN_SPECIAL_3:
            case HP_GUN_SPECIAL_4:
            case HP_GUN_SPECIAL_5:
            case HP_GUN_SPECIAL_6:
            case HP_GUN_SPECIAL_7:
            case HP_GUN_SPECIAL_8:
            case HP_GUN_SPECIAL_9:
            case HP_GUN_SPECIAL_10:
            case HP_TURRET_SPECIAL_1:
            case HP_TURRET_SPECIAL_2:
            case HP_TURRET_SPECIAL_3:
            case HP_TURRET_SPECIAL_4:
            case HP_TURRET_SPECIAL_5:
            case HP_TURRET_SPECIAL_6:
            case HP_TURRET_SPECIAL_7:
            case HP_TURRET_SPECIAL_8:
            case HP_TURRET_SPECIAL_9:
            case HP_TURRET_SPECIAL_10:
            case HP_TORPEDO_SPECIAL_2:
            case HP_TORPEDO_SPECIAL_1:
                return HARDPOINT_KIND_WEAPON;
            case HP_SHIELD_GENERATOR:
            case HP_FIGHTER_SHIELD_GENERATOR:
            case HP_ELITE_SHIELD_GENERATOR:
            case HP_FREIGHTER_SHIELD_GENERATOR:
            case HP_THRUSTER:
            case HP_FIGHTER_SHIELD_SPECIAL_1:
            case HP_FIGHTER_SHIELD_SPECIAL_2:
            case HP_FIGHTER_SHIELD_SPECIAL_3:
            case HP_FIGHTER_SHIELD_SPECIAL_4:
            case HP_FIGHTER_SHIELD_SPECIAL_5:
            case HP_FIGHTER_SHIELD_SPECIAL_6:
            case HP_FIGHTER_SHIELD_SPECIAL_7:
            case HP_FIGHTER_SHIELD_SPECIAL_8:
            case HP_FIGHTER_SHIELD_SPECIAL_9:
            case HP_FIGHTER_SHIELD_SPECIAL_10:
            case HP_ELITE_SHIELD_SPECIAL_1:
            case HP_ELITE_SHIELD_SPECIAL_2:
            case HP_ELITE_SHIELD_SPECIAL_3:
            case HP_ELITE_SHIELD_SPECIAL_4:
            case HP_ELITE_SHIELD_SPECIAL_5:
            case HP_ELITE_SHIELD_SPECIAL_6:
            case HP_ELITE_SHIELD_SPECIAL_7:
            case HP_ELITE_SHIELD_SPECIAL_8:
            case HP_ELITE_SHIELD_SPECIAL_9:
            case HP_ELITE_SHIELD_SPECIAL_10:
            case HP_FREIGHTER_SHIELD_SPECIAL_1:
            case HP_FREIGHTER_SHIELD_SPECIAL_2:
            case HP_FREIGHTER_SHIELD_SPECIAL_3:
            case HP_FREIGHTER_SHIELD_SPECIAL_4:
            case HP_FREIGHTER_SHIELD_SPECIAL_5:
            case HP_FREIGHTER_SHIELD_SPECIAL_6:
            case HP_FREIGHTER_SHIELD_SPECIAL_7:
            case HP_FREIGHTER_SHIELD_SPECIAL_8:
            case HP_FREIGHTER_SHIELD_SPECIAL_9:
            case HP_FREIGHTER_SHIELD_SPECIAL_10:
                return HARDPOINT_KIND_EQUIPMENT;
            default:
                return HARDPOINT_KIND_OTHER;
        }
    }

    internal static void SetColor(ref RGBA color, double r, double g, double b, double a)
    {
        color.r = (byte)DoubleToInt(r * 255.0);
        color.g = (byte)DoubleToInt(g * 255.0);
        color.b = (byte)DoubleToInt(b * 255.0);
        color.a = (byte)DoubleToInt(a * 255.0);
    }

    internal static void FindHardpoint(ShipViewControl? view, string? name)
    {
        view!.hardpointTransform = Transform.Identity;
        if (view.parent != null)
        {
            WinControl? control = view.parent.as_control();
            if (control != null)
            {
                control.get_hardpoint_transform(name, ref view.hardpointTransform);
                view.hardpointPos = view.hardpointTransform.Translation;
            }
        }
    }
}
