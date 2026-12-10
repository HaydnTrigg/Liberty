
namespace Liberty.Client;
using static Liberty.Client.UIWin_cpp;

public partial class UIStaticText
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.TextParams? init = param.AsObject<UIPage.TextParams>();

        base.setup(parent, param);
        active = false;
        background = false;
        set_text("StaticText");
        if (init != null)
        {
            width = boxWidth = init.width;
            height = boxHeight = init.height;
            set_text(init.text);
            backColor.set_rgba(0, 0, 0, 255);
        }
        return true;
    }

    public override void place(in Transform t)
    {
        base.place(t);

        Matrix3 orientation = t.Orientation;
        width = ProjectedWidth(orientation, boxWidth, t.Translation.Z);
        height = ProjectedHeight(orientation, boxHeight, t.Translation.Z);
    }

    public override void draw()
    {
        DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
        base.draw();
    }
}

public partial class UITextMsgButton
{
    public override void turn_to(in Matrix3 orientation)
    {
        base.turn_to(orientation);
        if (@object.is_valid())
        {
            Matrix3 identity = Matrix3.Identity;
            DALib.Engine.SetOrientation(@object.instance, identity);
            DALib.Engine.UpdateInstance(@object.instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void move_to(in Vector position)
    {
        Vector center = transform.Orientation * new Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f) + position;
        float scale = -1.0f / position.Z;
        offset.X = center.X * scale - position.X;
        offset.Y = center.Y * scale - position.Y;
        offset.Z = -1.0f - position.Z;
        base.move_to(position);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.TextMsgButtonParams? init = param.AsObject<UIPage.TextMsgButtonParams>();

        bool result = base.setup(parent, 0);
        enabled = true;
        attributes.CopyFrom(normalAttributes);
        if (init != null)
        {
            width = boxWidth = init.width;
            height = boxHeight = init.height;
            if (init.ids != 0)
            {
                RichText_ReadInfocard(init.ids, text);
            }
            else
            {
                text.nodes.push_back(new RDLNodePtr(new TextNode(init.text!, -1)));
            }
            message = init.message;
        }
        set_vertical_align(RICHTEXT_ALIGN_CENTER);

        string? model = init != null ? init.model : null;
        if (model != null && string.CompareOrdinal(model, "<none>") != 0)
        {
            if (string.CompareOrdinal(model, "<default>") == 0)
            {
                set_model(DEFAULT_BUTTON_MODEL, null);
            }
            else
            {
                set_model(model, null);
            }
            unknown2D2 = true;
        }
        rebuild();
        return result;
    }

    public void rebuild()
    {
        clear();
        append(new JustifyNode(JUSTIFY_CENTER));
        append(new RDLRefNode(prefix));
        append(new StyleNode(RICHTEXT_BUTTON_STYLE));
        append(new TRANode(attributes, 0xFFFFFF00, 0));
        append(new RDLRefNode(text));
    }

    public override void on_mouse_enter(in Vector mouse)
    {
        if (enabled)
        {
            InterfaceSound_PlayRollover();
        }
    }

    public override void draw()
    {
        bool mouseOver = Win3D_GetMouseOver() == this;
        RGBA blink = BlinkColor(colorYellow);
        if (enabled)
        {
            if (mouseOver)
            {
                if (attributes.r != blink.r || attributes.g != blink.g || attributes.b != blink.b)
                {
                    attributes.r = blink.r;
                    attributes.g = blink.g;
                    attributes.b = blink.b;
                    rebuild();
                }
            }
            else if (attributes.color != normalAttributes.color)
            {
                attributes.CopyFrom(normalAttributes);
                rebuild();
            }
        }
        else if (attributes.color != disabledAttributes.color)
        {
            attributes.CopyFrom(disabledAttributes);
            rebuild();
        }

        DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
        base.draw();
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.type == WINEVENT_PRESSED && @event.key == KEY_BUTTON0 && enabled)
        {
            if (parent != null)
            {
                parent.handle_command(TEXTMSGBUTTON_CLICKED, message, 0);
            }
            return true;
        }
        return false;
    }
}

public partial class UITextEdit
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.TextParams? init = param.AsObject<UIPage.TextParams>();

        bool result = base.setup(parent, 0);
        reset_text("TextEdit");
        if (init != null)
        {
            width = boxWidth = init.width;
            height = boxHeight = init.height;
            reset_text(init.text);
        }
        set_pass_cancel(false);
        return result;
    }
}

