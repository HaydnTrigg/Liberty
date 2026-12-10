
namespace Liberty.Client;
using static Liberty.Client.WireControls_cpp;

public partial class WireStaticControl
{
    public WireStaticControl()
    {
        mouseOver = false;
        highlight = false;
        down = false;
        white = false;
        selected = false;
        yellowDown = true;
        blinkOver = true;
        showDisabled = false;
        sound = 0;
        hasColor = false;
        flush = false;
        blink = false;
        blinkOff = false;
        blinkTime = 0.0f;
    }

    public void init(in Vector position, in Vector size, bool white, bool zEnable, int toolTip, int sides)
    {
        if (sides == 0)
        {
            sides = WIRE_ALL_SIDES;
        }
        this.sides = sides;
        offset = position;
        center.Translation = offset + transform.Translation;
        this.size = size;
        this.white = white;
        this.zEnable = zEnable;
        this.toolTip = toolTip;
    }

    public override void draw()
    {
        if (GetConfigOption((int)CONFIG_INTERFACE) == 0 || GetConfigOption((int)CONFIG_NEURONET) == 0)
        {
            return;
        }
        if (!visible)
        {
            return;
        }
        if (!showDisabled && !active)
        {
            return;
        }
        if (blink && blinkOff)
        {
            return;
        }

        draw_Own();

        bool wasSelected = selected;
        RGBA lineColor = new();
        if (!active)
        {
            down = false;
            selected = false;
            lineColor = new RGBA(128, 128, 128, 255);
        }
        else if (wasSelected || (yellowDown && down))
        {
            lineColor = new RGBA(255, 255, 0, 255);
        }
        else if (highlight || (mouseOver && blinkOver))
        {
            lineColor = BlinkColor();
        }
        else
        {
            lineColor = colorLightBlue;
        }
        if (white)
        {
            lineColor = new RGBA(255, 255, 255, 255);
        }
        if (hasColor)
        {
            lineColor = color;
        }

        Vector pos = get_position();
        center.Translation = pos;
        uint inner = PackColor(lineColor.a, lineColor.r, lineColor.g, lineColor.b);
        uint outer = PackColor(0, lineColor.r, lineColor.g, lineColor.b);

        Vector lowerLeft = new(-size.x, -size.y, -size.z);
        Vector lowerRight = new(size.x, -size.y, -size.z);
        Vector upperRight = new(size.x, size.y, -size.z);
        Vector upperLeft = new(-size.x, size.y, -size.z);
        if (has_side(WIRE_BOTTOM) != 0)
        {
            lines.add(lowerLeft + pos, lowerRight + pos, inner, outer, FRAME_LINE_WIDTH);
        }
        if (has_side(WIRE_RIGHT) != 0)
        {
            lines.add(lowerRight + pos, upperRight + pos, inner, outer, FRAME_LINE_WIDTH);
        }
        if (has_side(WIRE_TOP) != 0)
        {
            lines.add(upperRight + pos, upperLeft + pos, inner, outer, FRAME_LINE_WIDTH);
        }
        if (has_side(WIRE_LEFT) != 0)
        {
            lines.add(upperLeft + pos, lowerLeft + pos, inner, outer, FRAME_LINE_WIDTH);
        }

        selected = wasSelected;
        post_draw();
        if (flush)
        {
            WireControls_Flush();
            WireControls_Begin();
        }
    }

    public override void move_to(in Vector position)
    {
        this.position = position;
        hardpointFound = true;
        base.move_to(attached ? position + get_hardpoint_position() : position);
        center.Translation = attached ? offset + transform.Translation : transform.Translation;
    }

    public override void turn_to(in Matrix3 orientation)
    {
        hardpointFound = true;
        Matrix3 m = orientation * get_hardpoint_orientation();
        transform.Orientation = m;
        center.Orientation = m;
    }

