namespace Liberty.Client;

public enum WaitResult
{
    None,
    Received,
    Cancelled,
    SessionFull,
    ConnectFailed,
    InvalidPassword,
    NameTaken = SessionFull,
}
