namespace Liberty.Game.Common;

public struct ScreenRectangle
{
    public ScreenRectangle()
    {
        X = Y = Width = Height = 0;
    }

    public void Initialize(int left, int top, int width, int height)
    {
        X = left;
        Y = top;
        Width = width;
        Height = height;
    }

    public ScreenRectangle(int left, int top, int width, int height)
    {
        X = left;
        Y = top;
        Width = width;
        Height = height;
    }

    public readonly int Leftmost()
    {
        return X;
    }

    public readonly int Topmost()
    {
        return Y;
    }

    public readonly int GetWidth()
    {
        return Width;
    }

    public readonly int GetHeight()
    {
        return Height;
    }

    public readonly int Rightmost()
    {
        return X + Width - 1;
    }

    public readonly int Bottommost()
    {
        return Y + Height - 1;
    }

    public readonly bool IsEmpty()
    {
        return Width == 0 || Height == 0;
    }

    public readonly bool HasArea()
    {
        return Width > 0 && Height > 0;
    }

    public int X;
    public int Y;
    public int Width;
    public int Height;

    public readonly void GetCenter(out int centerX, out int centerY)
    {
        centerX = (Leftmost() + Rightmost()) / 2;
        centerY = (Topmost() + Bottommost()) / 2;
    }

    public readonly bool PointIsInside(int pointX, int pointY)
    {
        return pointX >= Leftmost() && pointX <= Rightmost() && pointY >= Topmost() && pointY <= Bottommost();
    }

    public static bool operator ==(ScreenRectangle first, ScreenRectangle second)
    {
        bool same = first.X == second.X && first.Y == second.Y && first.Width == second.Width && first.Height == second.Height;
        return same || (first.IsEmpty() && second.IsEmpty());
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is ScreenRectangle other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return IsEmpty() ? 0 : global::System.HashCode.Combine(X, Y, Width, Height);
    }

    public static bool operator !=(ScreenRectangle first, ScreenRectangle second)
    {
        bool different = first.X != second.X || first.Y != second.Y || first.Width != second.Width || first.Height != second.Height;
        return different && (first.HasArea() || second.HasArea());
    }

    public static global::Liberty.Engine.Cameras.ViewPane ToViewPane(in ScreenRectangle rectangle)
    {
        global::Liberty.Engine.Cameras.ViewPane result = new global::Liberty.Engine.Cameras.ViewPane();
        result.Left = rectangle.Leftmost();
        result.Top = rectangle.Topmost();
        result.Right = rectangle.Rightmost();
        result.Bottom = rectangle.Bottommost();
        return result;
    }
}
