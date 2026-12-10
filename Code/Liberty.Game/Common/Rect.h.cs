
namespace Liberty.Game.Common;

public partial struct Rect
{
    public Rect()
    {
        x = y = w = h = 0;
    }

    public void init(int left, int top, int width, int height)
    {
        x = left;
        y = top;
        w = width;
        h = height;
    }

    public Rect(int left, int top, int width, int height)
    {
        x = left;
        y = top;
        w = width;
        h = height;
    }

    public readonly int leftmost()
    {
        return x;
    }

    public readonly int topmost()
    {
        return y;
    }

    public readonly int width()
    {
        return w;
    }

    public readonly int height()
    {
        return h;
    }

    public readonly int rightmost()
    {
        return x + w - 1;
    }

    public readonly int bottommost()
    {
        return y + h - 1;
    }

    public readonly bool @null()
    {
        return w == 0 || h == 0;
    }

    public readonly bool nonnull()
    {
        return w > 0 && h > 0;
    }

    public int x;
    public int y;
    public int w;
    public int h;
}
