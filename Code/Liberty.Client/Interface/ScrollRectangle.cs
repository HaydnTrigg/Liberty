namespace Liberty.Client.Interface;

public class ScrollRectangle
{
    public void Set(float left, float top, float right, float bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    public bool Contains(in Vector point) => point.X >= Left && point.X <= Right && point.Y <= Top && point.Y >= Bottom;

    public float Left;

    public float Top;

    public float Right;

    public float Bottom;

    public bool Hot;
}
