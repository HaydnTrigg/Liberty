using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class HudTargetBase : WindowControl, IHudItem, IButtonMover, Event.IHandler
{
    public ClientGameObject? ViewObject()
    {
        return (ClientGameObject?)ShownObject.Get();
    }

    protected SpaceObject RequiredShownObject => ShownObject.Get() ?? throw new InvalidOperationException("The HUD view shows no object.");

    public ClientGameObject? WatchedObject()
    {
        return (ClientGameObject?)ItemState.Target.Get();
    }

    public static void SetControlOffset(WindowControl control, in Vector offset)
    {
        control.SetModelOffset(offset);
    }

    public void FrameShip()
    {
        if (ShownObject.Get() != null)
        {
            InstanceBox box = new();
            ref readonly Transform frame = ref RequiredShownObject.GetTransform();
            box.Set(RequiredShownObject.GetIndex(), frame, false);
            box.GetSphere(ref ModelCenter);
            float width = box.Max.X - box.Min.X;
            float depth = box.Max.Z - box.Min.Z;
            ModelRadius = (width > depth ? width : depth) * 0.5f;
        }
    }

    public float ModelRadius;
    public Vector ModelCenter;
    public Watcher<SpaceObject> ShownObject = new();
    public CachedWire Wire = new();
    public ushort PickedSubObject;
    public GameCamera Camera = new();
    public bool ViewSet;
    public Vector ViewCenter;
    public float ViewHalfWidth;
    public float ViewHalfHeight;
    public WindowControl OpenButton
    {
        get => _openButton ?? throw new InvalidOperationException("The HUD window has no open button.");
        set => _openButton = value;
    }
    public WindowControl FrameWindow
    {
        get => _frameWindow ?? throw new InvalidOperationException("The HUD window has no frame.");
        set => _frameWindow = value;
    }
    private WindowControl? _openButton;
    private WindowControl? _frameWindow;
    public bool IsOpen;
    public Vector OpenPosition;

    public HudItemState ItemState { get; } = new();

    public ButtonMoverState ButtonMoverState { get; } = new();

    public abstract bool Handle(UserCommand @event);

    protected override void Destruct()
    {
        Camera.Delete();
        Wire.Delete();
        ShownObject.Delete();
        Event.IHandler.Destruct(this);
        base.Destruct();
        ItemState.Delete();
    }

    public HudTargetBase()
    {
        PickedSubObject = SubObjectIds.None;
        IsOpen = false;
        ViewSet = false;
    }

    public virtual void SetObject(SpaceObject? @object)
    {
        ClientGameObject? ship = @object != null ? ObjectDatabase.FindById(@object.GetId(), ObjectKind.Any) : null;
        if (ship != null && SimpleObject.Cast(ship.Link.CommonObject) == null)
        {
            ship = null;
        }
        if (ViewObject() == ship)
        {
            return;
        }

        ShownObject.CopyFrom(ship);
        ObjectChanged();
        if (ShownObject.Get() != null)
        {
            FrameShip();

            Rgba color = Rgba.Scale(InterfaceColors.LightBlueAlpha, WireColorScale);
            int instance = RequiredShownObject.GetIndex();
            Dictionary<int, int> lods = [];
            InstanceLods.Force(instance, 3, lods);
            Wire.Init(instance, Rgba.ToArgb(color));
            InstanceLods.Restore(lods);
            MarkWireParts();
        }
        else
        {
            Wire.Clear();
        }
    }

    public virtual void Toggle()
    {
    }

    public virtual void SetButtons(bool collapsed)
    {
    }

    public virtual void DrawView()
    {
    }

    public virtual void ShowNames()
    {
    }

    public virtual void ObjectChanged()
    {
    }

    public void MarkWireParts()
    {
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object == null)
        {
            return;
        }

        CollisionGroupTraverser groups = new();
        CollisionGroupInstance? group;
        while ((group = @object.CollisionGroupManager.Traverse(groups)) != null)
        {
            Wire.Mark(group.GetRootIndex(), false);
        }

        EquipTraverser equips = new(EquipType.Attached);
        Equip? equipment;
        while ((equipment = @object.EquipManager.Traverse(equips)) != null)
        {
            int root = ((AttachedEquip)equipment).GetRootIndex();
            if (root != -1)
            {
                Wire.Mark(root, true);
            }
        }
    }

    public void ShowGroupParts()
    {
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object == null)
        {
            return;
        }

        CollisionGroupTraverser groups = new();
        CollisionGroupInstance? group;
        while ((group = @object.CollisionGroupManager.Traverse(groups)) != null)
        {
            Rgba color = InterfaceColors.LightBlueAlpha;
            float damage = 1.0f - group.GetRelativeHealth();
            if (damage > 0.0f)
            {
                color = NeuroNet.GetGaugeColor(damage);
            }
            color = Rgba.Scale(color, WireColorScale);
            if (PickedSubObject == group.GetId() && !NeuroNet.IsUnavailable())
            {
                color = InterfaceColors.Blink(color);
            }
            Wire.Show(group.GetRootIndex(), false, Rgba.ToArgb(color));
        }
    }

    public void ShowEquipmentParts()
    {
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object == null)
        {
            return;
        }

        EquipTraverser equips = new(EquipType.Attached);
        Equip? equipment;
        while ((equipment = @object.EquipManager.Traverse(equips)) != null)
        {
            Rgba color = InterfaceColors.Blue;
            float damage = 1.0f - equipment.GetRelativeHealth();
            if (damage > 0.0f)
            {
                color = NeuroNet.GetGaugeColor(damage);
            }

            if (LauncherEquip.Cast(equipment) != null)
            {
                GunEquip? gun = GunEquip.Cast(equipment);
                if (gun != null)
                {
                    Archetype.Gun? gunArchetype = gun.GunArchetype();
                    if (gunArchetype != null && !gunArchetype.AutoTurret)
                    {
                        color = equipment.IsActive() ? InterfaceColors.Yellow : InterfaceColors.LightBlueAlpha;
                    }
                }
            }

            if (PickedSubObject == equipment.GetId() && !NeuroNet.IsUnavailable())
            {
                color = InterfaceColors.Blink(color);
            }
            int root = ((AttachedEquip)equipment).GetRootIndex();
            if (root != -1)
            {
                Wire.Show(root, true, Rgba.ToArgb(color));
            }
        }
    }

    public void ShowWireParts()
    {
        Wire.HideMarked();
        ShowGroupParts();
        ShowEquipmentParts();
    }

    public void LookFromTarget(float distance)
    {
        Ship? ship = Ship.Cast(WatchedObject());
        if (ship == null)
        {
            return;
        }
        Transform view = Transform.Identity;
        view = new Transform(OrientationMatrices.LookAt(ship.Transform, RequiredShownObject.GetPosition()), default);
        Vector point = RequiredShownObject.GetTransform() * ModelCenter;
        Vector offset = view.Orientation.GetK() * distance;

        if (Loot.Cast(ViewObject()) != null)
        {
            offset *= 4.0f;
        }

        view.Translation = point + offset;
        Camera.SetTransform(view);
    }

    public void PlaceView(ref Transform view, float distance)
    {
        Vector point = RequiredShownObject.GetTransform() * ModelCenter;
        view.Translation = point + view.Orientation.GetK() * distance;
        Camera.SetTransform(view);
    }

    private static float s_viewDistanceScale;
    private static bool s_viewDistanceScaleMade;

    public void SetView(bool turned, float shift)
    {
        Vector topLeft = ViewCenter;
        topLeft.X -= ViewHalfWidth;
        topLeft.Y += ViewHalfHeight;
        Vector bottomRight = ViewCenter;
        bottomRight.X += ViewHalfWidth;
        bottomRight.Y -= ViewHalfHeight;
        global::Liberty.Engine.Cameras.ViewPane pane = Hud.GetScreenRect(topLeft, bottomRight);

        float width = (float)(pane.Right - pane.Left);
        ref readonly global::Liberty.Engine.Cameras.ViewPane screen = ref WindowManager.Camera.ScreenPane;
        pane.Left += FloatToInt((screen.Right - screen.Left + 1) * shift);
        pane.Right += FloatToInt((screen.Right - screen.Left + 1) * shift);
        float border = width * 0.125f;
        pane.Left += FloatToInt(border);
        pane.Top += FloatToInt((pane.Bottom - pane.Top) * 0.125f);
        pane.Right -= FloatToInt(border);
        pane.Bottom -= FloatToInt(border);
        Camera.SetPane(pane);

        if (!s_viewDistanceScaleMade)
        {
            s_viewDistanceScale = (float)(1.0 / global::System.MathF.Tan(ViewFov * MathConstants.DegreesToRadians));
            s_viewDistanceScaleMade = true;
        }
        Camera.SetFovX(ViewFov);

        if (!turned)
        {
            LookFromTarget(s_viewDistanceScale * ModelRadius * 1.1f);
        }
        else
        {
            Transform view = new(RequiredShownObject.GetOrientation(), default);
            view.Orientation.XRotateRight(-MathConstants.Pi / 2);
            PlaceView(ref view, s_viewDistanceScale * ModelRadius * 1.1f);
        }

        OpenGl.SetViewportToCamera(Camera);
        OpenGl.PerspectiveCamera(Camera);
        ViewSet = true;
    }

    public void PickUnderMouse()
    {
        if (NeuroNet.IsUnavailable())
        {
            PickedSubObject = SubObjectIds.None;
            return;
        }

        ushort id = 0;
        int count = 0;
        StringId ids = PickSubObject(Mouse.Position.X, Mouse.Position.Y, ref id, ref count);
        if (ids == StringId.None)
        {
            PickedSubObject = SubObjectIds.None;
            return;
        }

        PickedSubObject = id;
        using ToolTipInfo tip = new();
        tip.Id = PickedSubObject;
        if (count > 1)
        {
            string name = "";
            if (ResourceStrings.Load(ids, ref name, 64) == 0)
            {
                name = "";
            }
            string text = $"({count}) {name}";
            tip.Text.CopyFrom(text);
        }
        else
        {
            tip.TextId = ids;
        }
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    public override void Draw()
    {
        if (!Mouse.IsEnabled() || Space.GetPlayer() == null || Letterbox.IsOn())
        {
            return;
        }

        bool drawView = IsOpen && !((IButtonMover)this).IsActive();
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            if (window.Visible)
            {
                window.Draw();
                if (drawView && window.AsControl() == FrameWindow)
                {
                    DrawView();
                }
            }
        }
    }

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked && sender == OpenButton)
        {
            Toggle();
        }
        return false;
    }

    public override void Update()
    {
        UpdateOwn();
        ((IButtonMover)this).UpdateMoves();
        if (IsOpen)
        {
            PickUnderMouse();
        }
    }

    public virtual void MoveDone()
    {
        if (!IsOpen)
        {
            SetButtons(false);
        }
        IsOpen = !IsOpen;
    }

    public StringId PickSubObject(int x, int y, ref ushort id, ref int count)
    {
        id = 0;
        count = 0;
        if (!ViewSet)
        {
            return StringId.None;
        }
        EquippedObject? @object = EquippedObject.Cast(ViewObject());
        if (@object == null)
        {
            return StringId.None;
        }

        Vector point = default;
        Camera.ScreenToPoint(ref point, (float)x, (float)y);
        Vector end = point + Camera.Position;

        if (!HitTest(MouseRay.ScreenToWorld(WindowManager.Camera, (float)x, (float)y)))
        {
            return StringId.None;
        }

        RayPick pick = new();
        pick.SetRay(Camera.Position, end);
        StringId ids = StringId.None;
        EquipTraverser equips = new((EquipType.Attached & ~EquipType.Shield));
        Equip? equipment;
        while ((equipment = @object.EquipManager.Traverse(equips)) != null)
        {
            AttachedEquip attached = (AttachedEquip)equipment;
            if (attached.IsConnected() && pick.Pick(attached.GetRootIndex(), PickDistance))
            {
                id = equipment.GetId();
                ids = equipment.GetArchetype().IdsName;
                LauncherEquip? launcher = LauncherEquip.Cast(equipment);
                count = launcher != null ? launcher.GetAmmoCount() : 1;
            }
        }

        CollisionGroupTraverser groups = new();
        CollisionGroupInstance? group;
        while ((group = @object.CollisionGroupManager.Traverse(groups)) != null)
        {
            if (group.GetRootIndex() != -1 && pick.Pick(group.GetRootIndex(), PickDistance))
            {
                id = group.GetId();
                ids = NeuroNet.GetPartName(group.GetCollisionGroupType());
                count = 1;
            }
        }
        return ids;
    }

    public override bool HitTest(in Vector mouse)
    {
        if (!Mouse.IsEnabled() || Space.GetPlayer() == null || Letterbox.IsOn())
        {
            return false;
        }

        if (IsOpen)
        {
            Vector point = mouse * (ViewCenter.Z / mouse.Z);
            float fromLeft = point.X - (ViewCenter.X - ViewHalfWidth);
            float fromTop = (ViewCenter.Y + ViewHalfHeight) - point.Y;
            if (fromLeft > 0.0f && fromLeft < ViewHalfWidth + ViewHalfWidth && fromTop > 0.0f && fromTop < ViewHalfHeight + ViewHalfHeight)
            {
                return true;
            }
        }
        return base.HitTest(mouse);
    }

    public Equip? GetEquipment(ushort id)
    {
        if (id == SubObjectIds.None)
        {
            return null;
        }
        Ship? ship = Ship.Cast(WatchedObject());
        if (ship == null)
        {
            return null;
        }
        return ship.EquipManager.FindById(id);
    }

    internal const float ViewFov = 35.0f;
    internal const float PickDistance = 0.4f;
    internal const float WireColorScale = 0.7f;

    public const float WindowMoveTime = 0.3f;
}
