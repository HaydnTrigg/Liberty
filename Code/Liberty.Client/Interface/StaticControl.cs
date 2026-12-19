using System;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Graphics;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Interface;

public class StaticControl : WindowControl
{
    public bool NoMeshRender;

    public bool NoWireRender;

    public bool NoColoring;

    public bool CustomColors;

    public bool RenderToWindow;

    public bool ZClear;

    public readonly EngineCamera Camera = new();

    public Rgba MeshColor = new();

    public Rgba WireColor = new();

    public float ForceRadius;

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        IniFileReader? ini = ((IniWindowSetup?)setup)?.Reader;

        SetupOwn(parent);

        if (ini != null)
        {
            while (ini.ReadValue())
            {
                if (ini.IsValue("mesh"))
                {
                    SetModel(ini.GetValueString(), null);
                }
                else if (ini.IsValue("mouse_size"))
                {
                    Size = ini.GetVector();
                }
                else if (ini.IsValue("offset"))
                {
                    Offset = ini.GetVector();
                    if (Object.Instance != null)
                    {
                        Object.Instance?.Transform = new Transform(Offset + Transform.Translation);
                        Object.Instance?.UpdateJoints();
                    }
                }
                else if (ini.IsValue("hardpoint"))
                {
                    Hardpoint = ini.GetValueString();
                    HardpointTransform = Transform.Identity;
                    if (parent != null)
                    {
                        if (parent.AsControl() is { } control)
                        {
                            HardpointFound = control.GetHardpointTransform(ini.GetValueString(), ref HardpointTransform);
                        }
                    }
                }
                else if (ini.IsValue("no_z_enable"))
                {
                    ZEnable = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("zclear"))
                {
                    ZClear = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_mesh_render"))
                {
                    NoMeshRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_wire_render"))
                {
                    NoWireRender = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_coloring"))
                {
                    NoColoring = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("render_to_window"))
                {
                    RenderToWindow = ini.GetValueNumber(0) != 0;
                }
                else if (ini.IsValue("no_clear_render"))
                {
                }
                else if (ini.IsValue("force_radius"))
                {
                    ForceRadius = (float)ini.GetValueNumber(0);
                }
                else if (ini.IsValue("rotation_speed") || ini.IsValue("enable_rotation") ||
                    ini.IsValue("starting_yaw_pitch_roll"))
                {
                }
            }
        }

        if (this.Parent != null)
        {
            this.Parent.MoveTo(this.Parent.Transform.Translation);
        }
        return true;
    }

    public void Initialize(string? model, in Vector position, string? hardpoint, in Vector size, bool zEnable, bool zClear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, int forceRadius)
    {
        if (model != null)
        {
            SetModel(model, null);
        }
        this.Size = size;
        Offset = position;
        if (Object.Instance != null)
        {
            Object.Instance?.Transform = new Transform(Offset + Transform.Translation);
            Object.Instance?.UpdateJoints();
        }

        if (hardpoint != null)
        {
            this.Hardpoint = hardpoint;
            HardpointTransform = Transform.Identity;
            if (Parent != null)
            {
                if (Parent.AsControl() is { } control)
                {
                    HardpointFound = control.GetHardpointTransform(hardpoint, ref HardpointTransform);
                }
            }
        }

        this.ZEnable = zEnable;
        this.ZClear = zClear;
        this.NoMeshRender = noMeshRender;
        this.NoWireRender = noWireRender;
        this.NoColoring = noColoring;
        this.RenderToWindow = renderToWindow;
        this.ForceRadius = (float)forceRadius;
    }

    public override void Draw()
    {
        DrawOwn();
        if (!ClientConfig.IsOptionOn(ConfigOption.NeuroNet) || !ClientConfig.IsOptionOn(ConfigOption.Interface) ||
            !ClientConfig.IsOptionOn(ConfigOption.DrawStaticControls))
        {
            return;
        }

        EngineLight.DisableAll();
        if (Object.Instance != null)
        {
            Rgba color;
            Rgba wire;
            if (CustomColors)
            {
                color = MeshColor;
                wire = WireColor;
            }
            else
            {
                color = wire = InterfaceColors.LightBlue;
            }
            if (!Active)
            {
                wire = InterfaceColors.Gray;
            }
            if (NoColoring)
            {
                color = new Rgba(255, 255, 255, 255);
            }

            float radius = -1.0f;
            Object.Instance?.GetBoundingSphere(out radius, out _);
            float scale = 1.0f;
            if (ForceRadius != 0.0f)
            {
                scale = ForceRadius / radius;
            }

            IRenderCamera? view = WindowManager.Camera;
            Span<int> viewport = stackalloc int[4];
            Vector position = default;
            if (RenderToWindow)
            {
                OpenGl.GetViewport(viewport);
                position = Object.GetPosition();

                Vector screen = default;
                ViewPane pane = new();
                WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position - Size);
                pane.Left = FloatToInt(screen.X);
                pane.Bottom = FloatToInt(screen.Y);
                WindowManager.Camera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position + Size);
                pane.Right = FloatToInt(screen.X);
                pane.Top = FloatToInt(screen.Y);
                if (pane.Left < 0 || pane.Top < 0 || pane.Right < 0 || pane.Bottom < 0)
                {
                    pane.Left = pane.Top = pane.Right = pane.Bottom = 0;
                }
                pane.Left += 2;
                pane.Right -= 2;
                pane.Top += 2;
                pane.Bottom -= 2;
                if (pane.Top >= DisplayManager.ScreenHeight || pane.Bottom >= DisplayManager.ScreenHeight || pane.Left >= DisplayManager.ScreenWidth ||
                    pane.Right >= DisplayManager.ScreenWidth)
                {
                    return;
                }
                if (pane.Left < 0 || pane.Right < 0 || pane.Top < 0 || pane.Bottom < 0)
                {
                    return;
                }

                Object.SetPosition(s_renderToWindowPosition);
                Object.Instance?.UpdateJoints();
                Camera.SetPane(pane);
                Camera.SetClip(WindowManager.Camera.NearClip, WindowManager.Camera.FarClip);
                Camera.SetFovY(RenderToWindowFovY);
                OpenGl.SetViewportToCamera(Camera);
                OpenGl.PerspectiveCamera(Camera);
                view = Camera;
            }

            if (!NoMeshRender)
            {
                Object.SetColor(color);
                if (!ZEnable)
                {
                    OpenGl.Disable(GlCapability.DepthTest);
                    Object.Draw(view, false, scale);
                }
                else if (ZClear)
                {
                    OpenGl.Enable(GlCapability.DepthTest);
                    RenderHost.Pipeline.States.ZFunction = CompareFunction.Always;
                    RenderHost.Pipeline.States.ZWriteEnable = true;
                    Transform modifier = Transform.Identity;
                    modifier.Orientation.Scale(scale);
                    RenderHost.Renderer.RenderInstance(view, Object.Instance, 1.0f,
                        new RenderOptions { LocalScale = true }, modifier, null);
                }
                else
                {
                    OpenGl.Enable(GlCapability.DepthTest);
                    Object.Draw(view, true, scale);
                }
            }
            OpenGl.Disable(GlCapability.DepthTest);

            if (!NoWireRender)
            {
                if (ZEnable)
                {
                    Wireframe.Draw(view, Object.Instance, true, wire, false, scale);
                }
                else
                {
                    Wireframe.DrawHiddenLine(view, Object.Instance, true, wire, scale);
                }
            }

            if (RenderToWindow)
            {
                OpenGl.SetCamera(WindowManager.Camera);
                OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
                Object.SetPosition(position);
            }
            OpenGl.Disable(GlCapability.DepthTest);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        Matrix3 modelOrientation = orientation * GetHardpointOrientation();
        Transform.Orientation = modelOrientation;
        if (Object.Instance != null)
        {
            Object.Instance?.Orientation = modelOrientation;
            Object.Instance?.UpdateJoints();
        }
    }

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (mouseEvent.Key != KeyMap.KeyButton0)
        {
            return false;
        }

        NotifyParent(mouseEvent.Type == WindowEventType.DoubleClicked ? ControlNotification.StaticDoubleClicked : ControlNotification.StaticClicked, 0);
        return true;
    }

