
namespace Liberty.Client;
using static Liberty.Client.WinMain_cpp;

public static partial class Globals
{
    public static nint __ImageBase => global::System.Diagnostics.Process.GetCurrentProcess().MainModule!.BaseAddress;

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
        while (p < line.Length && (quoted || line[p] is not (' ' or '\t')))
        {
            if (line[p] == '"')
            {
                quoted = !quoted;
            }
            p++;
        }
        while (p < line.Length && line[p] is ' ' or '\t')
        {
            p++;
        }
        return line.Substring(p);
    }

    internal static int RunWinMain()
    {
        return WinMain(__ImageBase, SkipProgramName(global::System.Environment.CommandLine) );
    }
}
