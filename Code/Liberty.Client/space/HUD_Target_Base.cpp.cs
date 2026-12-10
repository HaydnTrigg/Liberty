
namespace Liberty.Client;
using static Liberty.Client.HUD_Target_Base_cpp;

public partial class InstanceBox
{
    public void add_children(int parent, in Transform frame, bool shields)
    {
        int child = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        while ((child = DALib.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child)) != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            if (!shields && is_shield_part(child))
            {
                continue;
            }

            Vector center = default;
            float radius = get_instance_sphere(child, ref center);
            Vector inner = frame.InverseRotateTranslate(center);

            Vector low = inner - new Vector(radius, radius, radius);
            if (low.X < min.X)
            {
                min.X = low.X;
            }
            if (low.Y < min.Y)
            {
                min.Y = low.Y;
            }
            if (low.Z < min.Z)
            {
                min.Z = low.Z;
            }

            Vector high = inner + new Vector(radius, radius, radius);
            if (high.X > max.X)
            {
                max.X = high.X;
            }
            if (high.Y > max.Y)
            {
                max.Y = high.Y;
            }
            if (high.Z > max.Z)
            {
                max.Z = high.Z;
            }

            add_children(child, frame, shields);
        }
    }

    public bool is_shield_part(int instance)
    {
        CObject? @object = (CObject?)DALib.Engine.GetUserObject(instance);
        return @object!.is_shield_part(@object.inst_to_part(instance));
    }
}

public partial class HUD_Target_Base
{
    public HUD_Target_Base()
    {
        pickedSubObj = SUBOBJ_ID_NONE;
        shown = false;
        frameWindow = null;
        viewSet = false;
    }

    public virtual void set_object(IObjRW? @object)
    {
        GameObject? ship = @object != null ? ObjDB_FindByID(@object.get_id(), (int)OBJDB_ANY) : null;
        if (ship != null && CSimple.cast(ship.CBase_state.cobj) == null)
        {
            ship = null;
        }
        if (view_object() == ship)
        {
            return;
        }

        viewObject.CopyFrom(ship);
        object_changed();
        if (viewObject.get() != null)
        {
            frame_ship();

            RGBA color = ScaleColor(colorLightBlueAlpha, WIRE_COLOR_SCALE);
            int instance = viewObject.get()!.get_index();
            StdMap<int, int> lods = new();
            ArchLod_SetInstanceLod(instance, 3, lods);
            wire.Init(instance, ColorToARGB(color));
            ArchLod_RestoreInstanceLods(instance, lods);
            mark_wire_parts();
        }
        else
        {
            wire.Clear();
        }
    }

    public virtual void toggle()
    {
    }

    public virtual void set_buttons(bool on)
    {
    }

    public virtual void draw_view()
    {
    }

    public virtual void show_names()
    {
    }

    public virtual void object_changed()
    {
    }

    public void mark_wire_parts()
    {
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object == null)
        {
            return;
        }

        CArchGrpTraverser groups = new();
        CArchGroup? group;
        while ((group = @object.archGroupManager.Traverse(groups)) != null)
        {
            wire.Mark(group.GetRootIndex(), false);
        }

