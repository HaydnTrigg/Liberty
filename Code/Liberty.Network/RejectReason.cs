namespace Liberty.Network;

internal enum RejectReason : byte
{
    None,

    SessionFull,

    InvalidPassword,

    WrongProtocol,
}
