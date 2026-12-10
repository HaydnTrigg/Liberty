
namespace Liberty.Game.Common;

public partial struct Rect
{
    public readonly void get_center(ref int center_x, ref int center_y)
    {
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref center_x))
        {
            center_x = (leftmost() + rightmost()) / 2;
        }
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref center_y))
        {
            center_y = (topmost() + bottommost()) / 2;
        }
    }

    public readonly bool point_is_inside(int point_x, int point_y)
    {
        return point_x >= leftmost() && point_x <= rightmost() && point_y >= topmost() && point_y <= bottommost();
    }

    public static bool operator ==(Rect a, Rect b)
    {
        bool same = a.x == b.x && a.y == b.y && a.w == b.w && a.h == b.h;
        return same || (a.@null() && b.@null());
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is Rect other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return @null() ? 0 : global::System.HashCode.Combine(x, y, w, h);
    }

    public static bool operator !=(Rect a, Rect b)
    {
        bool different = a.x != b.x || a.y != b.y || a.w != b.w || a.h != b.h;
        return different && (a.nonnull() || b.nonnull());
    }
}

public static partial class Globals
{
    public static global::Liberty.Engine.Cameras.ViewPane Rect_to_ViewRect(in Rect rect)
    {
        global::Liberty.Engine.Cameras.ViewPane result = new global::Liberty.Engine.Cameras.ViewPane();
        result.X0 = rect.leftmost();
        result.Y0 = rect.topmost();
        result.X1 = rect.rightmost();
        result.Y1 = rect.bottommost();
        return result;
    }
}

