using System;
using System.Collections.Generic;
using System.Linq;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Files.Text;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Platform.Interop;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Interface;

public class ShipViewControl : WindowControl
{
    public override void MoveTo(in Vector position) => MoveToOwn(position);

    public IdString ShipId = new();

    public readonly Object3D Model = new();

    public Matrix3 Orientation;

    public Vector Ypr;

    public readonly EngineCamera Camera = new();

    public Rgba Ambient = new();

    public readonly EngineLight?[] Lights = new EngineLight?[8];

    public Vector ViewSize;

    public Vector HardpointPosition;

    public Vector ViewOffset;

    public ViewPane ScreenPane;

    public float Radius;

    public Vector Center;

    public EngineInstance? Instance;

    public Rgba WireColor = new();

    public Rgba RectangleColor = new();

    public readonly EquipmentItemList Equipment = new();

    public ShipEquipmentModels? Models;

    public Vector Rotation;

    public Vector RotationSpeed;

    public EngineInstance? Selected;

    public Vector DragYpr;

    public Vector LastMouse;

    public readonly List<Object3D> Icons = [];

    public readonly List<HardpointType> Types = [];

    public readonly List<ShipViewHardpoint> Hardpoints = [];

    public ShipViewControl()
    {
        Reset();

        HardpointPosition = ViewSize = ViewOffset = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
        WireColor = InterfaceColors.LightBlueAlpha;
        RectangleColor = InterfaceColors.LightBlueAlpha;
        Rotation = RotationSpeed = new Vector(0.0f, 0.0f, 0.0f);
        Ambient = new Rgba(0, 0, 0, 255);

        ReadOnlySpan<Vector> directions = [new Vector(1.0f, 1.0f, -1.0f), new Vector(-0.965f, 0.259f, 0.965f), new Vector(-1.0f, -1.0f, 1.0f)];
        ReadOnlySpan<Rgba> colors = [new Rgba(255, 255, 255, 255), new Rgba(50, 70, 100, 255), new Rgba(50, 70, 100, 255)];
        for (int lightIndex = 0; lightIndex < LightCount; lightIndex++)
        {
            EngineLight light = new(LightType.Invalid);
            Lights[lightIndex] = light;
            light.SetType(LightType.Directional, false);
            Vector direction = directions[lightIndex];
            direction.Normalize();
            light.SetDirection(-direction);
            light.SetColor(colors[lightIndex]);
            light.Enable();
        }
    }