        CEquipTraverser equips = new((int)CEquip.ATTACHED_TYPES);
        CEquip? equip;
        while ((equip = @object.equipManager.Traverse(equips)) != null)
        {
            int root = ((CAttachedEquip)equip).GetRootIndex();
            if (root != -1)
            {
                wire.Mark(root, true);
            }
        }
    }

    public void show_group_parts()
    {
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object == null)
        {
            return;
        }

        CArchGrpTraverser groups = new();
        CArchGroup? group;
        while ((group = @object.archGroupManager.Traverse(groups)) != null)
        {
            RGBA color = colorLightBlueAlpha;
            float damage = 1.0f - group.GetRelativeHealth();
            if (damage > 0.0f)
            {
                color = NeuroNet_GetGaugeColor(damage);
            }
            color = ScaleColor(color, WIRE_COLOR_SCALE);
            if (pickedSubObj == group.GetID() && !NeuroNet_IsUnavailable())
            {
                color = BlinkColor(color);
            }
            wire.Show(group.GetRootIndex(), false, ColorToARGB(color));
        }
    }

    public void show_equipment_parts()
    {
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object == null)
        {
            return;
        }

        CEquipTraverser equips = new((int)CEquip.ATTACHED_TYPES);
        CEquip? equip;
        while ((equip = @object.equipManager.Traverse(equips)) != null)
        {
            RGBA color = colorBlue;
            float damage = 1.0f - equip.GetRelativeHealth();
            if (damage > 0.0f)
            {
                color = NeuroNet_GetGaugeColor(damage);
            }

            if (CELauncher.cast(equip) != null)
            {
                CEGun? gun = CEGun.cast(equip);
                if (gun != null)
                {
                    Archetype.Gun? arch = gun.GunArch();
                    if (arch != null && !arch.autoTurret)
                    {
                        color = equip.IsActive() ? colorYellow : colorLightBlueAlpha;
                    }
                }
            }

            if (pickedSubObj == equip.GetID() && !NeuroNet_IsUnavailable())
            {
                color = BlinkColor(color);
            }
            int root = ((CAttachedEquip)equip).GetRootIndex();
            if (root != -1)
            {
                wire.Show(root, true, ColorToARGB(color));
            }
        }
    }

    public void show_wire_parts()
    {
        wire.HideMarked();
        show_group_parts();
        show_equipment_parts();
    }

    public void look_from_target(float distance)
    {
        CShip? ship = CShip.cast(watched_object());
        if (ship == null)
        {
            return;
        }
        Transform view = Transform.Identity;
        view = new Transform(GetDirectionMatrix(ship.transform, viewObject.get()!.get_position()), default);
        Vector point = viewObject.get()!.get_transform() * center;
        Vector offset = view.Orientation.GetK() * distance;

        if (CLoot.cast(view_object()) != null)
        {
            offset *= 4.0f;
        }

        view.Translation = point + offset;
        camera.set_transform(view);
    }

    public void place_view(ref Transform view, float distance)
    {
        Vector point = viewObject.get()!.get_transform() * center;
        view.Translation = point + view.Orientation.GetK() * distance;
        camera.set_transform(view);
    }

    private static float set_view_distanceScale;
    private static bool set_view_distanceScale_guard;

    public void set_view(bool turned, float shift)
    {
        Vector topLeft = viewCenter;
        topLeft.X -= viewHalfWidth;
        topLeft.Y += viewHalfHeight;
        Vector bottomRight = viewCenter;
        bottomRight.X += viewHalfWidth;
        bottomRight.Y -= viewHalfHeight;
        global::Liberty.Engine.Cameras.ViewPane pane = HUD_GetScreenRect(topLeft, bottomRight);

        float width = (float)(pane.X1 - pane.X0);
        ref readonly global::Liberty.Engine.Cameras.ViewPane screen = ref interfaceCamera.pane;
        pane.X0 += FloatToInt((screen.X1 - screen.X0 + 1) * shift);
        pane.X1 += FloatToInt((screen.X1 - screen.X0 + 1) * shift);
        float border = width * 0.125f;
        pane.X0 += FloatToInt(border);
        pane.Y0 += FloatToInt((pane.Y1 - pane.Y0) * 0.125f);
        pane.X1 -= FloatToInt(border);
        pane.Y1 -= FloatToInt(border);
        camera.set_pane(pane, true);

        if (!set_view_distanceScale_guard)
        {
            set_view_distanceScale = (float)(1.0 / global::System.MathF.Tan(VIEW_FOV * MathConstants.DegreesToRadians));
            set_view_distanceScale_guard = true;
        }
        camera.set_fovx(VIEW_FOV);

        if (!turned)
        {
            look_from_target(set_view_distanceScale * radius * 1.1f);
        }
        else
        {
            Transform view = new(viewObject.get()!.get_orientation(), default);
            view.Orientation.XRotateRight(-MathConstants.Pi / 2);
            place_view(ref view, set_view_distanceScale * radius * 1.1f);
        }

        glViewportCamera(camera, "Lancer/space/HUD_Target_Base.cpp", 303);
        glPerspectiveCamera(camera);
        viewSet = true;
    }

    public void pick_under_mouse()
    {
        if (NeuroNet_IsUnavailable())
        {
            pickedSubObj = SUBOBJ_ID_NONE;
            return;
        }

        ushort id = 0;
        int count = 0;
        uint ids = pick_sub_object(MousePosition.X, MousePosition.Y, ref id, ref count);
        if (ids == 0)
        {
            pickedSubObj = SUBOBJ_ID_NONE;
            return;
        }

        pickedSubObj = id;
        using ToolTipInfo tip = new();
        tip.id = pickedSubObj;
        if (count > 1)
        {
            string name = "";
            if (LoadResourceString(ids, ref name, 64) == 0)
            {
                name = "";
            }
            string text = Text.Fit(CFormat.Sprintf("(%d) %ls", count, name), 127);
            tip.text.CopyFrom(text);
        }
        else
        {
            tip.ids = ids;
        }
        ToolTip_Request(tip);
    }

    public override void draw()
    {
        if (!Mouse_IsEnabled() || Space_GetPlayer() == null || Letterbox_IsOn())
        {
            return;
        }

        bool drawView = shown && !((ButtonMover)this).IsActive();
        for (Win3D? window = child; window != null; window = window.next)
        {
            if (window.visible)
            {
                window.draw();
                if (drawView && window.as_control() == frameWindow)
                {
                    draw_view();
                }
            }
        }
        post_draw();
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_CLICKED && arg1 == MsgArg.Of(openButton))
        {
            toggle();
        }
        return 0;
    }

    public override void update()
    {
        update_Own();
        ((ButtonMover)this).Update();
        if (shown)
        {
            pick_under_mouse();
        }
    }

    public virtual void MoveDone()
    {
        if (!shown)
        {
            set_buttons(false);
        }
        shown = !shown;
    }

    public uint pick_sub_object(int x, int y, ref ushort id, ref int count)
    {
        id = 0;
        count = 0;
        if (!viewSet)
        {
            return 0;
        }
        CEqObj? @object = CEqObj.cast(view_object());
        if (@object == null)
        {
            return 0;
        }

        Vector point = default;
        camera.ScreenToPoint(ref point, (float)x, (float)y);
        Vector end = point + camera.Position;

        if (!hit_test(ScreenToWorld(interfaceCamera, (float)x, (float)y)))
        {
            return 0;
        }

        RayPick pick = new(true);
        pick.set_ray(camera.Position, end);
        uint ids = 0;
        CEquipTraverser equips = new((int)(CEquip.ATTACHED_TYPES & ~CEquip.SHIELD_TYPE));
        CEquip? equip;
        while ((equip = @object.equipManager.Traverse(equips)) != null)
        {
            CAttachedEquip attached = (CAttachedEquip)equip;
            if (attached.IsConnected() && pick.pick(attached.GetRootIndex(), PICK_DISTANCE))
            {
                id = equip.GetID();
                ids = equip.EquipArch()!.idsName;
                CELauncher? launcher = CELauncher.cast(equip);
                count = launcher != null ? launcher.GetAmmoCount() : 1;
            }
        }

        CArchGrpTraverser groups = new();
        CArchGroup? group;
        while ((group = @object.archGroupManager.Traverse(groups)) != null)
        {
            if (group.GetRootIndex() != -1 && pick.pick(group.GetRootIndex(), PICK_DISTANCE))
            {
                id = group.GetID();
                ids = NeuroNet_GetTypeName(group.GetCollisionGroupType());
                count = 1;
            }
        }
        return ids;
    }

    public override bool hit_test(in Vector mouse)
    {
        if (!Mouse_IsEnabled() || Space_GetPlayer() == null || Letterbox_IsOn())
        {
            return false;
        }

        if (shown)
        {
            Vector at = mouse * (viewCenter.Z / mouse.Z);
            float dx = at.X - (viewCenter.X - viewHalfWidth);
            float dy = (viewCenter.Y + viewHalfHeight) - at.Y;
            if (dx > 0.0f && dx < viewHalfWidth + viewHalfWidth && dy > 0.0f && dy < viewHalfHeight + viewHalfHeight)
            {
                return true;
            }
        }
        return base.hit_test(mouse);
    }

    public CEquip? get_equipment(ushort id)
    {
        if (id == SUBOBJ_ID_NONE)
        {
            return null;
        }
        CShip? ship = CShip.cast(watched_object());
        if (ship == null)
        {
            return null;
        }
        return ship.equipManager.FindByID(id);
    }
}

internal static partial class HUD_Target_Base_cpp
{
    internal const float VIEW_FOV = 35.0f;
    internal const float PICK_DISTANCE = 0.4f;
    internal const float WIRE_COLOR_SCALE = 0.7f;
}
