namespace Liberty.Game.Server;

public enum LoginResponseCode : byte
{
    Banned,
    InUse,
    NoPlayer,
    Accepted,
    None,
    NoFolder,
    Locked,
}
