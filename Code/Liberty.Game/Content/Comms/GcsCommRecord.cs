namespace Liberty.Game.Content.Comms;

public class GcsCommRecord
{
    public GcsCommRecord(SystemId system, ObjectId sender, ObjectId receiver, uint line, float duration)
    {
        this.System = system;
        this.Sender = sender;
        this.Receiver = receiver;
        this.Line = line;
        Elapsed = 0.0f;
        Duration = duration;
    }

    public SystemId System;
    public ObjectId Sender;
    public ObjectId Receiver;

    public uint Line;

    public float Elapsed;

    public float Duration;
}
