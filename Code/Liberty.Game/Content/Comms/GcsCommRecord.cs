namespace Liberty.Game.Content.Comms;

public class GcsCommRecord
{
    public GcsCommRecord(uint system, uint sender, uint receiver, uint line, float duration)
    {
        this.System = system;
        this.Sender = sender;
        this.Receiver = receiver;
        this.Line = line;
        Elapsed = 0.0f;
        Duration = duration;
    }

    public uint System;
    public uint Sender;
    public uint Receiver;

    public uint Line;

    public float Elapsed;

    public float Duration;
}
