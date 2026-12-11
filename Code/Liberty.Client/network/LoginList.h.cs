using System.Collections.Generic;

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
        Login(current).account = account;
    }

    public uint current = 0;
    public SortedDictionary<uint, LoginInfo> logins = new();
}
