
namespace Liberty.Client;

public partial class LoginInfo
{
    public string account = "";
    public string password = "";
    public int time = 0;
}

public partial class LoginList
{
    public void SetAccount(string account)
    {
        logins[current].account = account;
    }

    public uint current = 0;
    public StdMap<uint, LoginInfo> logins = new(() => new LoginInfo());
}
