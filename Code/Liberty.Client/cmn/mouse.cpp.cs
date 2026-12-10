
namespace Liberty.Client;
using static Liberty.Client.mouse_cpp;

public static partial class Globals
{
    public static bool Mouse_IsEnabled()
    {
        return mouseEnabled;
    }

    public static void Mouse_SetEnabled(bool enabled)
    {
        mouseEnabled = enabled;
    }

    public static bool Mouse_IsArrowCursor()
    {
        return currentCursor != null && CRuntime.StrICmp(currentCursor.name, "Arrow") == 0;
    }

    public static void Mouse_SetCursor(string? name, bool remember)
    {
        if (remember)
        {
            cursorName = name ?? "";
        }

        if (!cursorsLoaded)
        {
            return;
        }

        if (currentCursor != null && CRuntime.StrICmp(currentCursor.name, name) == 0)
        {
            return;
        }

        Cursor? cursor = FindCursor(name);
        if (cursor == null && name != null && name.Length != 0 && CRuntime.StrICmp(name, "DEFAULT") != 0)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: missing cursor (%s)\n", "Lancer/cmn/mouse.cpp", 411, name);
        }

        if (cursor != currentCursor)
        {
            currentCursor = cursor;
            if (cursor != null && cursor.frames > 0)
            {
                cursor.frame = 0;
            }
        }
    }

    public static void Mouse_LoadCursors()
    {
        cursorShapes.load("mouse.ini", DALib.Data);
        LoadCursors("mouse.ini", DALib.Data);
        cursorsLoaded = true;
        Mouse_SetCursor("DEFAULT", false);
    }

    public static void Mouse_Shutdown()
    {
        currentCursor = null;
        for (uint i = 0; i < cursorCount; i++)
        {
            cursors[i] = null;
        }

        cursorCount = 0;
        cursorShapes.unload();
        cursorsLoaded = false;
    }

    public static void Mouse_HandleEvents()
    {
        global::Liberty.Platform.Input.MouseEvent input;
        while (global::Liberty.Platform.Input.Mouse.NextEvent(out input))
        {
            if (input.Moved)
            {
                MouseEvent @event = new MouseEvent();
                @event.moved = true;
                HandleEvent(@event);
            }
            else
            {
                HandleEvent(new MouseEvent(input.Button, input.Pressed, input.DoubleClick));
            }
        }
    }

    public static void Mouse_Update()
    {
        if (!cursorsLoaded)
        {
            return;
        }

        global::Liberty.Platform.Input.MouseState state = global::Liberty.Platform.Input.Mouse.Update();
        MousePosition.X = state.X;
        MousePosition.Y = state.Y;
        mouseWheel = state.Wheel;
        mouseButtons = state.Buttons;

        if (!Mouse_IsEnabled())
        {
            return;
        }

        if (currentCursor != null)
        {
            currentCursor.update(cursorShapes, (float)Timing_GetTotalTime());
        }

        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_DRAW_MOUSE) == 0)
        {
            return;
        }

        Cursor? cursor = currentCursor;
        if (cursor == null)
        {
            return;
        }

        Shape? shape = cursor.shape;
        if (shape == null)
        {
            return;
        }

        glOrthoScreen();
        using ScopedRenderState zenable = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.ZEnable, 0);
        using ScopedRenderState cullmode = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.CullMode, global::Liberty.Graphics.D3D8Values.CullNone);
        using ScopedRenderState alphatest = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.AlphaTestEnable, 0);
        glBindTexture(shape.get_rp_handle(0));

        using GLTextureClamp clamp = new GLTextureClamp();

        glColor4ubv(stackalloc byte[] { cursor.red, cursor.green, cursor.blue, cursor.alpha });

        uint src = global::Liberty.Graphics.D3D8Values.BlendOne;
        uint dst = global::Liberty.Graphics.D3D8Values.BlendZero;
        switch (cursor.blend)
        {
            case 1:
                src = global::Liberty.Graphics.D3D8Values.BlendOne;
                dst = global::Liberty.Graphics.D3D8Values.BlendOne;
                break;

            case 2:
                src = global::Liberty.Graphics.D3D8Values.BlendOne;
                dst = global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor;
                break;

            case 3:
                src = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha;
                dst = global::Liberty.Graphics.D3D8Values.BlendOne;
                break;

            case 4:
                src = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha;
                dst = global::Liberty.Graphics.D3D8Values.BlendInverseSourceAlpha;
                break;

            case 5:
                src = global::Liberty.Graphics.D3D8Values.BlendSourceAlpha;
                dst = global::Liberty.Graphics.D3D8Values.BlendInverseSourceColor;
                break;
        }

        using ScopedRenderState srcblend = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.SourceBlend, src);
        using ScopedRenderState destblend = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.DestinationBlend, dst);
        using ScopedRenderState alphablend = new ScopedRenderState(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.AlphaBlendEnable, cursor.blend != 0 ? 1u : 0u);

        global::System.Span<float> corners = stackalloc float[8];
        if (cursor.get_corners(corners, MousePosition.X, MousePosition.Y))
        {
            glBegin(GL_QUADS);
            glTexCoord2f(shape.u0, shape.v0);
            glVertex3f(corners[0], corners[1], 0.0f);
            glTexCoord2f(shape.u1, shape.v0);
            glVertex3f(corners[2], corners[3], 0.0f);
            glTexCoord2f(shape.u1, shape.v1);
            glVertex3f(corners[4], corners[5], 0.0f);
            glTexCoord2f(shape.u0, shape.v1);
            glVertex3f(corners[6], corners[7], 0.0f);
            glEnd();
        }
    }

    public static void Mouse_SetWindowActive(bool active, int width, int height, bool fullscreen)
    {
        global::Liberty.Platform.Input.Mouse.SetArea(active, width, height, fullscreen);
    }

    public static void CensusCursors(CensusWriter census)
    {
        census.section("client.cursor");
        census.flag("cursor.loaded", cursorsLoaded);
        CensusShapeMap(census, "cursor.shape", cursorShapes);
        for (uint i = 0; i < cursorCount; i++)
        {
            Cursor cursor = cursors[i]!;
            using CensusScope scope = new CensusScope(census, "cursor[%u]", i);
            census.text("nickname", cursor.name);
            census.text("shape", cursor.shapeName);
            census.real("hotspot.x", cursor.hotspotX);
            census.real("hotspot.y", cursor.hotspotY);
            census.integer("color.r", cursor.red);
            census.integer("color.g", cursor.green);
            census.integer("color.b", cursor.blue);
            census.integer("color.a", cursor.alpha);
            census.integer("blend", cursor.blend);
            census.real("scale", cursor.scale);
            census.real("angle", cursor.angle);
            census.real("spin", cursor.spin);
            census.text("anim", cursor.animName);
            census.integer("anim.frames", cursor.frames);
            census.real("anim.fps", cursor.fps);
        }
        using CensusScope scope2 = new CensusScope(census, "cursor");
        census.integer("count", cursorCount);
    }
}

