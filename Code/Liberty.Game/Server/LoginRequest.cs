namespace Liberty.Game.Server;

public class LoginRequest
{
    public const int MaxAccountLength = 39;

    public string Account = "";
    public bool NewAccount;
}
