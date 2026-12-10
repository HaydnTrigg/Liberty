using Liberty.Platform.Interop;

namespace Liberty.Platform;

public static class Cursor
{
    public static void Show(bool show)
    {
        if (show)
        {
            while (User32.ShowCursor(1) < 0)
            {
            }
        }
        else
        {
            while (User32.ShowCursor(0) >= 0)
            {
            }
        }
    }

    public static nint Set(nint cursor) => User32.SetCursor(cursor);

    public static nint Get() => User32.GetCursor();
}
