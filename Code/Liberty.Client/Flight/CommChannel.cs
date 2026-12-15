namespace Liberty.Client.Flight;

public class CommChannel
{
    public readonly RadioInbox Inbox;
    internal readonly CommSpeaker _speaker;
    public int Priority = 0;
    public bool Playing = false;

    internal CommChannel(RadioInbox inbox, CommSpeaker speaker)
    {
        Inbox = inbox;
        _speaker = speaker;
    }
}
