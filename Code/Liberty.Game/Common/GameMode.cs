namespace Liberty.Game.Common;

public static class GameMode
{
    public static void SetMultiplayer(bool multiPlayer)
    {
        s_singlePlayer = !multiPlayer;
    }

    public static void SetMultiplayerServer(bool isServer)
    {
        s_multiplayerServer = isServer;
        if (isServer)
        {
            s_singlePlayer = false;
        }
    }

    public static bool IsMultiplayerServer()
    {
        return s_multiplayerServer;
    }

    internal static bool s_singlePlayer = true;

    internal static bool s_multiplayerServer = false;

    public static bool IsSinglePlayer()
    {
        return GameMode.s_singlePlayer;
    }
}
