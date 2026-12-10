
namespace Liberty.Game.Server;

public static partial class Globals
{
    public static IServerImpl Server = new();
    public static global::System.Action<string?, int>? g_pPrivateChatHook;
    public static global::System.Action<string?, int>? g_pSystemChatHook;
    public static global::System.Action<string?, int>? g_pUniverseChatHook;
}
