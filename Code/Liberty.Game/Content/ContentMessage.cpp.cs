
namespace Liberty.Game.Content;

public static partial class Globals
{
    public static void SendContentMessage(uint controller, int msg, object? data)
    {
        Pub.Controller._SendMessage(controller, msg, data);
    }
}