    public override void update()
    {
        base.update();
        if (blink)
        {
            blinkTime = (float)(blinkTime + Timing_GetDelta());
            while (blinkTime > 1.0f)
            {
                blinkTime -= 1.0f;
                blinkOff = !blinkOff;
            }
        }
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        switch (message)
        {
            case WIN_SET_BLINK:
                blink = arg1 != 0;
                return 0;

            case WIN_SET_DRAW_DISABLED:
                showDisabled = arg1 != 0;
                return 0;

            case WIN_SET_COLOR:
                color = (RGBA)arg1.Ref!;
                hasColor = arg2 == 1;
                return 0;

            case WIN_SET_SELECTED:
                selected = arg1 != 0;
                return 0;

            case WIN_MOUSE_ENTER:
                highlight = true;
                return 0;

            case WIN_MOUSE_LEAVE:
                highlight = false;
                return 0;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public override void show_tool_tip()
    {
        using ToolTipInfo tip = new();
        tip.ids = (uint)(tip.id = toolTip);
        tip.command = tipCommand;
        tip.pos = center.Translation;
        tip.offset = size;
        tip.hasPos = true;
        ToolTip_Request(tip);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        base.setup(parent, param);
        if (this.parent != null)
        {
            this.parent.move_to(this.parent.transform.Translation);
        }
        return true;
    }
}

public partial class WireButtonControl
{
    public WireButtonControl()
    {
        pressed = false;
        enabled = true;
        command = 0;
    }

    protected override void Destruct()
    {
        if (pressed)
        {
            Win3D_ReleaseCapture(this);
        }
        base.Destruct();
    }

    public virtual void click()
    {
        if (command != 0)
        {
            KeyMap_SendEvent(command, false);
            return;
        }
        notify_parent(WIN_CLICKED, 0);
    }

    public void init(string? sound, in Vector position, in Vector size, bool white, bool zEnable, int toolTip, int command, int sides)
    {
        base.init(position, size, white, zEnable, toolTip, sides);
        this.command = command;
        if (sound != null && sound.Length != 0)
        {
            soundName = sound;
            this.sound = InterfaceSound_Find(soundName);
        }
    }

    public void notify_enter()
    {
        if (parent != null)
        {
            Win3D_ResetBlink();
            notify_parent(WIN_MOUSE_ENTER, 0);
        }
    }

    public void notify_leave()
    {
        notify_parent(WIN_MOUSE_LEAVE, 0);
    }

    public override void update()
    {
        base.update();
        if (!pressed)
        {
            return;
        }

        Vector dir = default;
        PixelDirection(ref dir);
        if (hit_test(dir))
        {
            if (!down)
            {
                down = true;
                notify_parent(WIN_DRAGGED_IN, 0);
                notify_enter();
            }
        }
        else if (down)
        {
            down = false;
            notify_parent(WIN_DRAGGED_OUT, 0);
            notify_leave();
        }
    }

    public override bool hit_test(in Vector mouse)
    {
        return hit_test_Own(mouse);
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        notify_enter();
        mouseOver = true;
        if (enabled)
        {
            InterfaceSound_PlayRollover();
        }
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        if (toolTip != 0)
        {
            ToolTip_Hide();
        }
        notify_leave();
        mouseOver = false;
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (!enabled)
        {
            return false;
        }

        if (parent != null && Win3D_HasCapture())
        {
            WinControl? modal = parent.as_control();
            if (modal != null && !modal.hasCapture)
            {
                return false;
            }
        }

        if (pressed)
        {
            if (@event!.key != KEY_BUTTON0 || @event.type != WINEVENT_RELEASED)
            {
                return false;
            }

            down = false;
            pressed = false;
            Win3D_ReleaseCapture(this);

            Vector dir = default;
            MouseDirection(ref dir);
            if (hit_test(dir))
            {
                if (sound != -1)
                {
                    InterfaceSound_PlayOrRestart(sound);
                }
                else
                {
                    Sound_PlayOnce(SoundArch_Find(new ID_String(soundName)), null,
                        ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>());
                }

                if (!doubleClick)
                {
                    click();
                }
                else if (parent != null)
                {
                    WinControl? control = parent.as_control();
                    if (control != null &&
                        control.handle_message(WIN_DOUBLE_CLICKED, MsgArg.Of(as_control()), 0) == 0)
                    {
                        control.handle_message(WIN_CLICKED, MsgArg.Of(as_control()), 0);
                    }
                }
            }
            else
            {
                notify_parent(WIN_RELEASED_OUTSIDE, 0);
                mouseOver = false;
            }
            return true;
        }

        if (@event!.key == KEY_BUTTON0 && (@event.type == WINEVENT_PRESSED || @event.type == WINEVENT_DOUBLE_CLICKED))
        {
            doubleClick = @event.type == WINEVENT_DOUBLE_CLICKED;
            notify_parent(WIN_PRESSED, 0);
            down = true;
            pressed = true;
            notify_enter();
            Win3D_SetCapture(this);
            return true;
        }
        return false;
    }

    public override int handle_message(uint message, MsgArg arg1, MsgArg arg2)
    {
        if (message == WIN_GET_COMMAND)
        {
            arg1.AsObject<global::System.Runtime.CompilerServices.StrongBox<int>>()!.Value = command;
            return 0;
        }
        return base.handle_message(message, arg1, arg2);
    }

    public override void show_tool_tip()
    {
        using ToolTipInfo tip = new();
        tip.ids = (uint)(tip.id = toolTip);
        tip.command = command;
        tip.pos = center.Translation;
        tip.offset = size;
        tip.hasPos = true;
        ToolTip_Request(tip);
    }
}

public partial class RichTextWireButtonControl
{
    public void init(string? sound, in Vector position, in Vector size, bool white, bool zEnable, int toolTip, uint infocard, int command, int sides)
    {
        base.init(sound, position, size, white, zEnable, toolTip, command, sides);

        string text = name;
        text += "Text";
        richText = (RichTextWin?)Win3D_CreateWindow(text, "RichTextWin", this, 0);
        if (richText == null)
        {
            return;
        }

        richText.set_position(new Vector(offset.X - this.size.x, offset.Y + this.size.y, offset.Z));
        richText.set_size(this.size.x * 2, this.size.y * 2);
        richText.set_auto_scroll_bar(false);
        richText.set_no_hit(true);
        richText.set_vertical_align(RICHTEXT_ALIGN_CENTER);
        if (infocard != 0)
        {
            RenderDisplayList list = new();
            list.nodes.push_back(new RDLNodePtr(new StyleNode(RICHTEXT_BUTTON_STYLE)));
            list.nodes.push_back(new RDLNodePtr(new JustifyNode(JUSTIFY_CENTER)));
            RichText_ReadInfocard(infocard, list);
            richText.append(list);
            list.Delete();
        }
    }
}

public static partial class Globals
{
    public static void WireControls_AddScreenLine(in Vector from, in Vector to, uint color, uint edgeColor, float width)
    {
        screenLines.add(from, to, color, edgeColor, width);
    }

    public static void WireControls_Startup()
    {
        lines.init();
        screenLines.init();
        screenLines.ortho = true;
    }

    public static void WireControls_Shutdown()
    {
        lines.release();
        screenLines.release();
    }

    public static void WireControls_Begin()
    {
        lines.begin();
        screenLines.begin();
    }

    public static void WireControls_Flush()
    {
        lines.flush();
        screenLines.flush();
    }

    public static void WireControls_ShareSides(global::System.ReadOnlySpan<WireStaticControl?> buttons, int count)
    {
        WireStaticControl? prev = null;
        for (int i = 0; i < count; i++)
        {
            WireStaticControl button = buttons[i]!;
            WireStaticControl? next = i + 1 != count ? buttons[i + 1] : null;

            bool lit = button.highlight || button.mouseOver;
            bool over = lit && !(next != null && next.selected) && !(prev != null && prev.selected);

            if (next != null && next.visible && next.active && !button.selected && !over)
            {
                if (lit)
                {
                    button.sides = WIRE_RIGHT | WIRE_LEFT;
                    if (prev == null || !prev.selected)
                    {
                        button.sides = WIRE_TOP | WIRE_RIGHT | WIRE_LEFT;
                    }
                    if (!next.selected)
                    {
                        button.sides |= WIRE_BOTTOM;
                    }
                }
                else if (prev != null && (prev.mouseOver || prev.highlight || prev.selected))
                {
                    button.sides = WIRE_RIGHT | WIRE_LEFT;
                }
                else
                {
                    button.sides = WIRE_TOP | WIRE_RIGHT | WIRE_LEFT;
                }
            }
            else
            {
                button.sides = WIRE_ALL_SIDES;
            }

            if (prev != null && prev.has_side(WIRE_BOTTOM) == 0 && button.has_side(WIRE_TOP) != 0 && !prev.hasColor &&
                button.hasColor)
            {
                prev.sides |= WIRE_BOTTOM;
                button.sides &= ~WIRE_TOP;
            }
            prev = button;
        }
    }
}

internal static partial class WireControls_cpp
{
    internal static WINFACTORY<WireStaticControl> wireStaticControlFactory;
    internal static WINFACTORY<WireButtonControl> wireButtonControlFactory;
    internal static WINFACTORY<RichTextWireButtonControl> richTextWireButtonControlFactory;
    internal const double HALF_PI = 1.57079632675;
    internal const float FRAME_LINE_WIDTH = 0.003f;

    public partial struct LineVertex
    {
        public Vector pos;
        public uint color;
    }

    public partial class LineBatch
    {
        public const int MAX_VERTICES = 0xC00;
        public const int MAX_INDICES = 0x1800;

        public void begin()
        {
            if (flushed)
            {
                flushed = false;
                numVertices = 0;
                numIndices = 0;
                vertex = 0;
                index = 0;
            }
        }

        public global::Liberty.Graphics.RenderPipeline? vertexBuffer;
        public global::Liberty.Graphics.RenderPipeline? indexBuffer;
        public global::Liberty.Graphics.RenderPipeline? draw;
        internal LineVertex[]? vertices;
        public ushort[]? indices;
        internal int vertex;
        public int index;
        public int numVertices = 0;
        public int numIndices = 0;
        public bool flushed = true;
        public bool ortho = false;
    }

    internal static LineBatch lines = new();
    internal static LineBatch screenLines = new();

    internal static uint PackColor(byte a, byte r, byte g, byte b)
    {
        return (uint)((((a << 8 | r) << 8 | g) << 8) | b);
    }

    public partial class LineBatch
    {
        private static readonly ushort[] add_quadIndices = new ushort[] { 0, 1, 2, 2, 3, 1, 4, 5, 6, 6, 7, 5 };

        public void add(in Vector from, in Vector to, uint color, uint edgeColor, float width)
        {
            if (numIndices + 12 >= MAX_INDICES || numVertices + 8 >= MAX_VERTICES)
            {
                WireControls_Flush();
                WireControls_Begin();
            }

            foreach (ushort i in add_quadIndices)
            {
                indices![index++] = (ushort)(numVertices + i);
            }
            numIndices += 12;
            numVertices += 8;

            float angle = (float)global::System.Math.Atan2(to.X - from.X, to.Y - from.Y);
            float s = (float)global::System.Math.Sin(angle + HALF_PI);
            float c = (float)global::System.Math.Cos(angle + HALF_PI);
            Vector side = new(s * width, c * width, 0.0f);

            vertices![vertex++] = new LineVertex { pos = from, color = color };
            vertices[vertex++] = new LineVertex { pos = new Vector(from.X + side.X, from.Y + side.Y, from.Z), color = edgeColor };
            vertices[vertex++] = new LineVertex { pos = to, color = color };
            vertices[vertex++] = new LineVertex { pos = new Vector(to.X + side.X, to.Y + side.Y, to.Z), color = edgeColor };
            vertices[vertex++] = new LineVertex { pos = from, color = color };
            vertices[vertex++] = new LineVertex { pos = new Vector(from.X - side.X, from.Y - side.Y, from.Z), color = edgeColor };
            vertices[vertex++] = new LineVertex { pos = to, color = color };
            vertices[vertex++] = new LineVertex { pos = new Vector(to.X - side.X, to.Y - side.Y, to.Z), color = edgeColor };
        }

        public void init()
        {
            vertices = new LineVertex[MAX_VERTICES];
            indices = new ushort[MAX_INDICES];
            numVertices = 0;
            numIndices = 0;
            if (vertexBuffer == null)
            {
                vertexBuffer = ClientDALib.Pipeline;
            }
            if (indexBuffer == null)
            {
                indexBuffer = ClientDALib.Pipeline;
            }
            if (draw == null)
            {
                draw = ClientDALib.Pipeline;
            }
        }

        public void release()
        {
            vertices = null;
            indices = null;
            if (vertexBuffer != null)
            {
                vertexBuffer = null;
            }
            if (indexBuffer != null)
            {
                indexBuffer = null;
            }
            if (draw != null)
            {
                draw = null;
            }
        }

        public void flush()
        {
            flushed = true;
            if (numVertices == 0)
            {
                return;
            }

            if (!ortho)
            {
                glCamera(interfaceCamera);
                glDisable(GL_LIGHTING);
                glDisable(GL_DEPTH_TEST);
                glDisable(GL_CULL_FACE);
                glDisable(GL_TEXTURE_2D);
                glEnable(GL_BLEND);
                glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            }
            else
            {
                glDisable(GL_LIGHTING);
                glDisable(GL_TEXTURE_2D);
                glDisable(GL_CULL_FACE);
                glDisable(GL_DEPTH_TEST);
                glDisable(GL_FOG);
                ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.CullMode,
                    global::Liberty.Graphics.D3D8Values.CullNone);
                glOrthoCamera(interfaceCamera);
                ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.Ambient, 0xFFFFFFFF);
                glEnable(GL_BLEND);
                glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
            }

            global::Liberty.Graphics.VertexBufferDescription desc = new();
            desc.Flags = global::Liberty.Graphics.VertexBufferDescription.ArrayOfStructures;
            desc.Positions = desc.Positions with { Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, 0) };
            desc.Positions = desc.Positions with { Size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>() };
            desc.Positions = desc.Positions with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            desc.Colors = desc.Colors with
            {
                Data = global::Liberty.Graphics.VertexItem.Bytes(vertices!, global::System.Runtime.CompilerServices.Unsafe.SizeOf<Vector>())
            };
            desc.Colors = desc.Colors with { Size = sizeof(uint) };
            desc.Colors = desc.Colors with { Stride = global::System.Runtime.CompilerServices.Unsafe.SizeOf<LineVertex>() };
            desc.Format = global::Liberty.Graphics.VertexFormat.Xyz | global::Liberty.Graphics.VertexFormat.Diffuse;
            desc.VertexCount = numVertices;

            set_render_states(ClientDALib.Pipeline, vertex_color_states);
            {
                using ScopedRenderState lighting = new(ClientDALib.Pipeline, global::Liberty.Graphics.RenderState.Lighting, 0u);
                set_texture_stage_states(ClientDALib.Pipeline, 0, disabled_stage_states);
                set_texture_stage_states(ClientDALib.Pipeline, 1, disabled_stage_states);

                uint firstVertex = 0;
                uint firstIndex = 0;
                if (vertexBuffer!.CopyVertices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstVertex, desc, 0,
                        (uint)numVertices) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    indexBuffer!.CopyIndices(global::Liberty.Graphics.RenderPipeline.SpecialId, ref firstIndex, indices,
                        (uint)numIndices) == global::Liberty.Graphics.GraphicsResult.Ok &&
                    vertexBuffer.SelectVertexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId) ==
                        global::Liberty.Graphics.GraphicsResult.Ok &&
                    indexBuffer.SelectIndexBuffer(global::Liberty.Graphics.RenderPipeline.SpecialId, firstVertex) ==
                        global::Liberty.Graphics.GraphicsResult.Ok)
                {
                    draw!.DrawSelected(global::Liberty.Graphics.D3D8Values.PrimitiveTriangleList, 0, (uint)numVertices, firstIndex,
                        (uint)numIndices);
                }

                set_render_states(ClientDALib.Pipeline, no_vertex_color_states);
            }
            if (ortho)
            {
                glCamera(interfaceCamera);
            }
        }
    }
}
