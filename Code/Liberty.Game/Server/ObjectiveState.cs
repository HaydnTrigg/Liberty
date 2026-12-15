namespace Liberty.Game.Server;

public readonly record struct ObjectiveState
{
    private const uint KindBits = 0x0F;
    private const uint QueuedBit = 0x10;
    private const uint LoggedBit = 0x20;
    private const uint QueueAgainBit = 0x40;
    private const uint QueueResetBit = 0x80;
    private const uint RepeatChangesBit = 0x100;

    public ObjectiveKind Kind { get; init; }

    public bool Queued { get; init; }

    public bool Logged { get; init; }

    public bool QueueAgain { get; init; }

    public bool QueueReset { get; init; }

    public bool RepeatChanges { get; init; }

    public static ObjectiveState FromNumber(uint number) => new()
    {
        Kind = (ObjectiveKind)(number & KindBits),
        Queued = (number & QueuedBit) != 0,
        Logged = (number & LoggedBit) != 0,
        QueueAgain = (number & QueueAgainBit) != 0,
        QueueReset = (number & QueueResetBit) != 0,
        RepeatChanges = (number & RepeatChangesBit) != 0,
    };

    public uint ToNumber() => (uint)Kind | (Queued ? QueuedBit : 0) | (Logged ? LoggedBit : 0) |
        (QueueAgain ? QueueAgainBit : 0) | (QueueReset ? QueueResetBit : 0) | (RepeatChanges ? RepeatChangesBit : 0);
}
