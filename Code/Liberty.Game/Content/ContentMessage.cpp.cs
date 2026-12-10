
namespace Liberty.Game.Content;
using static Liberty.Game.Content.ContentMessage_cpp;

public static partial class Globals
{
    public static int SendContentMessage(uint controller, int msg, object? data)
    {
        return Pub.Controller._SendMessage(controller, msg, data);
    }
}

internal static partial class ContentMessage_cpp
{
}