internal static partial class mouse_cpp
{
    internal const uint MAX_CURSORS = 20;
    internal static bool mouseEnabled = true;

    public partial class MouseSpeedOption : PerfOptions.CallbackClass
    {
        public MouseSpeedOption() : base("mouse_speed")
        {
            ids_name = 1501;
        }

        public override void apply(float v)
        {
            float speed = v;
            if (v < 0.0f)
            {
                speed = 0.0f;
            }
            else if (v > 1.0f)
            {
                speed = 1.0f;
            }

            global::Liberty.Platform.Input.Mouse.Speed = speed * 1.75f + 0.25f;
        }
    }

    internal static PerfOptions.Registrar mouseSpeedOption;

    public partial class Cursor
    {
        public void set_color(int r, int g, int b, int a)
        {
            red = ClampComponent(r);
            green = ClampComponent(g);
            blue = ClampComponent(b);
            alpha = ClampComponent(a);
        }

        public static byte ClampComponent(int value)
        {
            if (value < 0)
            {
                value = 0;
            }
            else if (value > 255)
            {
                value = 255;
            }

            return (byte)value;
        }

        public string name { get; set => field = Text.Fit(value, 31); } = "";
        public Shape? shape;
        public string shapeName { get; set => field = Text.Fit(value, 23); } = "";
        public float hotspotX = 0.0f;
        public float hotspotY = 0.0f;
        public byte red = 255;
        public byte green = 255;
        public byte blue = 255;
        public byte alpha = 255;
        public int blend = 1;
        public float scale = 1.0f;
        public float angle = 0.0f;
        public float spin = 0.0f;
        public uint frames = 0;
        public uint frame = 0;
        public float fps = 0.0f;
        public string animName { get; set => field = Text.Fit(value, 31); } = "";
    }

    public partial class MouseEvent : KeyMapState
    {
        public MouseEvent()
        {
            moved = false;
            button = 0;
        }

        private static int[] ctor_keys = new int[] { KEY_BUTTON0, KEY_BUTTON1, KEY_BUTTON2, KEY_BUTTON3, KEY_BUTTON4, KEY_BUTTON5, KEY_BUTTON6, KEY_BUTTON7, KEY_WHEEL };

        public MouseEvent(int button, bool pressed, bool doubleClick)
        {
            moved = false;
            this.button = button;

            if ((uint)button >= 9)
            {
                key = 0;
            }
            else
            {
                key = ctor_keys[button];
                down = pressed;
                repeat = false;
                dblclick = doubleClick;
            }
        }

        public bool moved;
        public int button;
    }

    internal static bool cursorsLoaded = false;
    internal static Cursor? currentCursor;
    internal static string cursorName { get; set => field = Text.Fit(value, 31); } = "";
    internal static uint cursorCount = 0;
    internal static Cursor?[] cursors = new Cursor?[20];
    internal static ShapeMap cursorShapes = new();