    public void SetRenderFlags(bool noMeshRender, bool noWireRender, bool zEnable, bool noColoring)
    {
        this.NoMeshRender = noMeshRender;
        this.NoWireRender = noWireRender;
        this.ZEnable = zEnable;
        this.NoColoring = noColoring;
    }

    public void SetInstance(EngineInstance? instance)
    {
        Object.Release();
        Object.Instance = instance;
        if (Object.Instance != null)
        {
            Transform instanceTransform = Transform.Identity;
            instanceTransform.Translation = Offset + Transform.Translation;
            Object.Instance.Transform = instanceTransform;
            Object.Instance?.UpdateJoints();
        }
    }

    public void SetColors(Rgba meshColor, Rgba wireColor)
    {
        CustomColors = true;
        this.MeshColor = meshColor;
        this.WireColor = wireColor;
    }

    public override void MoveTo(in Vector position)
    {
        Transform.Translation = GetHardpointPosition() + position;
        if (Object.Instance != null)
        {
            Vector modelPosition = Transform.Translation + Offset;
            Object.Instance?.Position = modelPosition;
            Object.Instance?.UpdateJoints();
        }
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.MoveTo(Transform.Translation);
        }
    }

    public override void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.TextId = ToolTip;
        tip.Id = (int)ToolTip;
        if (Object.Instance != null)
        {
            tip.Position = (Object.Instance?.Transform ?? Transform.Identity).Translation;
        }
        else
        {
            tip.Position = Offset + Transform.Translation;
        }
        tip.Offset = Size;
        tip.HasPosition = true;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    internal static readonly Vector s_renderToWindowPosition = new(0.0f, 0.0f, -87.0f);

    internal const float RenderToWindowFovY = 35.0f;
}
