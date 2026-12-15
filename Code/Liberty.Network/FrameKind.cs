namespace Liberty.Network;

internal enum FrameKind : byte
{
    None,

    Hello,

    Welcome,

    Reject,

    Batch,

    Ping,

    Pong,

    KeepAlive,

    Goodbye,
}