    internal static Cursor? FindCursor(string? name)
    {
        if (name == null)
        {
            return null;
        }

        string find = name;
        if (CRuntime.StrICmp(name, "DEFAULT") == 0)
        {
            find = cursorName;
        }

        for (uint i = 0; i < cursorCount; i++)
        {
            if (CRuntime.StrICmp(cursors[i]!.name, find) == 0)
            {
                return cursors[i];
            }
        }

        return null;
    }

    internal static Cursor? NewCursor(string? name)
    {
        if (cursorCount >= MAX_CURSORS)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: too many cursors, %s skipped\n", "Lancer/cmn/mouse.cpp", 256, name);
            return null;
        }

        Cursor cursor = new Cursor();
        cursor.name = name ?? "";
        cursors[cursorCount++] = cursor;
        return cursor;
    }

    internal static void LoadCursors(string? file, global::Liberty.Files.FileSystems.FileSystem? dir)
    {
        string path;
        if (dir != null)
        {
            string directory = Text.Fit(dir.GetFileName(), CRuntime.MAX_PATH - 1);
            path = CRuntime._makepath(null, directory, file, null);
        }
        else
        {
            path = Text.Fit(file, CRuntime.MAX_PATH - 1);
        }

        using INI_Reader ini = new INI_Reader();
        if (!ini.open(path, false))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Cursor"))
            {
                continue;
            }

            Cursor? cursor = null;
            while (ini.read_value())
            {
                if (ini.is_value("nickname"))
                {
                    cursor = NewCursor(ini.get_value_string(0));
                    break;
                }
            }

            if (cursor == null)
            {
                continue;
            }

            while (ini.read_value())
            {
                if (ini.is_value("shape"))
                {
                    cursor.shapeName = ini.get_value_string(0) ?? "";
                }
                else if (ini.is_value("hotspot"))
                {
                    cursor.hotspotX = (float)ini.value_num(0);
                    cursor.hotspotY = (float)ini.value_num(1);
                }
                else if (ini.is_value("blend"))
                {
                    cursor.blend = DoubleToInt(ini.value_num(0));
                }
                else if (ini.is_value("color"))
                {
                    int r = DoubleToInt(ini.value_num(0));
                    int g = DoubleToInt(ini.value_num(1));
                    int b = DoubleToInt(ini.value_num(2));
                    int a = DoubleToInt(ini.value_num(3));
                    if (a == 0)
                    {
                        a = 255;
                    }

                    cursor.set_color(r, g, b, a);
                }
                else if (ini.is_value("anim"))
                {
                    cursor.animName = ini.get_value_string(0) ?? "";
                    cursor.frames = (uint)DoubleToInt(ini.value_num(1));
                    cursor.fps = (float)ini.value_num(2);
                }
                else if (ini.is_value("angle"))
                {
                    cursor.angle = (float)ini.value_num(0);
                }
                else if (ini.is_value("spin"))
                {
                    cursor.spin = (float)ini.value_num(0);
                }
                else if (ini.is_value("scale"))
                {
                    cursor.scale = (float)ini.value_num(0);
                }
            }
        }
    }

    internal static void HandleEvent(MouseEvent @event)
    {
        if (@event.moved)
        {
            KeyMap_SendEvent(USER_MOVE, false);
        }
        else if (@event.key != 0 && !KeyMap_MouseEvent(@event) && @event.button == 0 && @event.down)
        {
            NeuroNet_OnClick(WM_LBUTTONDOWN, 0, 0);
        }
    }

    public partial class Cursor
    {
        public bool get_corners(global::System.Span<float> corners, int x, int y)
        {
            float s = screenWidth / 800.0f;
            if (shape == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: missing shape (%s)\n", "Lancer/cmn/mouse.cpp", 176, name);
                return false;
            }

            float w = (float)shape.width;
            float h = (float)shape.height;
            float sn = (float)global::System.Math.Sin(angle) * scale * s;
            float cs = (float)global::System.Math.Cos(angle) * scale * s;
            float x0 = x - cs * hotspotX + sn * hotspotY;
            float y0 = y - sn * hotspotX - cs * hotspotY;

            corners[0] = x0;
            corners[1] = y0;
            corners[2] = x0 + cs * w;
            corners[3] = y0 + sn * w;
            corners[4] = x0 + cs * w - sn * h;
            corners[5] = y0 + sn * w + cs * h;
            corners[6] = x0 - sn * h;
            corners[7] = y0 + cs * h;
            return true;
        }

        public void update(ShapeMap? shapes, float time)
        {
            if (animName.Length != 0 && (frames > 1 || shapeName.Length == 0))
            {
                if (fps != 0.0f && frames != 0)
                {
                    frame = (uint)FloatToInt(time * fps) % frames;
                }

                shapeName = Text.Fit(CFormat.Sprintf(animName, frame), 255);
                shape = null;
            }

            if (shape == null)
            {
                shape = shapes!.find_shape(shapeName);
                if (shape == null)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: missing cursor shape (%s)\n", "Lancer/cmn/mouse.cpp", 216, shapeName);
                }
            }

            if (spin != 0.0f)
            {
                angle = time * spin;
            }
        }
    }
}
