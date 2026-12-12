using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public class UITextMessageButton : RichTextWindow
{
    public bool Enabled;

    public float BoxWidth;

    public float BoxHeight;

    public int Message;

    public RenderDisplayList Text = new();

    public TextRenderAttributes Attributes = new();

    protected override void Destruct()
    {
        Text.Delete();
        base.Destruct();
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        base.TurnTo(orientation);
        if (Object.IsValid())
        {
            Matrix3 identity = Matrix3.Identity;
            EngineHost.Engine.SetOrientation(Object.Instance, identity);
            EngineHost.Engine.UpdateInstance(Object.Instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
        }
    }

    public override void MoveTo(in Vector position)
    {
        Vector center = Transform.Orientation * new Vector(BoxWidth * 0.5f, BoxHeight * -0.5f, 0.0f) + position;
        float scale = -1.0f / position.Z;
        Offset.X = center.X * scale - position.X;
        Offset.Y = center.Y * scale - position.Y;
        Offset.Z = -1.0f - position.Z;
        base.MoveTo(position);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        UIPage.TextMessageButtonParameters? buttonParameters = (UIPage.TextMessageButtonParameters?)argument;

        bool result = base.Setup(parent, 0);
        Enabled = true;
        Attributes.CopyFrom(s_normalAttributes);
        if (buttonParameters != null)
        {
            Width = BoxWidth = buttonParameters.Width;
            Height = BoxHeight = buttonParameters.Height;
            if (buttonParameters.Ids != 0)
            {
                RichText.ReadInfocard(buttonParameters.Ids, Text);
            }
            else
            {
                Text.Nodes.Add(new RdlEntry(new TextNode(buttonParameters.Text!, -1)));
            }
            Message = buttonParameters.Message;
        }
        SetVerticalAlign(AlignCenter);

        string? model = buttonParameters != null ? buttonParameters.Model : null;
        if (model != null && string.CompareOrdinal(model, "<none>") != 0)
        {
            if (string.CompareOrdinal(model, "<default>") == 0)
            {
                SetModel(DefaultButtonModel, null);
            }
            else
            {
                SetModel(model, null);
            }
        }
        Rebuild();
        return result;
    }

    public void Rebuild()
    {
        Clear();
        Append(new JustifyNode(TextJustify.Center));
        Append(new StyleNode(RichTextStyle.Button));
        Append(new TextAttributesNode(Attributes, 0xFFFFFF00, 0));
        Append(new RdlReferenceNode(Text));
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        if (Enabled)
        {
            InterfaceSound.PlayRollover();
        }
    }

    public override void Draw()
    {
        bool mouseOver = WindowManager.GetMouseOver() == this;
        Rgba blink = InterfaceColors.Blink(InterfaceColors.Yellow);
        if (Enabled)
        {
            if (mouseOver)
            {
                if (Attributes.R != blink.R || Attributes.G != blink.G || Attributes.B != blink.B)
                {
                    Attributes.R = blink.R;
                    Attributes.G = blink.G;
                    Attributes.B = blink.B;
                    Rebuild();
                }
            }
            else if (Attributes.Color != s_normalAttributes.Color)
            {
                Attributes.CopyFrom(s_normalAttributes);
                Rebuild();
            }
        }
        else if (Attributes.Color != s_disabledAttributes.Color)
        {
            Attributes.CopyFrom(s_disabledAttributes);
            Rebuild();
        }

        base.Draw();
    }

    public override bool OnMouseButton(WindowEvent? mouseEvent)
    {
        if (mouseEvent!.Type == WindowEvent.Pressed && mouseEvent.Key == KeyMap.KeyButton0 && Enabled)
        {
            if (Parent != null)
            {
                Parent.HandleCommand(ControlNotification.TextMessageButtonClicked, null, Message);
            }
            return true;
        }
        return false;
    }

    internal const string DefaultButtonModel = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";

    internal static readonly TextRenderAttributes s_normalAttributes = new(8, 0xE0C387);

    internal static readonly TextRenderAttributes s_disabledAttributes = new(8, 0x808080);
}
