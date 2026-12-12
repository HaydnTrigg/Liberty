namespace Liberty.Network;

public enum ConnectResult
{
    Ok = 0,

    Failed = -1,

    SessionFull = -2,

    InvalidPassword = -3,

    WrongProtocol = -4,
}
