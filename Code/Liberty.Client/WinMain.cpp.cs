
namespace Liberty.Client;
using static Liberty.Client.WinMain_cpp;

public static partial class Globals
{
    public static nint __ImageBase => global::System.Diagnostics.Process.GetCurrentProcess().MainModule!.BaseAddress;

    public static void Liberty()
    {
    }

    public static int Lancer_Main()
    {
        LoginMgr_Create();
        int result = RunWinMain();
        LoginMgr_Destroy();
        return result;
    }
}

internal static partial class WinMain_cpp
{
    internal static string SkipProgramName(string line)
    {
        int p = 0;
        bool quoted = false;
        while (CRuntime.CharAt(line, p) != '\0' && (quoted || (CRuntime.CharAt(line, p) != ' ' && CRuntime.CharAt(line, p) != '\t')))
        {
            if (CRuntime.CharAt(line, p) == '"')
            {
                quoted = !quoted;
            }
            p++;
        }
        while (CRuntime.CharAt(line, p) == ' ' || CRuntime.CharAt(line, p) == '\t')
        {
            p++;
        }
        return line.Substring(p);
    }

    internal static int RunWinMain()
    {
        return WinMain(__ImageBase, 0, SkipProgramName(global::System.Environment.CommandLine), 10 );
    }
}
