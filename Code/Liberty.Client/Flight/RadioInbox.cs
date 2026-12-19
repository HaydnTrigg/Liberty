namespace Liberty.Client.Flight;

public class RadioInbox
{
    internal const int Capacity = 16;

    public RadioInbox() => Count = 0;

    public void Push(RadioMessage message)
    {
        if (Count < Capacity)
        {
            Messages[Count++].CopyFrom(message);
        }
        else
        {
            Log.Warning("inbox overflow - too many comm messages");
        }
    }

    public uint Count;
    public readonly RadioMessage[] Messages = Arrays.New<RadioMessage>(Capacity);

    public static readonly RadioInbox Player = new();
    public static readonly RadioInbox Others = new();

    public void Pop(RadioMessage message)
    {
        if (Count == 0)
        {
            return;
        }
        message.CopyFrom(Messages[0]);
        for (uint messageIndex = 1; messageIndex < Count; messageIndex++)
        {
            Messages[messageIndex - 1].CopyFrom(Messages[messageIndex]);
        }
        Count--;
    }

    public bool Peek(RadioMessage message)
    {
        if (Count == 0)
        {
            return false;
        }
        message.CopyFrom(Messages[0]);
        return true;
    }
}
