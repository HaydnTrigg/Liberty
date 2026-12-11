global using static Liberty.Client.WinControl_h;

namespace Liberty.Client;

public partial interface IDataViewOwner
{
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

    public void notify_parent(uint message, int value)
    {
        if (parent != null)
        {
            WinControl? control = parent.as_control();
            if (control != null)
            {
                control.handle_message(message, as_control(), value);
            }
        }
    }

    public Object3D @object = new();
    public Vector offset;
    public WinSize size = new();
    public Vector mouseAreaOffset;
    public int toolTip;
    public string modelFile = "";
    public string hardpoint = "";
    public bool hasCapture;
    public bool zEnable;
    public Vector homePosition;
    public int userValue;
    public object? userObject;
    public Transform hardpointTransform = Transform.Identity;
    public bool hardpointFound;
}

public static partial class Globals
{
    public const int ToolTip_IdStride = 4096;

    private static readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<object, global::System.Runtime.CompilerServices.StrongBox<long>> toolTipNumbers = new();
    private static long toolTipObjects;

    public static int ToolTip_ObjectId(object item, int offset = 0)
    {
        global::System.Diagnostics.Debug.Assert(offset >= 0 && offset < ToolTip_IdStride);
        long number = toolTipNumbers.GetValue(item, static _ => new(++toolTipObjects)).Value;
        return (int)(0x40000000 | ((number * ToolTip_IdStride + offset) & 0x3FFFFFFF));
    }
}

public static partial class WinControl_h
{
    public const int WIN_MOUSE_OVER = 0x25;
    public const int WIN_CLICKED = 0x26;
    public const int WIN_DOUBLE_CLICKED = 0x27;
    public const int WIN_RELEASED_OUTSIDE = 0x29;
    public const int WIN_MOUSE_ENTER = 0x2C;
    public const int WIN_MOUSE_LEAVE = 0x2D;
    public const int WIN_HANDLES_TOOLTIP = 0x4F;
}
