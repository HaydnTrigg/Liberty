global using static Liberty.Client.ButtonControl_h;

namespace Liberty.Client;

public partial class ButtonIcon
{
    public ButtonIcon(string? name, float u, float v, float size, Shape? shape, float scale)
    {
        this.name = name!;
        this.u = u;
        this.v = v;
        this.size = size;
        this.shape = shape;
        this.scale = scale;
    }

    public string name = "";
    public float u;
    public float v;
    public float size;
    public Shape? shape;
    public float scale;
}

public partial class ButtonControl : WinControl
{
    protected override void Destruct()
    {
        if (pressed)
        {
            Win3D_ReleaseCapture(this);
        }
        base.Destruct();
    }

    public int toolTip2;
    public bool hover;
    public bool flash;
    public bool inside;
    public bool pressed;
    public bool noColorChange;
    public bool selected;
    public bool doubleClick;
    public bool noMeshRender;
    public bool enabled;
    public bool pressHighlight;
    public bool hoverBlink;
    public bool drawDisabled;
    public bool rotate;
    public bool useCustomColor;
    public bool drawWire;
    public ButtonIcon? icon;
    public float angle;
    public float rotationSpeed;
    public uint wireColor;
    public int @event;
    public string mesh2 = "";
    public string sound = "";
    public RGBA customColor = new();
    public int soundId;
}

public partial class ToggleButtonControl : ButtonControl
{
    public Object3D object2 = new();
    public int state;

    protected override void Destruct()
    {
        object2.Delete();
        base.Destruct();
    }
}

public partial class RichTextButtonControl : ButtonControl
{
    public RichTextButtonControl()
    {
    }
}

public static partial class ButtonControl_h
{
    public const int BUTTON_SET_NO_MESH_RENDER = 0x32;
    public const int BUTTON_SET_DRAW_WIRE = 0x35;
    public const int BUTTON_SET_ROTATE = 0x36;
    public const int TOGGLE_GET_STATE = 0x2F;
    public const int TOGGLE_SET_STATE = 0x30;
    public const int TOGGLE_CHANGED = 0x30;
}