    public void Reset()
    {
        Selected = Instance = null;
        LastMouse = new Vector(0.0f, 0.0f, 0.0f);
        DragYpr = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void ReleaseIcons()
    {
        foreach (var icon in Icons)
        {
            if (icon.Instance != null)
                icon.Release();
            icon.Delete();
        }
        Icons.Clear();
    }

    public override void Delete()
    {
        ReleaseIcons();

        for (int lightIndex = 0; lightIndex < LightCount; lightIndex++)
            Require(Lights[lightIndex]).Delete();

        Models?.Delete();
        Models = null;
        Model.Release();

        Equipment.Delete();
        Model.Delete();
        base.Delete();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        IniFileReader? ini = ((IniWindowSetup?)setup)?.Reader;

        base.Setup(parent, setup);

        if (ini != null)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("rot_speed"))
                {
                    RotationSpeed = ini.GetVector();
                }
                else if (ini.IsValue("offset"))
                {
                    ViewOffset = ini.GetVector();
                }
                else if (ini.IsValue("object_ypr"))
                {
                    Ypr = ini.GetVector();
                    Orientation.SetOrientation(Ypr.Y, Ypr.Z, Ypr.X);
                }
                else if (ini.IsValue("viewSize"))
                {
                    ViewSize = ini.GetVector();
                }
                else if (ini.IsValue("hardpoint"))
                {
                    FindHardpoint(this, ini.GetValueString());
                }
                else if (ini.IsValue("show_rect"))
                {
                }
                else if (ini.IsValue("show_wireframe"))
                {
                }
                else if (ini.IsValue("rect_color"))
                {
                    SetColor(ref RectangleColor, ini.GetValueNumber(0), ini.GetValueNumber(1), ini.GetValueNumber(2), ini.GetValueNumber(3));
                }
                else if (ini.IsValue("wire_color"))
                {
                    SetColor(ref WireColor, ini.GetValueNumber(0), ini.GetValueNumber(1), ini.GetValueNumber(2), ini.GetValueNumber(3));
                }
            }
        }
        return true;
    }

    public void Initialize(in Vector rotationSpeed, in Vector offset, in Vector ypr, in Vector viewSize, string? hardpoint, in Rgba rectangleColor, in Rgba wireColor)
    {
        this.RotationSpeed = rotationSpeed;
        ViewOffset = offset;
        this.Ypr = ypr;
        Orientation.SetOrientation(this.Ypr.Y, this.Ypr.Z, this.Ypr.X);
        this.ViewSize = viewSize;
        if (hardpoint != null)
            FindHardpoint(this, hardpoint);
        this.RectangleColor = rectangleColor;
        this.WireColor = wireColor;
    }

    public override void Draw()
    {
        DrawOwn();
        if (Instance == null)
            return;
        if (ScreenPane.Left == 0 && ScreenPane.Top == 0 && ScreenPane.Right == 0 && ScreenPane.Bottom == 0)
            return;

        EngineLight.DisableAll();
        Rgb color = default;
        color.R = Ambient.R;
        color.G = Ambient.G;
        color.B = Ambient.B;
        EngineLight.SetAmbient(color);
        IRenderCamera view = Camera;
        EngineLight.UpdateAll(Lights, (uint)LightCount, view, null);

        Camera.SetFovY(FovY);
        Camera.SetPane(ScreenPane);
        Span<int> viewport = stackalloc int[4];
        OpenGl.GetViewport(viewport);
        OpenGl.SetViewportToCamera(view);

        ViewPane pane = view.Pane;
        Rect area = default;
        area.Left = 0;
        area.Top = 0;
        area.Right = pane.Right - pane.Left - 1;
        area.Bottom = pane.Bottom - pane.Top - 1;
        RenderHost.Pipeline.Clear(clearColor: false, clearDepth: true,
            new PixelRectangle { Left = area.Left, Top = area.Top, Right = area.Right, Bottom = area.Bottom });
        OpenGl.PerspectiveCamera(view);

        RenderHost.Pipeline.States.ZEnable = true;
        RenderHost.Pipeline.States.ZFunction = CompareFunction.LessEqual;
        RenderHost.Pipeline.States.ZWriteEnable = true;
        RenderHost.Renderer.RenderInstance(view, Instance, 1.0f, new RenderOptions { SkipCulling = true }, null, null);
        OpenGl.Disable(GlCapability.DepthTest);
        RenderHost.Pipeline.States.ZEnable = false;
        RenderHost.Pipeline.States.ZFunction = CompareFunction.Always;
        RenderHost.Pipeline.States.ZWriteEnable = false;
        OpenGl.Disable(GlCapability.DepthTest);

        OpenGl.SetCamera(WindowManager.Camera);
        OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);

        Rgb white = default;
        white.R = 255;
        white.G = 255;
        white.B = 255;
        EngineLight.DisableAll();
        EngineLight.SetAmbient(white);
    }

    public override bool OnMouseButton(WindowEvent mouseEvent) => base.OnMouseButton(mouseEvent);

    public bool GetLongAxis(ref Vector axis)
    {
        if (Model.Instance == null || Models != null)
            return false;
        Span<float> box = [0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f];
        RenderHost.Renderer.GetBoundingBox(Model.Instance.Archetype, 1.0f, box);
        float lengthX = box[0] - box[1];
        float lengthY = box[2] - box[3];
        float lengthZ = box[4] - box[5];
        if (lengthX > lengthY && lengthX > lengthZ && (lengthZ + lengthY) / (lengthZ + lengthY + lengthX) < 0.5f)
            axis.X = 1.0f;
        else if (lengthY > lengthX && lengthY > lengthZ && (lengthZ + lengthX) / (lengthZ + lengthY + lengthX) < 0.5f)
            axis.Y = 1.0f;
        else if (lengthZ > lengthX && lengthZ > lengthY && (lengthY + lengthX) / (lengthZ + lengthY + lengthX) < 0.5f)
            axis.Z = 1.0f;
        else
            return false;
        return true;
    }

    public override void Update()
    {
        if (Model.IsValid())
        {
            if (!RotationSpeed.Equal(new Vector(0.0f, 0.0f, 0.0f), 0.0f))
            {
                Rotation += RotationSpeed * (float)FrameTiming.GetDelta();

                Matrix3 turnedOrientation = default;
                turnedOrientation.SetOrientation(Rotation.Y + Ypr.Y, Rotation.Z + Ypr.Z, Ypr.X + Rotation.X);
                Model.SetOrientation(turnedOrientation);
                Model.UpdateInstance();

                Vector axis = new Vector(0.0f, 0.0f, 0.0f);
                if (GetLongAxis(ref axis))
                {
                    float sphereRadius = -1.0f;
                    Vector sphereCenter = default;
                    Instance?.GetBoundingSphere(out sphereRadius, out sphereCenter);
                    Vector turned = new Transform(turnedOrientation, sphereCenter).RotateTranslate(axis * sphereRadius);
                    Vector half = (turned - sphereCenter) * 0.5f;
                    Model.Instance?.Transform = new Transform(turnedOrientation, half);
                    Model.Instance?.UpdateJoints();
                }
            }
            else
            {
                Model.SetOrientation(Orientation);
                Model.UpdateInstance();
            }
        }
        UpdatePane(Transform.Translation, true);
    }

    public override bool HitTest(in Vector mouse)
    {
        Vector screen = default;
        WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, mouse * 1000.0f);
        return ScreenPane.Left < screen.X && ScreenPane.Right > screen.X && ScreenPane.Top < screen.Y && ScreenPane.Bottom > screen.Y;
    }

    public void Drag(bool start)
    {
        Vector screen = default;
        WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, WindowManager.MousePosition * 1000.0f);
        if (!(screen.X > ScreenPane.Left && ScreenPane.Right > screen.X && screen.Y > ScreenPane.Top && ScreenPane.Bottom > screen.Y))
            return;

        float halfWidth = (ScreenPane.Right - ScreenPane.Left) * 0.5f;
        float halfHeight = (ScreenPane.Bottom - ScreenPane.Top) * 0.5f;
        float across = (ScreenPane.Left + halfWidth - screen.X) / MathF.Abs(halfWidth);
        float down = (ScreenPane.Top + halfHeight - screen.Y) / MathF.Abs(halfHeight);
        Vector angles = new Vector(180.0f - across * 90.0f, -90.0f - down * 90.0f, 0.0f);
        if (start)
        {
            LastMouse = angles;
            return;
        }

        Vector delta = angles - LastMouse;
        if (DragYpr.Y > 180.0f || DragYpr.Y < -180.0f)
            delta.X = -delta.X;
        DragYpr += delta;
        LastMouse = angles;
        while (DragYpr.X < -360.0f)
            DragYpr.X += 360.0f;
        while (DragYpr.Y < -360.0f)
            DragYpr.Y += 360.0f;
        while (DragYpr.X > 360.0f)
            DragYpr.X -= 360.0f;
        while (DragYpr.Y > 360.0f)
            DragYpr.Y -= 360.0f;

        Ypr = DragYpr;
        Orientation.SetOrientation(Ypr.Y, Ypr.Z, Ypr.X);
    }

    public void SetDragYpr(in Vector ypr) => DragYpr = ypr;

    public void SetEquipment(EquipmentItemList? list)
    {
        if (Models != null)
        {
            Models.Release();
            Models.Delete();
            Models = null;
        }
        if (list == null)
            return;

        Equipment.Equip.Clear();
        Equipment.CopyFrom(list);
        Models = new ShipEquipmentModels();
        Models.Load(Instance);

        HardpointSummary? summary = Models.Hardpoints;
        Equipment.Equip.RemoveAll(item => item.IsInternal() || Require(summary).FindName(item.GetHardpoint().GetString()) == -1);
        Models.Attach(Equipment);
        ReleaseIcons();

        for (int iconIndex = 0; iconIndex < Models.HardpointCount; iconIndex++)
        {
            Object3D icon = new();
            icon.Load(MountPointModel, null, true);
            Icons.Add(icon);
        }
    }

    public void SetInstance(EngineInstance? instance, bool @fixed)
    {
        if (instance == null)
        {
            this.Instance = null;
            if (Model.IsValid())
                Model.Release();
            return;
        }

        this.Instance = instance;
        InstanceBox box = new();
        box.Set(instance, instance.Transform, true);
        box.GetSphere(ref Center);
        float width = box.GetMax().X - box.GetMin().X;
        float depth = box.GetMax().Z - box.GetMin().Z;
        Radius = (width > depth ? width : depth) * 0.5f;
        instance.GetBoundingSphere(out _, out Vector sphereCenter);
        Radius += sphereCenter.Magnitude();
        if (@fixed)
            Radius = 14.0f;
        PlaceCamera();
        ScreenPane.Left = ScreenPane.Top = ScreenPane.Right = ScreenPane.Bottom = 0;
    }

    public void PlaceCamera()
    {
        if (Instance == null)
            return;

        float scale = (float)(1.0 / Math.Tan(FovY * MathConstants.Pi / 180.0));
        float distance;
        if (Radius < 1.0f)
            distance = Radius * 2.0f;
        else
            distance = scale * Radius < 2.0 ? 2.0f : scale * Radius;

        Transform cameraTransform = Instance.Transform;
        cameraTransform.Orientation.XRotateRight(-MathConstants.Pi / 2);
        Vector position = Instance.Transform.RotateTranslate(Center);
        cameraTransform.Translation = position + cameraTransform.Orientation.GetK() * distance;
        Camera.SetTransform(cameraTransform);
    }

    public void Load(string? file, string? materials, bool @fixed, bool damaged)
    {
        if (file != null && file.Length != 0)
        {
            Model.Release();
            Model.Load(file, materials, false);
            if (damaged)
                ShipObject.ApplyDamage(Model.Instance);

            SetInstance(Model.Instance, @fixed);
            Vector sphereCenter = default;
            Instance?.GetBoundingSphere(out _, out sphereCenter);
            Transform world = Instance?.Transform ?? Transform.Identity;
            Matrix3 worldOrientation = world.Orientation;
            Transform modelTransform = Transform.Identity;
            modelTransform.Translation = Matrix3.TransposeMultiply(worldOrientation, sphereCenter - world.Translation);
            Model.Instance?.Transform = modelTransform;
            Model.Instance?.UpdateJoints();
        }
    }

    public void SetShip(ArchetypeId shipArchetypeId, bool @fixed, bool damaged)
    {
        SetEquipment(null);
        ShipId.Id = shipArchetypeId.Value;
        Archetype.Ship ship = Archetype.RequireShip(new ArchetypeId(ShipId.Id));
        ModelLibraries?[] libraries = new ModelLibraries?[4];
        int count = ModelLibraryRegister.LoadList(ship.RequireClientObject<ArchetypeClient.Root>().MaterialLibraries, libraries, 4);
        Load(ship.ArchetypeFile.GetString(), null, @fixed, damaged);
        for (int libraryIndex = 0; libraryIndex < count; libraryIndex++)
            ModelLibraryRegister.Release(ref libraries[libraryIndex]);
    }

    public void Select(EngineInstance? instance)
    {
        if (instance == null)
            return;

        Selected = instance;
    }

    public void Deselect() => Selected = null;

    public EngineInstance? FindInstance(string? hardpoint)
    {
        if (Models != null)
        {
            HardpointSummary? summary = Models.Hardpoints;
            for (int hardpointIndex = 0; summary != null && hardpointIndex < summary.GetCount(); hardpointIndex++)
            {
                if (string.Equals(summary.GetName(hardpointIndex), hardpoint, StringComparison.OrdinalIgnoreCase))
                    return Models.GetInstance(hardpointIndex);
            }
        }
        return null;
    }

    public string? FindFreeHardpoint(EquipmentItem? item, bool any)
    {
        if (item == null)
            return null;
        return FindFreeHardpoint(GoodList.GetGoodId(item.ArchetypeId), any);
    }

    public string? FindFreeHardpoint(GoodId good, bool any)
    {
        if (Models == null || good == GoodId.None)
            return null;

        List<string> found = [];
        Archetype.Gun? gun = null;
        Archetype.ShieldGenerator? shield = null;
        HardpointType type = HardpointTypes.OfGood(good, ref gun, ref shield);

        Archetype.Ship? ship = Archetype.GetShipByName(ShipId);
        HardpointSummary? summary = Models.Hardpoints;
        foreach (var hardpointType in Require(ship).HardpointTypes)
        {
            bool gunFits = type == HardpointType.Gun && gun != null && HardpointTypes.Fits(gun, hardpointType.Type);
            bool shieldFits = shield != null && HardpointTypes.IsShieldGenerator(type) && HardpointTypes.Fits(shield, hardpointType.Type);
            if (hardpointType.Type != type && !gunFits && !shieldFits)
                continue;

            foreach (CacheString name in hardpointType.Hardpoints)
            {
                for (int hardpointIndex = 0; summary != null && hardpointIndex < summary.GetCount(); hardpointIndex++)
                {
                    string? hardpoint = summary.GetName(hardpointIndex);
                    if (hardpoint != null && string.Equals(hardpoint, name.GetString(), StringComparison.OrdinalIgnoreCase))
                    {
                        if (any)
                            return hardpoint;
                        if (Models.GetInstance(hardpointIndex) == null)
                        {
                            if (!gunFits)
                                return hardpoint;
                            found.Add(hardpoint);
                        }
                    }
                }
            }
            if (!gunFits && !shieldFits)
                break;
        }

        if (found.Count == 0)
            return null;
        if (found.Count == 1)
            return found[0];

        int best = 0;
        int bestIndex = 9999;
        int listed = GetHardpointCount();
        for (int foundIndex = 0; foundIndex < found.Count; foundIndex++)
        {
            for (int listedIndex = 0; listedIndex < listed; listedIndex++)
            {
                if (string.Equals(Hardpoints[listedIndex].Name, found[foundIndex], StringComparison.OrdinalIgnoreCase))
                {
                    if (listedIndex < bestIndex)
                    {
                        bestIndex = listedIndex;
                        best = foundIndex;
                    }
                    break;
                }
            }
        }
        return found[best];
    }

    public void UpdatePane(in Vector position, bool camera)
    {
        Vector boxCenter = HardpointPosition + ViewOffset + position;
        Vector screen = new Vector(0.0f, 0.0f, 0.0f);
        WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, boxCenter - ViewSize);
        ScreenPane.Left = FloatToInt(screen.X);
        ScreenPane.Top = FloatToInt(screen.Y);
        WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, boxCenter + ViewSize);
        ScreenPane.Right = FloatToInt(screen.X);
        ScreenPane.Bottom = FloatToInt(screen.Y);

        if (ScreenPane.Left < 0 || ScreenPane.Top < 0 || ScreenPane.Right < 0 || ScreenPane.Bottom < 0)
        {
            ScreenPane.Left = ScreenPane.Top = ScreenPane.Right = ScreenPane.Bottom = 0;
            return;
        }
        if (camera)
        {
            this.Camera.SetPane(ScreenPane);
            this.Camera.SetClip(0.1f, 10000.0f);
        }
    }

    public void GetTypes(string? hardpoint)
    {
        Types.Clear();
        if (hardpoint == null || ShipId.IsEmpty())
            return;

        Archetype.Ship? ship = Archetype.GetShipByName(ShipId);
        foreach (var hardpointType in Require(ship).HardpointTypes)
        {
            foreach (CacheString name in hardpointType.Hardpoints)
            {
                if (string.Equals(hardpoint, name.GetString(), StringComparison.OrdinalIgnoreCase))
                    Types.Add(hardpointType.Type);
            }
        }
    }

    public void SetViewSize(in Vector size) => ViewSize = size;

    public void SetRotationSpeed(in Vector speed) => RotationSpeed = speed;

    public void SetYpr(in Vector ypr)
    {
        this.Ypr = ypr;
        Orientation.SetOrientation(this.Ypr.Y, this.Ypr.Z, this.Ypr.X);
    }

    public void SetHardpointPosition(in Vector position) => HardpointPosition = position;

    public void SetRectangleColor(ReadOnlySpan<float> color) => SetColor(ref RectangleColor, color[0], color[1], color[2], color[3]);

    public void SetWireColor(ReadOnlySpan<float> color) => SetColor(ref WireColor, color[0], color[1], color[2], color[3]);

    public void ListHardpoints()
    {
        Hardpoints.Clear();
        if (Models == null)
            return;

        HardpointSummary? summary = Models.Hardpoints;
        List<ShipViewHardpoint> typedHardpoints = [];
        for (int hardpointIndex = 0; summary != null && hardpointIndex < summary.GetCount(); hardpointIndex++)
        {
            string? name = summary.GetName(hardpointIndex);
            GetTypes(name);
            if (Types.Count == 0 || name == null)
                continue;

            int best = -1;
            HardpointType bestType = HardpointType.None;
            for (int typeNameIndex = 0; typeNameIndex < HardpointTypes.GetCount(); typeNameIndex++)
            {
                HardpointType type = HardpointTypes.s_names[typeNameIndex].Type;
                foreach (var allowed in Types)
                {
                    if (type == allowed && type > bestType)
                    {
                        bestType = type;
                        best = typeNameIndex;
                    }
                }
            }
            if (best >= 0)
            {
                typedHardpoints.Add(new ShipViewHardpoint(HardpointTypes.s_names[best].Ids, name, HardpointTypes.GetKind(bestType),
                    HardpointTypes.GetGroup(bestType), best));
            }
        }

        List<ShipViewHardpoint> sorted = [.. typedHardpoints.OrderByDescending(entry => entry.Order)
            .ThenByDescending(entry => entry.Name, AsciiLowerCaseComparer.Instance)];
        for (int entryIndex = sorted.Count - 1; entryIndex >= 0; entryIndex--)
        {
            ShipViewHardpoint entry = sorted[entryIndex];
            Hardpoints.Add(new ShipViewHardpoint(entry.Ids, entry.Name, entry.Kind, entry.Group));
        }
    }

    public int GetHardpointCount() => Hardpoints.Count;

    public ShipViewHardpoint? GetHardpoint(int index)
    {
        if (index < 0 || index >= Hardpoints.Count)
            return null;
        return Hardpoints[index];
    }

    internal const float FovY = 25.0f;

    internal const int LightCount = 3;

    internal const string MountPointModel = "Interface\\NeuroNet\\Inventory\\mountpoint.3db";

    internal static void SetColor(ref Rgba color, double red, double green, double blue, double alpha)
    {
        color.R = (byte)DoubleToInt(red * 255.0);
        color.G = (byte)DoubleToInt(green * 255.0);
        color.B = (byte)DoubleToInt(blue * 255.0);
        color.A = (byte)DoubleToInt(alpha * 255.0);
    }

    internal static void FindHardpoint(ShipViewControl view, string? name)
    {
        view.HardpointTransform = Liberty.Engine.Mathematics.Transform.Identity;
        if (view.Parent != null)
        {
            if (view.Parent.AsControl() is { } control)
            {
                control.GetHardpointTransform(name, ref view.HardpointTransform);
                view.HardpointPosition = view.HardpointTransform.Translation;
            }
        }
    }
}