public partial class UIListBox
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.SizeParams? init = param.AsObject<UIPage.SizeParams>();

        reset();
        setup_Own(parent, param);
        if (init != null)
        {
            width = boxWidth = init.width;
            height = boxHeight = init.height;
        }
        return true;
    }

    public override void place(in Transform t)
    {
        base.place(t);

        Matrix3 orientation = transform.Orientation;
        width = ProjectedWidth(orientation, boxWidth, t.Translation.Z);
        height = ProjectedHeight(orientation, boxHeight, t.Translation.Z);
    }

    public override void draw()
    {
        DrawBox(transform, 0.0f, 0.0f, boxWidth, boxHeight);
        base.draw();
    }
}

public partial class UIWinObject
{
    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.WinObjectParams? init = param.AsObject<UIPage.WinObjectParams>();
        if (init == null)
        {
            return false;
        }

        boxWidth = init.width;
        boxHeight = init.height;
        distance = init.distance;

        if (!@object.load(init.file, null, false))
        {
            return false;
        }
        return base.setup(parent, param);
    }

    public override void place(in Transform t)
    {
        @base = t;

        Vector position = t.Translation;
        Vector center = t.Orientation * new Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f) + position;
        float scale = distance / position.Z;
        position.Z = distance;
        position.X = center.X * scale;
        position.Y = center.Y * scale;

        origin = t * new Vector(0.0f, 0.0f, 0.0f);
        extent = t * new Vector(boxWidth, -boxHeight, 0.0f);

        Transform placed = Transform.Identity;
        placed.Translation = position;
        base.place(placed);
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);
        @object.update();
    }

    public override void draw()
    {
        Transform plane = Transform.Identity;
        plane.Translation.Z = origin.Z;
        DrawBox(plane, origin.X, origin.Y, extent.X - origin.X, origin.Y - extent.Y);
        base.draw();
    }
}

public partial class UIWinDeform
{
    public UIWinDeform()
    {
        boxWidth = boxHeight = 0.0f;
        distance = -5.0f;
        floorHeight = -1.0f;
        camera.set_viewport(interfaceCamera.pane);
        camera.set_clip(interfaceCamera.znear, interfaceCamera.zfar);
        camera.set_fovx(interfaceCamera.fovx);
    }

    protected override void Destruct()
    {
        release_character();
        character.Delete();
        base.Destruct();
    }

    public void set_costume(string? name)
    {
        release_character();

        CostumeDescriptions? costumes = GetCostumeDescriptions();
        if (costumes == null)
        {
            return;
        }

        uint id = costumes.find_costume_id(name);
        if (id == 0)
        {
            return;
        }

        Costume parts = new();
        costumes.get_costume((int)id, ref parts);
        if (!character.create(parts))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/Interface/UIWin.cpp", 384,
                CFormat.Sprintf("Failed to create costume \"%s\".\n", name));
            return;
        }
        if (character.is_valid())
        {
            place_character();
        }
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.SizeParams? init = param.AsObject<UIPage.SizeParams>();

        base.setup(parent, param);
        if (init != null)
        {
            boxWidth = init.width;
            boxHeight = init.height;
        }
        return true;
    }

    public override void place(in Transform t)
    {
        Transform placed = t;
        placed.Translation = t.Translation + t.Orientation * new Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f);
        base.place(placed);

        Vector corner1 = transform * new Vector(boxWidth * -0.5f, boxHeight * 0.5f, 0.0f);
        Vector corner2 = transform * new Vector(boxWidth * 0.5f, boxHeight * -0.5f, 0.0f);

        Vector screen1 = default;
        Vector screen2 = default;
        interfaceCamera.PointToScreen(ref screen1.X, ref screen1.Y, ref screen1.Z, corner1);
        interfaceCamera.PointToScreen(ref screen2.X, ref screen2.Y, ref screen2.Z, corner2);

        global::Liberty.Engine.Cameras.ViewPane pane = new();
        pane.X0 = FloatToInt(screen1.X);
        pane.Y0 = FloatToInt(screen1.Y);
        pane.X1 = FloatToInt(screen2.X);
        pane.Y1 = FloatToInt(screen2.Y);
        camera.set_pane(pane, true);
    }

    public override void move_to(in Vector position)
    {
        transform.Translation = position;
        if (character.is_valid())
        {
            place_character();
            character.advance(0.0f);
        }
    }

    public override void update()
    {
        base.update();

        if (character.is_valid())
        {
            character.advance((float)Timing_GetDelta());
        }
    }

    public override void draw()
    {
        DrawCenteredBox(transform, boxWidth, boxHeight);

        if (character.is_valid())
        {
            global::System.Span<int> meshes = stackalloc int[4];
            glCamera(camera);
            glViewportCamera(camera, "Lancer/Interface/UIWin.cpp", 456);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.CullMode,
                global::Liberty.Graphics.D3D8Values.CullClockwise);
            ClientDALib.Pipeline!.SetRenderState(global::Liberty.Graphics.RenderState.ZFunction,
                global::Liberty.Graphics.D3D8Values.CompareLessEqual);
            character.deformable?.Deform(meshes, 0.0f);
            global::Liberty.Engine.Cameras.Visibility vis = character.deformable != null ?
                character.deformable.Render(camera, null, 0) : global::Liberty.Engine.Cameras.Visibility.Unknown;
            glCamera(interfaceCamera);
            glViewportCamera(interfaceCamera, "Lancer/Interface/UIWin.cpp", 463);
        }
        base.draw();
    }
}

