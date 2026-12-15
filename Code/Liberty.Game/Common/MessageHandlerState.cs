namespace Liberty.Game.Common;

public class MessageHandlerState(MessageRouter router)
{
    internal readonly MessageRouter _router = router;
    internal uint _id;
}
