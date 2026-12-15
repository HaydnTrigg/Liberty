using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class CargoBarControl : WindowControl
{
    public override int GetPickOrder()
    {
        return 100;
    }

    public override void UpdateHardpoint()
    {
    }

    public StringId LabelIds;

    public float Capacity;

    public float Used;

    public Rgba Color = new();

    public bool MouseOver;

    public bool HasTip;

    public bool Frame;

    public CargoBarControl()
    {
        Capacity = 0.0f;
        Used = 0.0f;
        MouseOver = false;
        HasTip = false;
        LabelIds = StringId.None;
        Frame = true;
    }

    public override Matrix3 GetHardpointOrientation()
    {
        if (Parent != null && Parent.AsControl() != null)
        {
            return HardpointTransform.Orientation;
        }
        Matrix3 identity = Matrix3.Identity;
        return identity;
    }

    public override Vector GetHardpointPosition()
    {
        if (Parent != null && Parent.AsControl() != null)
        {
            return HardpointTransform.Translation;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public void Initialize(string model, in Vector offset, string? hardpointName, in Vector mouseSize, StringId labelIds, Rgba color)
    {
        SetModel(model, null);
        this.Offset = offset;
        if (hardpointName != null)
        {
            GetParentHardpoint(hardpointName, ref HardpointTransform);
        }
        Size = mouseSize;
        HasTip = labelIds != StringId.None;
        this.LabelIds = labelIds;
        this.Color = color;
    }

    public override void Draw()
    {
        base.Draw();

        Transform world = new(Transform.Orientation, Transform.Translation + Offset);
        OpenGl.WorldTransform(null, world);
        OpenGl.Disable(GlCapability.Texture2D);
        OpenGl.Disable(GlCapability.DepthTest);

        if (Capacity != 0.0f)
        {
            float width = Size.X * 2.0f;
            float height = Size.Y * 2.0f;
            float left = -Size.X;
            float bottom = -Size.Y;
            if (width != 0.0f)
            {
                float scale = 1.0f / Capacity;
                float filled = scale * Used * width;
                DrawQuad(left, bottom, left + filled, bottom + height, Color, Color.A);
            }
        }

        if (Frame)
        {
            OpenGl.Color4ub(InterfaceColors.LightBlueAlpha.R, InterfaceColors.LightBlueAlpha.G, InterfaceColors.LightBlueAlpha.B, InterfaceColors.LightBlueAlpha.A);
            OpenGl.Begin(PrimitiveMode.LineLoop);
            OpenGl.Vertex3f(-Size.X, -Size.Y, 0.0f);
            OpenGl.Vertex3f(Size.X, -Size.Y, 0.0f);
            OpenGl.Vertex3f(Size.X, Size.Y, 0.0f);
            OpenGl.Vertex3f(-Size.X, Size.Y, 0.0f);
            OpenGl.End();
        }
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(GetHardpointPosition() + position);
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        base.TurnTo(orientation * GetHardpointOrientation());
    }

    public override void Update()
    {
        if (HasTip && MouseOver)
        {
            int amount = FloatToInt(Used);
            int total = FloatToInt(Capacity);
            if (LabelIds != StringId.None)
            {
                string label = "";
                ResourceStrings.Load(LabelIds, ref label, 255);
                RequestTip($"{label} {amount}/{total}", this);
            }
            else if (ToolTip != StringId.None)
            {
                using ToolTipInfo tip = new();
                tip.TextId = ToolTip;
                tip.Id = (int)ToolTip;
                Liberty.Client.Screens.ToolTip.RequestTip(tip);
            }
            else
            {
                RequestTip($"{amount}/{total}", this);
            }
        }
        base.Update();
    }

    public override void OnMouseEnter(in Vector mouse)
    {
        MouseOver = true;
        NotifyParent(ControlNotification.MouseEnter, 0);
    }

    public override void OnMouseLeave(in Vector mouse)
    {
        MouseOver = false;
        NotifyParent(ControlNotification.MouseLeave, 0);
    }

    public override bool HitTest(in Vector mouse)
    {
        Transform world = new(Transform.Orientation, Transform.Translation + Offset);
        return Size.Hit(world, mouse);
    }

    public override void SetToolTip(StringId ids)
    {
        ToolTip = ids;
        HasTip = ids != StringId.None;
    }

    public void SetAmount(int capacity, int used)
    {
        this.Capacity = (float)(nuint)capacity;
        this.Used = (float)(nuint)used;
    }

    internal static void DrawQuad(float left, float bottom, float right, float top, in Rgba color, byte alpha)
    {
        OpenGl.Color4ub(color.R, color.G, color.B, alpha);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(left, bottom, 0.0f);
        OpenGl.Vertex3f(right, bottom, 0.0f);
        OpenGl.Vertex3f(right, top, 0.0f);
        OpenGl.Vertex3f(left, top, 0.0f);
        OpenGl.End();
    }

    internal static void RequestTip(string? text, CargoBarControl control)
    {
        using ToolTipInfo tip = new();
        tip.Text.CopyFrom(text);
        tip.Id = WindowControl.ToolTipObjectId(control);
        tip.TextId = StringId.None;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }
}
