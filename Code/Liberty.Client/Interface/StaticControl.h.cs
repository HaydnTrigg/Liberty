global using static Liberty.Client.StaticControl_h;

namespace Liberty.Client;

public partial class StaticControl : WinControl
{
    public bool noMeshRender;
    public bool noWireRender;
    public bool noColoring;
    public bool customColors;
    public bool renderToWindow;
    public bool zclear;
    public EngineCamera camera = new();
    public RGBA meshColor = new();
    public RGBA wireColor = new();
    public float forceRadius;
}

public static partial class StaticControl_h
{
    public const int STATIC_SET_INSTANCE = 0x17;
    public const int STATIC_SET_COLORS = 0x18;
    public const int STATIC_CLICKED = 0x1A;
    public const int STATIC_DOUBLE_CLICKED = 0x1B;
}
