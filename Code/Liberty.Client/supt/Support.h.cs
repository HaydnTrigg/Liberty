global using static Liberty.Client.Support_h;

namespace Liberty.Client;

public partial class MousePoint
{
    public MousePoint()
    {
        x = 0;
        y = 0;
    }

    public int x;
    public int y;

    public static implicit operator global::Liberty.Platform.Interop.Point(MousePoint point) => new() { X = point.x, Y = point.y };
}

public static partial class Globals
{
    public static uint scriptDuration = 0;
}

public static partial class Support_h
{
    public const int SUPPORT_EXIT = 1;
    public const int SUPPORT_LAUNCH = 5;
    public const int SUPPORT_SPACEFLIGHT = 8;
}
