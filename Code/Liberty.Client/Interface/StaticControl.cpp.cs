
namespace Liberty.Client;
using static Liberty.Client.StaticControl_cpp;

public partial class StaticControl
{
    public StaticControl()
    {
        noMeshRender = false;
        noWireRender = false;
        noColoring = false;
        forceRadius = 0.0f;
        customColors = false;
        renderToWindow = false;
        zclear = false;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        INI_Reader? ini = param.AsObject<INI_Reader>();

        setup_Own(parent);

        if (ini != null)
        {
            while (ini.read_value())
            {
                if (ini.is_value("mesh"))
                {
                    set_model(ini.get_value_string(), null);
                }
                else if (ini.is_value("mouse_size"))
                {
                    size = ini.get_vector();
                }
                else if (ini.is_value("offset"))
                {
                    offset = ini.get_vector();
                    if (@object.instance != -1)
                    {
                        DALib.Engine.SetTransform(@object.instance, new Transform(offset + transform.Translation));
                        DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                    }
                }
                else if (ini.is_value("hardpoint"))
                {
                    hardpoint = ini.get_value_string()!;
                    hardpointTransform = Transform.Identity;
                    if (parent != null)
                    {
                        WinControl? control = parent.as_control();
                        if (control != null)
                        {
                            hardpointFound = control.get_hardpoint_transform(ini.get_value_string(), ref hardpointTransform);
                        }
                    }
                }
                else if (ini.is_value("no_z_enable"))
                {
                    zEnable = ini.value_num(0) != 0;
                }
                else if (ini.is_value("zclear"))
                {
                    zclear = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_mesh_render"))
                {
                    noMeshRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_wire_render"))
                {
                    noWireRender = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_coloring"))
                {
                    noColoring = ini.value_num(0) != 0;
                }
                else if (ini.is_value("render_to_window"))
                {
                    renderToWindow = ini.value_num(0) != 0;
                }
                else if (ini.is_value("no_clear_render"))
                {
                }
                else if (ini.is_value("force_radius"))
                {
                    forceRadius = (float)ini.value_num(0);
                }
                else if (ini.is_value("rotation_speed") || ini.is_value("enable_rotation") ||
                    ini.is_value("starting_yaw_pitch_roll"))
                {
                }
            }
        }

        if (this.parent != null)
        {
            this.parent.move_to(this.parent.transform.Translation);
        }
        return true;
    }

    public void init(string? model, in Vector position, string? hardpoint, in Vector size, bool zEnable, bool zclear, bool noMeshRender, bool noWireRender, bool noColoring, bool renderToWindow, int forceRadius)
    {
        if (model != null)
        {
            set_model(model, null);
        }
        this.size = size;
        offset = position;
        if (@object.instance != -1)
        {
            DALib.Engine.SetTransform(@object.instance, new Transform(offset + transform.Translation));
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }

        if (hardpoint != null)
        {
            this.hardpoint = hardpoint;
            hardpointTransform = Transform.Identity;
            if (parent != null)
            {
                WinControl? control = parent.as_control();
                if (control != null)
                {
                    hardpointFound = control.get_hardpoint_transform(hardpoint, ref hardpointTransform);
                }
            }
        }

        this.zEnable = zEnable;
        this.zclear = zclear;
        this.noMeshRender = noMeshRender;
        this.noWireRender = noWireRender;
        this.noColoring = noColoring;
        this.renderToWindow = renderToWindow;
        this.forceRadius = (float)forceRadius;
    }

    public override void draw()
    {
        draw_Own();
        if (GetConfigOption((int)CONFIG_NEURONET) == 0 || GetConfigOption((int)CONFIG_INTERFACE) == 0 ||
            GetConfigOption((int)CONFIG_DRAW_STATIC_CONTROLS) == 0)
        {
            return;
        }

        EngineLight.disable_all();
        if (@object.instance != -1)
        {
            RGBA color;
            RGBA wire;
            if (customColors)
            {
                color = meshColor;
                wire = wireColor;
            }
            else
            {
                color = wire = colorLightBlue;
            }
            if (!active)
            {
                wire = colorGrey;
            }
            if (noColoring)
            {
                color = new RGBA(255, 255, 255, 255);
            }

            DALib.Engine.GetInstanceBoundingSphere(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None,
                out float radius, out _);
            float scale = 1.0f;
            if (forceRadius != 0.0f)
            {
                scale = forceRadius / radius;
            }

            global::Liberty.Engine.Cameras.IRenderCamera? view = interfaceCamera;
            global::System.Span<int> viewport = stackalloc int[4];
            Vector position = default;
            if (renderToWindow)
            {
                glGetIntegerv(GL_VIEWPORT, viewport);
                position = @object.get_position();

                Vector screen = default;
                global::Liberty.Engine.Cameras.ViewPane pane = new();
                interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position - size);
                pane.X0 = FloatToInt(screen.X);
                pane.Y1 = FloatToInt(screen.Y);
                interfaceCamera.PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, position + size);
                pane.X1 = FloatToInt(screen.X);
                pane.Y0 = FloatToInt(screen.Y);
                if (pane.X0 < 0 || pane.Y0 < 0 || pane.X1 < 0 || pane.Y1 < 0)
                {
                    pane.X0 = pane.Y0 = pane.X1 = pane.Y1 = 0;
                }
                pane.X0 += 2;
                pane.X1 -= 2;
                pane.Y0 += 2;
                pane.Y1 -= 2;
                if (pane.Y0 >= screenHeight || pane.Y1 >= screenHeight || pane.X0 >= screenWidth ||
                    pane.X1 >= screenWidth)
                {
                    return;
                }
                if (pane.X0 < 0 || pane.X1 < 0 || pane.Y0 < 0 || pane.Y1 < 0)
                {
                    return;
                }

                @object.set_position(RENDER_TO_WINDOW_POSITION);
                DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                camera.set_pane(pane);
                camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
                camera.set_fovy(RENDER_TO_WINDOW_FOVY);
                glViewportCamera(camera);
                glPerspectiveCamera(camera);
                view = camera;
            }

            if (!noMeshRender)
            {
                @object.set_color(color);
                if (!zEnable)
                {
                    glDisable(GL_DEPTH_TEST);
                    @object.draw(view, false, scale, 0);
                }
                else if (zclear)
                {
                    glEnable(GL_DEPTH_TEST);
                    ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction,
                        global::Liberty.Graphics.D3D8Values.CompareAlways);
                    ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZWriteEnable, 1u);
                    Transform modifier = Transform.Identity;
                    modifier.Orientation.Scale(scale);
                    ClientDALib.Renderer!.RenderInstance(view!, @object.instance, 1.0f,
                        global::Liberty.Rendering.Meshes.RenderFlags.TranslateFirst |
                        global::Liberty.Rendering.Meshes.RenderFlags.TransformLocal, modifier, null);
                }
                else
                {
                    glEnable(GL_DEPTH_TEST);
                    @object.draw(view, true, scale, 0);
                }
            }
            glDisable(GL_DEPTH_TEST);

            if (!noWireRender)
            {
                if (zEnable)
                {
                    Wireframe_Draw(view, @object.instance, true, wire, false, scale, 0);
                }
                else
                {
                    Wireframe_DrawHiddenLine(view, @object.instance, true, wire, scale, 0);
                }
            }

            if (renderToWindow)
            {
                glCamera(interfaceCamera);
                glViewport(viewport[0], viewport[1], viewport[2], viewport[3]);
                @object.set_position(position);
            }
            glDisable(GL_DEPTH_TEST);
        }
    }

    public override void turn_to(in Matrix3 orientation)
    {
        Matrix3 m = orientation * get_hardpoint_orientation();
        transform.Orientation = m;
        if (@object.instance != -1)
        {
            DALib.Engine.SetOrientation(@object.instance, m);
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.key != KEY_BUTTON0)
        {
            return false;
        }

        notify_parent((uint)(@event.type == WINEVENT_DOUBLE_CLICKED ? STATIC_DOUBLE_CLICKED : STATIC_CLICKED), 0);
        return true;
    }

    public override int handle_message(uint message, MsgArg wParam, MsgArg lParam)
    {
        switch (message)
        {
            case WIN_SET_RENDER_FLAGS:
                noMeshRender = (ushort)wParam.Value != 0;
                noWireRender = (ushort)(wParam.Value >> 16) != 0;
                zEnable = (ushort)lParam.Value != 0;
                noColoring = (ushort)(lParam.Value >> 16) != 0;
                return 0;

            case WIN_SET_SELECTED:
                return 0;

            case STATIC_SET_INSTANCE:
            {
                @object.release();
                @object.instance = wParam.AsInt();
                if (@object.instance != -1)
                {
                    Transform t = Transform.Identity;
                    t.Translation = offset + transform.Translation;
                    DALib.Engine.SetTransform(@object.instance, t);
                    DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
                }
                return 0;
            }

            case STATIC_SET_COLORS:
                customColors = true;
                meshColor = (RGBA)wParam.Ref!;
                wireColor = (RGBA)lParam.Ref!;
                return 0;
        }
        return base.handle_message(message, wParam, lParam);
    }

    public override void move_to(in Vector position)
    {
        transform.Translation = get_hardpoint_position() + position;
        if (@object.instance != -1)
        {
            Vector at = transform.Translation + offset;
            DALib.Engine.SetPosition(@object.instance, at);
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
        for (Win3D? window = child; window != null; window = window.next)
        {
            window.move_to(transform.Translation);
        }
    }

    public override void show_tool_tip()
    {
        using ToolTipInfo tip = new();
        tip.ids = (uint)(tip.id = toolTip);
        if (@object.instance != -1)
        {
            tip.pos = DALib.Engine.GetTransform(@object.instance).Translation;
        }
        else
        {
            tip.pos = offset + transform.Translation;
        }
        tip.offset = size;
        tip.hasPos = true;
        ToolTip_Request(tip);
    }
}

internal static partial class StaticControl_cpp
{
    internal static readonly Vector RENDER_TO_WINDOW_POSITION = new(0.0f, 0.0f, -87.0f);
    internal const float RENDER_TO_WINDOW_FOVY = 35.0f;
}
