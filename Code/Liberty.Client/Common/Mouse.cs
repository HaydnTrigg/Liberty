using System;
using System.Collections.Generic;
using System.IO;
using Liberty.Client.Interface;
using Liberty.Client.Screens;
using Liberty.Files;
using Liberty.Graphics;
using Liberty.Platform;
using Liberty.Platform.Interop;

namespace Liberty.Client.Common;

public static class Mouse
{
    public static Point Position = new Point { X = 0, Y = 0 };
    public static int Wheel;
    public static bool LeftDown;
    public static bool RightDown;
    public static bool MiddleDown;

    public static bool IsArrowCursor() => s_currentCursor != null && string.Equals(s_currentCursor.Name, "Arrow", StringComparison.OrdinalIgnoreCase);

    public static void SetCursor(string? name, bool remember)
    {
        if (remember)
        {
            s_defaultCursorName = name ?? "";
        }

        if (!s_cursorsLoaded)
        {
            return;
        }

        if (s_currentCursor != null && string.Equals(s_currentCursor.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        Cursor? cursor = FindCursor(name);
        if (cursor == null && name != null && name.Length != 0 && !string.Equals(name, "DEFAULT", StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning($"missing cursor ({name})");
        }

        if (cursor != s_currentCursor)
        {
            s_currentCursor = cursor;
            if (cursor != null && cursor.FrameCount > 0)
            {
                cursor.ShownFrame = 0;
            }
        }
    }

    public static void LoadCursors()
    {
        s_cursorShapes.Load("mouse.ini");
        ReadCursors("mouse.ini");
        s_cursorsLoaded = true;
        SetCursor("DEFAULT", false);
    }

    public static void Shutdown()
    {
        s_currentCursor = null;
        s_cursors.Clear();
        s_cursorShapes.Unload();
        s_cursorsLoaded = false;
    }

    public static void HandleEvents()
    {
        global::Liberty.Platform.Input.MouseEvent input;
        while (global::Liberty.Platform.Input.Mouse.NextEvent(out input))
        {
            if (input.Moved)
            {
                MouseEvent @event = new MouseEvent();
                @event.Moved = true;
                HandleEvent(@event);
            }
            else
            {
                HandleEvent(new MouseEvent(input.Button, input.Pressed, input.DoubleClick));
            }
        }
    }

    public static void Update()
    {
        if (!s_cursorsLoaded)
        {
            return;
        }

        global::Liberty.Platform.Input.MouseState state = global::Liberty.Platform.Input.Mouse.Update();
        Position.X = state.X;
        Position.Y = state.Y;
        Wheel = state.Wheel;
        LeftDown = state.LeftDown;
        RightDown = state.RightDown;
        MiddleDown = state.MiddleDown;

        if (!IsEnabled)
        {
            return;
        }

        s_currentCursor?.Update(s_cursorShapes, (float)FrameTiming.TotalTime);

        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.DrawMouse))
        {
            return;
        }

        if (s_currentCursor is not { } cursor)
        {
            return;
        }

        if (cursor.Shape is not { } shape)
        {
            return;
        }

        OpenGl.OrthoScreen();
        using ScopedState<bool> depthEnableState = new(ref RenderHost.Pipeline.States.ZEnable, false);
        using ScopedState<CullMode> cullModeState = new(ref RenderHost.Pipeline.States.CullMode, CullMode.None);
        using ScopedState<bool> alphaTestState = new(ref RenderHost.Pipeline.States.AlphaTestEnable, false);
        OpenGl.BindTexture(shape.GetPipelineHandle(0));

        using ScopedTextureClamp clamp = new ScopedTextureClamp();

        OpenGl.Color4ubv(stackalloc byte[] { cursor.Red, cursor.Green, cursor.Blue, cursor.Alpha });

        BlendFactor sourceBlend = BlendFactor.One;
        BlendFactor destinationBlend = BlendFactor.Zero;
        switch (cursor.Blend)
        {
            case CursorBlend.Additive:
                sourceBlend = BlendFactor.One;
                destinationBlend = BlendFactor.One;
                break;

            case CursorBlend.InverseColor:
                sourceBlend = BlendFactor.One;
                destinationBlend = BlendFactor.InverseSourceColor;
                break;

            case CursorBlend.AlphaAdditive:
                sourceBlend = BlendFactor.SourceAlpha;
                destinationBlend = BlendFactor.One;
                break;

            case CursorBlend.Alpha:
                sourceBlend = BlendFactor.SourceAlpha;
                destinationBlend = BlendFactor.InverseSourceAlpha;
                break;

            case CursorBlend.AlphaInverseColor:
                sourceBlend = BlendFactor.SourceAlpha;
                destinationBlend = BlendFactor.InverseSourceColor;
                break;
        }

        using ScopedState<BlendFactor> sourceBlendState = new(ref RenderHost.Pipeline.States.SourceBlend, sourceBlend);
        using ScopedState<BlendFactor> destinationBlendState = new(ref RenderHost.Pipeline.States.DestinationBlend, destinationBlend);
        using ScopedState<bool> alphaBlendState = new(ref RenderHost.Pipeline.States.AlphaBlendEnable, cursor.Blend != CursorBlend.None);

        Span<float> corners = stackalloc float[8];
        if (cursor.GetCorners(corners, Position.X, Position.Y))
        {
            OpenGl.Begin(PrimitiveMode.Quads);
            OpenGl.TexCoord2f(shape.U0, shape.V0);
            OpenGl.Vertex3f(corners[0], corners[1], 0.0f);
            OpenGl.TexCoord2f(shape.U1, shape.V0);
            OpenGl.Vertex3f(corners[2], corners[3], 0.0f);
            OpenGl.TexCoord2f(shape.U1, shape.V1);
            OpenGl.Vertex3f(corners[4], corners[5], 0.0f);
            OpenGl.TexCoord2f(shape.U0, shape.V1);
            OpenGl.Vertex3f(corners[6], corners[7], 0.0f);
            OpenGl.End();
        }
    }

    public static void SetWindowActive(bool active, int width, int height, bool fullscreen) =>
        global::Liberty.Platform.Input.Mouse.SetArea(active, width, height, fullscreen);

    public static void CensusCursors(CensusWriter census)
    {
        census.Section("client.cursor");
        census.Flag("cursor.loaded", s_cursorsLoaded);
        ClientCensus.WriteShapeMap(census, "cursor.shape", s_cursorShapes);
        for (int cursorIndex = 0; cursorIndex < s_cursors.Count; cursorIndex++)
        {
            Cursor cursor = s_cursors[cursorIndex];
            using CensusScope scope = new CensusScope(census, $"cursor[{cursorIndex}]");
            census.Text("nickname", cursor.Name);
            census.Text("shape", cursor.ShapeName);
            census.Real("hotspot.x", cursor.HotspotX);
            census.Real("hotspot.y", cursor.HotspotY);
            census.Integer("color.r", cursor.Red);
            census.Integer("color.g", cursor.Green);
            census.Integer("color.b", cursor.Blue);
            census.Integer("color.a", cursor.Alpha);
            census.Integer("blend", (int)cursor.Blend);
            census.Real("scale", cursor.Scale);
            census.Real("angle", cursor.Angle);
            census.Real("spin", cursor.Spin);
            census.Text("anim", cursor.AnimationName);
            census.Integer("anim.frames", cursor.FrameCount);
            census.Real("anim.fps", cursor.FramesPerSecond);
        }
        using CensusScope countScope = new CensusScope(census, "cursor");
        census.Integer("count", s_cursors.Count);
    }

    internal const uint MaxCursors = 20;
    public static bool IsEnabled { get; internal set; } = true;

    public class MouseSpeedOption : PerformanceOptions.CallbackClass
    {
        public MouseSpeedOption() : base("mouse_speed") => NameTextId = (StringId)1501;

        public override void Apply(float value)
        {
            float speed = value;
            if (value < 0.0f)
            {
                speed = 0.0f;
            }
            else if (value > 1.0f)
            {
                speed = 1.0f;
            }

            global::Liberty.Platform.Input.Mouse.Speed = speed * 1.75f + 0.25f;
        }
    }

    public class Cursor
    {
        public void SetColor(int red, int green, int blue, int alpha)
        {
            Red = ClampComponent(red);
            Green = ClampComponent(green);
            Blue = ClampComponent(blue);
            Alpha = ClampComponent(alpha);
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

        public string Name = "";
        public Shape? Shape;
        public string ShapeName = "";
        public float HotspotX;
        public float HotspotY;
        public byte Red = 255;
        public byte Green = 255;
        public byte Blue = 255;
        public byte Alpha = 255;
        public CursorBlend Blend = CursorBlend.Additive;
        public float Scale = 1.0f;
        public float Angle;
        public float Spin;
        public uint FrameCount;
        public uint ShownFrame;
        public float FramesPerSecond;
        public string AnimationName = "";

        public bool GetCorners(Span<float> corners, int screenX, int screenY)
        {
            float screenScale = DisplayManager.ScreenWidth / 800.0f;
            if (Shape == null)
            {
                Log.Warning($"missing shape ({Name})");
                return false;
            }

            float width = (float)Shape.Width;
            float height = (float)Shape.Height;
            float sine = (float)Math.Sin(Angle) * Scale * screenScale;
            float cosine = (float)Math.Cos(Angle) * Scale * screenScale;
            float originX = screenX - cosine * HotspotX + sine * HotspotY;
            float originY = screenY - sine * HotspotX - cosine * HotspotY;

            corners[0] = originX;
            corners[1] = originY;
            corners[2] = originX + cosine * width;
            corners[3] = originY + sine * width;
            corners[4] = originX + cosine * width - sine * height;
            corners[5] = originY + sine * width + cosine * height;
            corners[6] = originX - sine * height;
            corners[7] = originY + cosine * height;
            return true;
        }

        public void Update(ShapeMap shapes, float time)
        {
            if (AnimationName.Length != 0 && (FrameCount > 1 || ShapeName.Length == 0))
            {
                if (FramesPerSecond != 0.0f && FrameCount != 0)
                {
                    ShownFrame = (uint)FloatToInt(time * FramesPerSecond) % FrameCount;
                }

                ShapeName = Liberty.Game.ResourceFormat.Format(AnimationName, ShownFrame);
                Shape = null;
            }

            if (Shape == null)
            {
                Shape = shapes.FindShape(ShapeName);
                if (Shape == null)
                {
                    Log.Warning($"missing cursor shape ({ShapeName})");
                }
            }

            if (Spin != 0.0f)
            {
                Angle = time * Spin;
            }
        }
    }

    public class MouseEvent : KeyMapState
    {
        public MouseEvent()
        {
        }

        private static readonly VirtualKey[] s_buttonKeys = new VirtualKey[] { KeyMap.KeyButton0, KeyMap.KeyButton1, KeyMap.KeyButton2, KeyMap.KeyButton3, KeyMap.KeyButton4, KeyMap.KeyButton5, KeyMap.KeyButton6, KeyMap.KeyButton7, KeyMap.KeyWheel };

        public MouseEvent(int button, bool pressed, bool doubleClick)
        {
            this.Button = button;

            if ((uint)button >= 9)
            {
                Key = VirtualKey.None;
            }
            else
            {
                Key = s_buttonKeys[button];
                Down = pressed;
                Repeat = false;
                DoubleClick = doubleClick;
            }
        }

        public bool Moved;
        public int Button;
    }

    internal static bool s_cursorsLoaded;
    internal static Cursor? s_currentCursor;
    internal static string s_defaultCursorName = "";
    internal static readonly List<Cursor> s_cursors = [];
    internal static readonly ShapeMap s_cursorShapes = new();

    internal static Cursor? FindCursor(string? name)
    {
        if (name == null)
        {
            return null;
        }

        string wantedName = name;
        if (string.Equals(name, "DEFAULT", StringComparison.OrdinalIgnoreCase))
        {
            wantedName = s_defaultCursorName;
        }

        foreach (Cursor cursor in s_cursors)
        {
            if (string.Equals(cursor.Name, wantedName, StringComparison.OrdinalIgnoreCase))
            {
                return cursor;
            }
        }

        return null;
    }

    internal static Cursor? AddCursor(string? name)
    {
        if (s_cursors.Count >= MaxCursors)
        {
            Log.Warning($"too many cursors, {name} skipped");
            return null;
        }

        Cursor cursor = new Cursor();
        cursor.Name = name ?? "";
        s_cursors.Add(cursor);
        return cursor;
    }

    internal static void ReadCursors(string file)
    {
        string path = DataFolder.Path(file);

        IniFileReader ini = new IniFileReader();
        if (!ini.Open(path))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Cursor"))
            {
                continue;
            }

            Cursor? cursor = null;
            while (ini.ReadValue())
            {
                if (ini.IsValue("nickname"))
                {
                    cursor = AddCursor(ini.GetValueString(0));
                    break;
                }
            }

            if (cursor == null)
            {
                continue;
            }

            while (ini.ReadValue())
            {
                if (ini.IsValue("shape"))
                {
                    cursor.ShapeName = ini.GetValueString(0) ?? "";
                }
                else if (ini.IsValue("hotspot"))
                {
                    cursor.HotspotX = (float)ini.GetValueNumber(0);
                    cursor.HotspotY = (float)ini.GetValueNumber(1);
                }
                else if (ini.IsValue("blend"))
                {
                    cursor.Blend = (CursorBlend)DoubleToInt(ini.GetValueNumber(0));
                }
                else if (ini.IsValue("color"))
                {
                    int red = DoubleToInt(ini.GetValueNumber(0));
                    int green = DoubleToInt(ini.GetValueNumber(1));
                    int blue = DoubleToInt(ini.GetValueNumber(2));
                    int alpha = DoubleToInt(ini.GetValueNumber(3));
                    if (alpha == 0)
                    {
                        alpha = 255;
                    }

                    cursor.SetColor(red, green, blue, alpha);
                }
                else if (ini.IsValue("anim"))
                {
                    cursor.AnimationName = ini.GetValueString(0) ?? "";
                    cursor.FrameCount = (uint)DoubleToInt(ini.GetValueNumber(1));
                    cursor.FramesPerSecond = (float)ini.GetValueNumber(2);
                }
                else if (ini.IsValue("angle"))
                {
                    cursor.Angle = (float)ini.GetValueNumber(0);
                }
                else if (ini.IsValue("spin"))
                {
                    cursor.Spin = (float)ini.GetValueNumber(0);
                }
                else if (ini.IsValue("scale"))
                {
                    cursor.Scale = (float)ini.GetValueNumber(0);
                }
            }
        }
    }

    internal static void HandleEvent(MouseEvent @event)
    {
        if (@event.Moved)
        {
            KeyMap.SendEvent(UserCommand.Move, false);
        }
        else if (@event.Key != VirtualKey.None && !KeyMap.MouseEvent(@event) && @event.Button == 0 && @event.Down)
        {
            NeuroNet.OnClick(WindowMessage.LeftButtonDown);
        }
    }
}
