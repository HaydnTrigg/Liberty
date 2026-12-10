global using static Liberty.Client.Main_h;

namespace Liberty.Client;

public partial class CommandLine
{
    public CommandLine()
    {
        count = 0;
    }

    public uint count;
    public string?[] words = new string?[16];
    public string buffer { get; set => field = Text.Fit(value, 511); } = "";
}

public static partial class Globals
{
    public static nint mainWindow;
    public static nint exeModule;
    public static IEnvironment? currentEnvironment;
    public static uint clientVersion = 0;
    public static bool commandLineG = false;
    public static bool serverConnected = false;
    public static bool serverConnectionLost = false;
    public static bool returnToIntro = false;
    public static double gameTime = 0.0;
}

public static partial class Main_h
{
    public const int STATE_NONE = 0;
    public const int STATE_QUIT = 1;
    public const int STATE_SPACE = 2;
    public const int STATE_BASE = 3;
    public const int STATE_REFRESH_BASE = 4;
    public const int STATE_REFRESH_SPACE = 5;
    public const int STATE_INTRO = 6;
    public const int STATE_CHARACTER = 7;
    public const int STATE_BRIEFING = 8;
}
