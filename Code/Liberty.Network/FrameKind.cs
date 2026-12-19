namespace Liberty.Network;

internal enum FrameKind : byte
{
    Hello = 1,

    Welcome,

    Reject,

    Batch,

    Ping,

    Pong,

    KeepAlive,

    Goodbye,
}
