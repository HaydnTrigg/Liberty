global using static Liberty.Client.WireControls_h;

namespace Liberty.Client;

public partial class WireStaticControl : WinControl
{
    public override bool hit_test(in Vector mouse)
    {
        return false;
    }

    public int has_side(int side)
    {
        return sides & side;
    }

    public Transform center = Transform.Identity;
    public bool mouseOver;
    public bool highlight;
    public bool down;
    public bool white;
    public bool selected;
    public bool yellowDown;
    public bool blinkOver;
    public bool showDisabled;
    public bool flush;
    public bool blink;
    public bool blinkOff;
    public float blinkTime;
    public int tipCommand;
    public string soundName = "";
    public RGBA color = new();
    public bool hasColor;
    public int sound;
    public int sides;
}

public partial class WireButtonControl : WireStaticControl
{
    public bool pressed;
    public bool doubleClick;
    public bool enabled;
    public int command;
}

public partial class RichTextWireButtonControl : WireButtonControl
{
    public RichTextWireButtonControl()
    {
        richText = null;
    }

    public RichTextWin? richText;
    public ref RichTextWin? richTextRef => ref richText;
}

public static partial class WireControls_h
{
    public const int WIRE_TOP = 1;
    public const int WIRE_RIGHT = 2;
    public const int WIRE_BOTTOM = 4;
    public const int WIRE_LEFT = 8;
    public const int WIRE_ALL_SIDES = 15;
}
