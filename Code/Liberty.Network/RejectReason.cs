namespace Liberty.Network;

internal enum RejectReason : byte
{
    SessionFull = 1,

    InvalidPassword = 2,

    WrongProtocol = 3,
}
