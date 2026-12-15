namespace Liberty.Client.Interface;

public record struct FrameSides(bool Top, bool Right, bool Bottom, bool Left)
{
    public static FrameSides All => new(Top: true, Right: true, Bottom: true, Left: true);

    public static FrameSides TopOnly => new(Top: true, Right: false, Bottom: false, Left: false);

    public static FrameSides LeftAndRight => new(Top: false, Right: true, Bottom: false, Left: true);
}
