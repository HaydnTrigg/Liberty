global using static Liberty.Client.WinControl_h;

namespace Liberty.Client;

public partial interface IDataViewOwner
{
    void unknown00(uint unknown1, uint unknown2);

    void unknown04(uint unknown);
}

public partial struct WinSize
{
    public WinSize()
    {
    }

    public WinSize(float x, float y, float z)
    {
        this.x = x;
        this.y = y;
        this.z = z;
    }

    [global::System.Diagnostics.CodeAnalysis.UnscopedRef]
    public ref WinSize CopyFrom(in Vector v)
    {
        x = v.X;
        y = v.Y;
        z = v.Z;
        return ref this;
    }

    public float x;
    public float y;
    public float z;

    public static implicit operator Vector(WinSize size) => new(size.x, size.y, size.z);

    public static implicit operator WinSize(Vector v) => new(v.X, v.Y, v.Z);
}

public partial class WinControl : Win3D, IDataViewOwner
{

    public override WinControl? as_control()
    {
        return this;
    }

    public Vector get_position()
    {
        return transform.Translation + offset;
    }

    public void get_parent_hardpoint(string? name, ref Transform hardpoint)
    {
        hardpoint = Transform.Identity;
        if (parent != null)
        {
            WinControl? control = parent.as_control();
            if (control != null)
            {
                control.get_hardpoint_transform(name, ref hardpoint);
            }
        }
    }

    public void notify_parent(uint message, MsgArg arg2)
    {
        if (parent != null)
        {
            WinControl? control = parent.as_control();
            if (control != null)
            {
                control.handle_message(message, MsgArg.Of(as_control()), arg2);
            }
        }
    }

    public Object3D @object = new();
    public Vector offset;
    public WinSize size = new();
    public Vector mouseAreaOffset;
    public int toolTip;
    public string modelFile { get; set => field = Text.Fit(value, 255); } = "";
    public string hardpoint { get; set => field = Text.Fit(value, 255); } = "";
    public bool hasCapture;
    public bool zEnable;
    public bool unknown2D2;
    public bool mouseAreaUnrotated;
    public Vector homePosition;
    public Vector position;
    public MsgArg userData1;
    public MsgArg userData2;
    public bool attached;
    public Transform hardpointTransform = Transform.Identity;
    public bool hardpointFound;
}

public static partial class Globals
{
    public const int ToolTip_IdStride = 4096;

    public static int ToolTip_ObjectId(object item, int offset = 0)
    {
        global::System.Diagnostics.Debug.Assert(offset >= 0 && offset < ToolTip_IdStride);
        return (int)(0x40000000 | ((ObjectSerial.Of(item) * ToolTip_IdStride + offset) & 0x3FFFFFFF));
    }
}

public static partial class WinControl_h
{
    public const int WIN_HIDE = 0x01;
    public const int WIN_DISABLE = 0x02;
    public const int WIN_SET_TOOLTIP = 0x03;
    public const int WIN_SET_MODEL = 0x04;
    public const int WIN_SET_POSITION = 0x05;
    public const int WIN_SET_OFFSET = 0x06;
    public const int WIN_GET_OFFSET = 0x07;
    public const int WIN_SET_ORIENTATION = 0x08;
    public const int WIN_SET_UNKNOWN2D2 = 0x09;
    public const int WIN_GET_INSTANCE = 0x0A;
    public const int WIN_GET_MODEL_FILE = 0x0B;
    public const int WIN_SET_SELECTED = 0x0C;
    public const int WIN_SET_RENDER_FLAGS = 0x19;
    public const int WIN_GET_COMMAND = 0x2E;
    public const int WIN_SET_COLOR = 0x33;
    public const int WIN_SET_DRAW_DISABLED = 0x34;
    public const int WIN_SET_BLINK = 0x51;
    public const int WIN_VENDOR_SHOW_AT = 0x42;
    public const int WIN_VENDOR_CLOSE = 0x4E;
    public const int WIN_MOUSE_OVER = 0x25;
    public const int WIN_CLICKED = 0x26;
    public const int WIN_DOUBLE_CLICKED = 0x27;
    public const int WIN_PRESSED = 0x28;
    public const int WIN_RELEASED_OUTSIDE = 0x29;
    public const int WIN_DRAGGED_OUT = 0x2A;
    public const int WIN_DRAGGED_IN = 0x2B;
    public const int WIN_MOUSE_ENTER = 0x2C;
    public const int WIN_MOUSE_LEAVE = 0x2D;
    public const int WIN_HANDLES_TOOLTIP = 0x4F;
}
