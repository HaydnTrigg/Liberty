namespace Liberty.Client.Flight;

public class CommChannel
{
    public RadioInbox? Inbox;
    internal CommSpeaker? _speaker;
    public int Priority = 0;
    public bool Playing = false;
}
