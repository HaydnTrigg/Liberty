
namespace Liberty.Client;

public partial class Hotspot
{
    public const int MOUSE_ENTER = 1;
    public const int MOUSE_LEAVE = 2;
    public const int MOUSE_CLICK = 3;

    public Rect get_rect()
    {
        return rect;
    }

    public SupportObject? owner;
    public bool enabled;
    public Rect rect = new();
    public SupportObject? target;
}