public partial class UIRichTextWin
{
    public UIRichTextWin()
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.SizeParams? init = param.AsObject<UIPage.SizeParams>();

        bool result = base.setup(parent, 0);
        if (result && init != null)
        {
            width = init.width;
            height = init.height;
        }
        return result;
    }
}

public partial class UIShipViewControl
{
    public UIShipViewControl()
    {
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        UIPage.SizeParams? init = param.AsObject<UIPage.SizeParams>();

        bool result = base.setup(parent, 0);
        if (result)
        {
            if (init != null)
            {
                half = new Vector(init.width * 0.5f, init.height * -0.5f, 0.0f);
            }
            set_rot_speed(new Vector(0.0f, 0.0f, 30.0f));
            set_ypr(new Vector(0.0f, 270.0f, 0.0f));
            set_hardpoint_pos(new Vector(0.0f, 0.0f, 0.0f));
            set_show_rect(false);
            set_show_wireframe(true);
            set_rect_color(shipViewRectColor);
            set_wire_color(shipViewWireColor);
        }
        return result;
    }

    public override void place(in Transform t)
    {
        Transform placed = t;
        Vector toMiddle = t.Orientation * half;
        placed.Translation = t.Translation + toMiddle;
        base.place(placed);
        set_view_size(toMiddle);
    }
}

internal static partial class UIWin_cpp
{
    internal static WINFACTORY<UIStaticText> staticTextFactory;
    internal static WINFACTORY<UITextMsgButton> textMsgButtonFactory;
    internal static WINFACTORY<UITextEdit> textEditFactory;
    internal static WINFACTORY<UIListBox> listBoxFactory;
    internal static WINFACTORY<UIWinObject> winObjectFactory;
    internal static WINFACTORY<UIWinDeform> winDeformFactory;
    internal static WINFACTORY<UIRichTextWin> richTextWinFactory;
    internal static WINFACTORY<UIShipViewControl> shipViewControlFactory;
    internal static readonly bool showBoxes = false;
    internal const string DEFAULT_BUTTON_MODEL = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
    internal static readonly float[] shipViewRectColor = new float[] { 0.529412f, 0.764706f, 0.87451f, 0.486275f };
    internal static readonly float[] shipViewWireColor = new float[] { 0.529412f, 0.764706f, 0.87451f, 0.486275f };
    internal static readonly TextRenderAttributes normalAttributes = new(8, 0xE0C387);
    internal static readonly TextRenderAttributes disabledAttributes = new(8, 0x808080);

    internal static void DrawBox(in Transform transform, float x, float y, float w, float h)
    {
        if (!showBoxes)
        {
            return;
        }

        float right = x + w;
        float bottom = y - h;
        glWorldTransform(interfaceCamera, transform);
        glDisable(GL_TEXTURE_2D);
        glDisable(GL_CULL_FACE);
        glDisable(GL_DEPTH_TEST);
        glDisable(GL_BLEND);
        glColor3ub(255, 0, 0);
        glBegin(GL_LINE_LOOP);
        glVertex3f(x, y, 0.0f);
        glVertex3f(right, y, 0.0f);
        glVertex3f(right, bottom, 0.0f);
        glVertex3f(x, bottom, 0.0f);
        glEnd();
    }

    internal static void DrawCenteredBox(in Transform transform, float w, float h)
    {
        DrawBox(transform, w * -0.5f, h * 0.5f, w, h);
    }

    internal static float ProjectedWidth(in Matrix3 orientation, float width, float z)
    {
        return global::System.MathF.Abs((orientation * new Vector(width, 0.0f, z)).X - (orientation * new Vector(0.0f, 0.0f, z)).X);
    }

    internal static float ProjectedHeight(in Matrix3 orientation, float height, float z)
    {
        return global::System.MathF.Abs((orientation * new Vector(0.0f, height, z)).Y - (orientation * new Vector(0.0f, 0.0f, z)).Y);
    }
}
