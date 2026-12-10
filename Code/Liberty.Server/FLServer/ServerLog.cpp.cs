
namespace Liberty.Server;
using static Liberty.Server.ServerLog_cpp;

public static partial class Globals
{
    internal static readonly object s_logMutex = new();

    public static void InstallServerLog()
    {
        lock (s_logMutex)
        {
            s_previousHandler = Fdump.FDUMP;
            Fdump.FDUMP = ServerLogf;
        }
    }

    public static void RemoveServerLog()
    {
        lock (s_logMutex)
        {
            if (Fdump.FDUMP == (Fdump.Handler)ServerLogf)
            {
                Fdump.FDUMP = s_previousHandler;
            }
        }
    }

    public static void OpenServerErrorLog()
    {
        string? path = global::Liberty.Platform.UserFolders.Get(global::Liberty.Platform.UserFolder.Logs);
        int length = path != null && path.Length < CRuntime.MAX_PATH ? path.Length : 0;
        string name = CFormat.Swprintf("\\%s", ERROR_LOG_FILE);
        if (length == 0 || name.Length > CRuntime.MAX_PATH - length)
        {
            return;
        }
        path = Text.Fit(path + name, CRuntime.MAX_PATH - 1);

        int build = VersionBuild();
        int minor = VersionMinor();
        int major = VersionMajor();
        string header = Text.Fit(CFormat.Swprintf("****** New Log (Version %d.%d Build %d) ******", major, minor, build), 127);
        global::Liberty.Platform.Log.OpenFile(path, global::Liberty.Platform.LogSeverity.Error, true, header);
    }

    public static int ServerLogf(uint code, string? format, params object?[] args)
    {
        lock (s_logMutex)
        {
            int severity = (int)(code << (32 - Fdump.ERR_SEV_BITS)) >> (32 - Fdump.ERR_SEV_BITS);
            int kind = (int)code >> Fdump.ERR_SEV_BITS;

            bool show = g_app != null && severity <= g_app.m_settings.m_logLevel;
            if (show && severity != Fdump.SEV_FATAL)
            {
                show = false;
                foreach (int listened in g_app!.m_settings.m_logKinds)
                {
                    if (listened == kind)
                    {
                        show = true;
                        break;
                    }
                }
            }

            if (show)
            {
                string message = Text.Fit(CFormat.Sprintf(format!, args), 0x400 - 1);

                int style = message.Length > 5 && message[5] == '>' ? (int)global::Liberty.Platform.LogStyle.Chat : (int)global::Liberty.Platform.LogStyle.Normal;
                global::Liberty.Platform.Log.Write((global::Liberty.Platform.LogSeverity)(int)(code & ((1u << Fdump.ERR_SEV_BITS) - 1)), kind,
                    message.TrimEnd(' ', '\t', '\n', '\v', '\f', '\r'), (global::Liberty.Platform.LogStyle)style);
            }
        }
        return 0;
    }
}

internal static partial class ServerLog_cpp
{
    internal const string ERROR_LOG_FILE = "LibertyServer-errors.log";
    internal static Fdump.Handler? s_previousHandler = null;
}
