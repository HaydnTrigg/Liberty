namespace Liberty.Network;

internal enum FrameKind : byte
{
    Hello = 1,

    Welcome = 2,

    Reject = 3,

    Batch = 4,

    Ping = 5,

    Pong = 6,

    KeepAlive = 7,

    Goodbye = 8,
}
