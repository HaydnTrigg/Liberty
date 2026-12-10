using static Liberty.Game.Common.Rect_cpp;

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
    public static Rect rect_intersect(in Rect a, in Rect b)
    {
        int left = global::System.Math.Max(a.leftmost(), b.leftmost());
        int right = global::System.Math.Min(a.rightmost(), b.rightmost());
        if (right < left)
        {
            return new Rect(0, 0, 0, 0);
        }

        int top = global::System.Math.Max(a.topmost(), b.topmost());
        int bottom = global::System.Math.Min(a.bottommost(), b.bottommost());
        if (bottom < top)
        {
            return new Rect(0, 0, 0, 0);
        }

        Rect result = new Rect();
        result.init_from_ltrb(left, top, right, bottom);
        return result;
    }

    public static Rect rect_union(in Rect a, in Rect b)
    {
        if (a.@null())
        {
            return b;
        }
        if (b.@null())
        {
            return a;
        }

        Rect result = new Rect();
        int bottom = global::System.Math.Max(a.bottommost(), b.bottommost());
        int right = global::System.Math.Max(a.rightmost(), b.rightmost());
        int top = global::System.Math.Min(a.topmost(), b.topmost());
        int left = global::System.Math.Min(a.leftmost(), b.leftmost());
        result.init_from_ltrb(left, top, right, bottom);
        return result;
    }

    public static Liberty.Platform.Interop.Rect Rect_to_RECT(in Rect rect)
    {
        Liberty.Platform.Interop.Rect result = default;
        result.Left = rect.x;
        result.Right = rect.rightmost() - 1;
        result.Top = rect.y;
        result.Bottom = rect.bottommost() - 1;
        return result;
    }

    public static Rect RECT_to_Rect(Liberty.Platform.Interop.Rect rect)
    {
        Rect result = new Rect();
        result.init_from_ltrb(rect.Left, rect.Top, rect.Right + 1, rect.Bottom + 1);
        return result;
    }

    public static global::Liberty.Engine.Cameras.ViewPane Rect_to_ViewRect(in Rect rect)
    {
        global::Liberty.Engine.Cameras.ViewPane result = new global::Liberty.Engine.Cameras.ViewPane();
        result.X0 = rect.leftmost();
        result.Y0 = rect.topmost();
        result.X1 = rect.rightmost();
        result.Y1 = rect.bottommost();
        return result;
    }

    public static Rect ViewRect_to_Rect(in global::Liberty.Engine.Cameras.ViewPane view)
    {
        Rect result = new Rect();
        result.init_from_ltrb(view.X0, view.Y0, view.X1, view.Y1);
        return result;
    }
}

internal static partial class Rect_cpp
{
}
