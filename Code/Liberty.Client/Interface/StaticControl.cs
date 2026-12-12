using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class StaticControl : WindowControl
{
    public bool NoMeshRender;

    public bool NoWireRender;

    public bool NoColoring;

    public bool CustomColors;

    public bool RenderToWindow;

    public bool ZClear;

    public EngineCamera Camera = new();

    public Rgba MeshColor = new();

    public Rgba WireColor = new();

    public float ForceRadius;

    public StaticControl()
    {
        NoMeshRender = false;
        NoWireRender = false;
        NoColoring = false;
        ForceRadius = 0.0f;
        CustomColors = false;
        RenderToWindow = false;
        ZClear = false;
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        IniFileReader? ini = (IniFileReader?)argument;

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
                    if (Object.Instance != -1)
                    {
                        EngineHost.Engine.SetTransform(Object.Instance, new Transform(Offset + Transform.Translation));
                        EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                    }
                }
                else if (ini.IsValue("hardpoint"))
                {
                    Hardpoint = ini.GetValueString()!;
                    HardpointTransform = Transform.Identity;
                    if (parent != null)
                    {
                        WindowControl? control = parent.AsControl();
                        if (control != null)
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
        if (Object.Instance != -1)
        {
            EngineHost.Engine.SetTransform(Object.Instance, new Transform(Offset + Transform.Translation));
            EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }

        if (hardpoint != null)
        {
            this.Hardpoint = hardpoint;
            HardpointTransform = Transform.Identity;
            if (Parent != null)
            {
                WindowControl? control = Parent.AsControl();
                if (control != null)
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
        if (Object.Instance != -1)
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

            EngineHost.Engine.GetInstanceBoundingSphere(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None,
                out float radius, out _);
            float scale = 1.0f;
            if (ForceRadius != 0.0f)
            {
                scale = ForceRadius / radius;
            }

            global::Liberty.Engine.Cameras.IRenderCamera? view = WindowManager.Camera;
            global::System.Span<int> viewport = stackalloc int[4];
            Vector position = default;
            if (RenderToWindow)
            {
                OpenGl.GetIntegerv(OpenGl.Viewport, viewport);
                position = Object.GetPosition();

                Vector screen = default;
                global::Liberty.Engine.Cameras.ViewPane pane = new();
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
                EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
                    OpenGl.Disable(OpenGl.DepthTest);
                    Object.Draw(view, false, scale, 0);
                }
                else if (ZClear)
                {
                    OpenGl.Enable(OpenGl.DepthTest);
                    RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction,
                        global::Liberty.Graphics.D3D8Values.CompareAlways);
                    RenderHost.Pipeline.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
                    Transform modifier = Transform.Identity;
                    modifier.Orientation.Scale(scale);
                    RenderHost.Renderer.RenderInstance(view!, Object.Instance, 1.0f,
                        global::Liberty.Rendering.Meshes.RenderFlags.LocalScale, modifier, null);
                }
                else
                {
                    OpenGl.Enable(OpenGl.DepthTest);
                    Object.Draw(view, true, scale, 0);
                }
            }
            OpenGl.Disable(OpenGl.DepthTest);

            if (!NoWireRender)
            {
                if (ZEnable)
                {
                    Wireframe.Draw(view, Object.Instance, true, wire, false, scale, 0);
                }
                else
                {
                    Wireframe.DrawHiddenLine(view, Object.Instance, true, wire, scale, 0);
                }
            }

            if (RenderToWindow)
            {
                OpenGl.SetCamera(WindowManager.Camera);
                OpenGl.SetViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
                Object.SetPosition(position);
            }
            OpenGl.Disable(OpenGl.DepthTest);
        }
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        Matrix3 modelOrientation = orientation * GetHardpointOrientation();
        Transform.Orientation = modelOrientation;
        if (Object.Instance != -1)
        {
            EngineHost.Engine.SetOrientation(Object.Instance, modelOrientation);
            EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (mouseEvent!.Key != KeyMap.KeyButton0)
        {
            return false;
        }

        NotifyParent((uint)(mouseEvent.Type == WindowEvent.DoubleClicked ? ControlNotification.StaticDoubleClicked : ControlNotification.StaticClicked), 0);
        return true;
    }

    public void SetRenderFlags(bool noMeshRender, bool noWireRender, bool zEnable, bool noColoring)
    {
        this.NoMeshRender = noMeshRender;
        this.NoWireRender = noWireRender;
        this.ZEnable = zEnable;
        this.NoColoring = noColoring;
    }

    public void SetInstance(int instance)
    {
        Object.Release();
        Object.Instance = instance;
        if (Object.Instance != -1)
        {
            Transform instanceTransform = Transform.Identity;
            instanceTransform.Translation = Offset + Transform.Translation;
            EngineHost.Engine.SetTransform(Object.Instance, instanceTransform);
            EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
        if (Object.Instance != -1)
        {
            Vector modelPosition = Transform.Translation + Offset;
            EngineHost.Engine.SetPosition(Object.Instance, modelPosition);
            EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        for (Window3D? window = Child; window != null; window = window.Next)
        {
            window.MoveTo(Transform.Translation);
        }
    }

    public override void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.TextId = (uint)(tip.Id = ToolTip);
        if (Object.Instance != -1)
        {
            tip.Position = EngineHost.Engine.GetTransform(Object.Instance).Translation;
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
