global using static Liberty.Client.StaticControl_h;

namespace Liberty.Client;

public partial class StaticControl : WinControl
{
    public float roll;
    public float pitch;
    public float yaw;
    public Vector start;
    public bool noMeshRender;
    public bool noWireRender;
    public bool noColoring;
    public bool selected;
    public bool customColors;
    public bool enableRotation;
    public bool noClearRender;
    public bool renderToWindow;
    public bool zclear;
    public EngineCamera camera = new();
    public RGBA meshColor = new();
    public RGBA wireColor = new();
    public float forceRadius;
    public float rotationSpeed;
}

public static partial class StaticControl_h
{
    public const int STATIC_SET_ROLL = 0x0D;
    public const int STATIC_GET_ROLL = 0x0E;
    public const int STATIC_SET_PITCH = 0x0F;
    public const int STATIC_GET_PITCH = 0x10;
    public const int STATIC_SET_YAW = 0x11;
    public const int STATIC_GET_YAW = 0x12;
    public const int STATIC_SET_INSTANCE = 0x17;
    public const int STATIC_SET_COLORS = 0x18;
    public const int STATIC_CLICKED = 0x1A;
    public const int STATIC_DOUBLE_CLICKED = 0x1B;
    public const int STATIC_ENABLE_ROTATION = 0x1C;
    public const int STATIC_SET_FORCE_RADIUS = 0x4D;
}
