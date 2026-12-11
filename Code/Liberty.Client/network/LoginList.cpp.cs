
namespace Liberty.Client;
using static Liberty.Client.LoginList_cpp;

public partial class LoginList
{
    public void Load()
    {
        logins.Clear();

        RegKeyStack keys = new RegKeyStack();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.open(registryKey, 0x20019) != null)
        {
            int id = 0;
            for (int i = 1; keys.open($"MP\\Logins\\Login{i}", 0x20019) != null; i++)
            {
                keys.get_int("id", ref id);
                LoginInfo login = Login((uint)id);
                ReadHexString(keys, ref login.account, "account");
                ReadHexString(keys, ref login.password, "password");

                int time = 0;
                if (keys.get_int("time", ref time))
                {
                    login.time = time;
                }
                else
                {
                    login.time = 0;
                }

                keys.close_top();
            }
            keys.close_top();
        }
        keys.close();
    }

    public void Save()
    {
        RegKeyStack keys = new RegKeyStack();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.create(registryKey) != null && keys.create("MP\\Logins") != null)
        {
            int i = 1;
            foreach ((uint id, LoginInfo login) in logins)
            {
                if (keys.create($"Login{i}") != null)
                {
                    keys.set_int("id", (int)id);
                    WriteHexString(keys, login.account, "account");
                    WriteHexString(keys, login.password, "password");
                    keys.set_int("time", login.time);
                    keys.close_top();
                }
                i++;
            }

            while (keys.remove($"Login{i}"))
            {
                i++;
            }
            keys.close_top();
        }
        keys.close();
    }

    public bool Has(uint id)
    {
        return logins.ContainsKey(id);
    }

    public void SetTime(int time)
    {
        Login(current).time = time;
    }

    public int GetTime(uint id)
    {
        return logins.TryGetValue(id, out LoginInfo? login) ? login.time : 0;
    }

    private LoginInfo Login(uint id)
    {
        if (!logins.TryGetValue(id, out LoginInfo? login))
        {
            login = new LoginInfo();
            logins.Add(id, login);
        }
        return login;
    }
}

internal static partial class LoginList_cpp
{
    internal static void ReadHexString(RegKeyStack keys, ref string value, string? name)
    {
        int size = keys.get_string_size(name);
        if (size == -1)
        {
            return;
        }

        string text = "";
        if (keys.get_string(name, ref text, (uint)size) != size)
        {
            return;
        }

        string wide = "";
        HexToWide(text, ref wide);
        value = Text.BeforeNul(wide);
    }

    internal static void WriteHexString(RegKeyStack keys, string value, string? name)
    {
        string text = "";
        WideToHex(value, ref text);
        keys.set_string(name, text);
    }
}
