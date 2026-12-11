using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class Cursor
{
    public static void Show(bool show)
    {
        if (show)
        {
            while (User32.ShowCursor(true) < 0)
            {
            }
        }
        else
        {
            while (User32.ShowCursor(false) >= 0)
            {
            }
        }
    }
}
