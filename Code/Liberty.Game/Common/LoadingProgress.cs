namespace Liberty.Game.Common;

public static class LoadingProgress
{
    public static void Register(ILoadingScreen? screen)
    {
        s_screen = screen;
    }

    internal static ILoadingScreen? s_screen;

    public static void Refresh()
    {
        if (LoadingProgress.s_screen != null)
        {
            LoadingProgress.s_screen.Refresh();
        }
    }
}
