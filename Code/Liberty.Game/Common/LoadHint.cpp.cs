using static Liberty.Game.Common.LoadHint_cpp;

namespace Liberty.Game.Common;

public partial class CostumeHint
{
    public CostumeHint()
    {
        type = 1;
    }
}

public static partial class Globals
{
    public static void RegisterLoadingScreen(ILoadingScreen? screen)
    {
        loading_screen = screen;
    }

    public static void RefreshLoadingProgress()
    {
        if (loading_screen != null)
        {
            loading_screen.refresh();
        }
    }
}

internal static partial class LoadHint_cpp
{
    internal static ILoadingScreen? loading_screen;
}
