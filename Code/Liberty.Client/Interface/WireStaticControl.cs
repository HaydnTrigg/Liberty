using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Interface;

public class WireStaticControl : WindowControl
{
    public override bool HitTest(in Vector mouse)
    {
        return false;
    }

    public int HasSide(int side)
    {
        return Sides & side;
    }

    public Transform Center = Transform.Identity;

    public bool MouseOver;

    public bool Highlight;

    public bool Down;

    public bool White;

    public bool Selected;

    public bool BlinkOver;

    public bool ShowDisabled;

    public bool Flush;

    public string SoundName = "";

    public Rgba Color = new();

    public bool HasColor;

    public int InterfaceSoundId;

    public int Sides;

    public WireStaticControl()
    {
        MouseOver = false;
        Highlight = false;
        Down = false;
        White = false;
        Selected = false;
        BlinkOver = true;
        ShowDisabled = false;
        InterfaceSoundId = 0;
        HasColor = false;
        Flush = false;
    }

    public void Initialize(in Vector position, in Vector size, bool white, int toolTip, int sides)
    {
        if (sides == 0)
        {
            sides = WireControls.AllSides;
        }
        this.Sides = sides;
        Offset = position;
        Center.Translation = Offset + Transform.Translation;
        this.Size = size;
        this.White = white;
        this.ToolTip = toolTip;
    }

    public override void Draw()
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Interface) || !ClientConfig.IsOptionOn(ConfigOption.NeuroNet))
        {
            return;
        }
        if (!Visible)
        {
            return;
        }
        if (!ShowDisabled && !Active)
        {
            return;
        }
        DrawOwn();

        bool wasSelected = Selected;
        Rgba lineColor = new();
        if (!Active)
        {
            Down = false;
            Selected = false;
            lineColor = new Rgba(128, 128, 128, 255);
        }
        else if (wasSelected || Down)
        {
            lineColor = new Rgba(255, 255, 0, 255);
        }
        else if (Highlight || (MouseOver && BlinkOver))
        {
            lineColor = InterfaceColors.Blink();
        }
        else
        {
            lineColor = InterfaceColors.LightBlue;
        }
        if (White)
        {
            lineColor = new Rgba(255, 255, 255, 255);
        }
        if (HasColor)
        {
            lineColor = Color;
        }

        Vector position = GetPosition();
        Center.Translation = position;
        uint inner = WireControls.PackColor(lineColor.A, lineColor.R, lineColor.G, lineColor.B);
        uint outer = WireControls.PackColor(0, lineColor.R, lineColor.G, lineColor.B);

        Vector lowerLeft = new(-Size.X, -Size.Y, -Size.Z);
        Vector lowerRight = new(Size.X, -Size.Y, -Size.Z);
        Vector upperRight = new(Size.X, Size.Y, -Size.Z);
        Vector upperLeft = new(-Size.X, Size.Y, -Size.Z);
        if (HasSide(WireControls.Bottom) != 0)
        {
            WireControls.s_lines.Add(lowerLeft + position, lowerRight + position, inner, outer, WireControls.FrameLineWidth);
        }
        if (HasSide(WireControls.Right) != 0)
        {
            WireControls.s_lines.Add(lowerRight + position, upperRight + position, inner, outer, WireControls.FrameLineWidth);
        }
        if (HasSide(WireControls.Top) != 0)
        {
            WireControls.s_lines.Add(upperRight + position, upperLeft + position, inner, outer, WireControls.FrameLineWidth);
        }
        if (HasSide(WireControls.Left) != 0)
        {
            WireControls.s_lines.Add(upperLeft + position, lowerLeft + position, inner, outer, WireControls.FrameLineWidth);
        }

        Selected = wasSelected;
        if (Flush)
        {
            WireControls.Flush();
            WireControls.Begin();
        }
    }

    public override void MoveTo(in Vector position)
    {
        HardpointFound = true;
        base.MoveTo(position + GetHardpointPosition());
        Center.Translation = Offset + Transform.Translation;
    }

    public override void TurnTo(in Matrix3 orientation)
    {
        HardpointFound = true;
        Matrix3 frameOrientation = orientation * GetHardpointOrientation();
        Transform.Orientation = frameOrientation;
        Center.Orientation = frameOrientation;
    }

    public override void SetDrawDisabled(bool drawDisabled)
    {
        ShowDisabled = drawDisabled;
    }

    public override void SetCustomColor(Rgba color, bool use)
    {
        this.Color = color;
        HasColor = use;
    }

    public override void SetSelected(bool selected)
    {
        this.Selected = selected;
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        switch (message)
        {
            case ControlNotification.MouseEnter:
                Highlight = true;
                return false;

            case ControlNotification.MouseLeave:
                Highlight = false;
                return false;
        }
        return base.HandleMessage(message, sender, value);
    }

    public override void ShowToolTip()
    {
        using ToolTipInfo tip = new();
        tip.TextId = (uint)(tip.Id = ToolTip);
        tip.Position = Center.Translation;
        tip.Offset = Size;
        tip.HasPosition = true;
        Liberty.Client.Screens.ToolTip.RequestTip(tip);
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        base.Setup(parent, argument);
        if (this.Parent != null)
        {
            this.Parent.MoveTo(this.Parent.Transform.Translation);
        }
        return true;
    }
}
