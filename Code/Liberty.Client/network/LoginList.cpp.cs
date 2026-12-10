
namespace Liberty.Client;
using static Liberty.Client.LoginList_cpp;

public partial class LoginList
{
    public bool Load()
    {
        logins.clear();

        RegKeyStack keys = new RegKeyStack();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.open(registryKey, 0x20019) != null)
        {
            int id = 0;
            for (int i = 1; keys.open(CFormat.Sprintf("MP\\Logins\\Login%d", i), 0x20019) != null; i++)
            {
                keys.get_int("id", ref id);
                LoginInfo login = logins[(uint)id];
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

        return true;
    }

    public bool Save()
    {
        RegKeyStack keys = new RegKeyStack();
        keys.set_root(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.create(registryKey) != null && keys.create("MP\\Logins") != null)
        {
            int i = 1;
            foreach (ref var entry in logins)
            {
                uint id = entry.first;
                LoginInfo login = entry.second;
                if (keys.create(CFormat.Sprintf("Login%d", i)) != null)
                {
                    keys.set_int("id", (int)id);
                    WriteHexString(keys, login.account, "account");
                    WriteHexString(keys, login.password, "password");
                    keys.set_int("time", login.time);
                    keys.close_top();
                }
                i++;
            }

            while (keys.remove(CFormat.Sprintf("Login%d", i)))
            {
                i++;
            }
            keys.close_top();
        }
        keys.close();

        return true;
    }

    public LoginInfo Get(uint id)
    {
        return logins[id];
    }

    public bool Has(uint id)
    {
        return logins.find(id) != logins.end();
    }

    public void SetTime(int time)
    {
        logins[current].time = time;
    }

    public int GetTime(uint id)
    {
        var it = logins.find(id);
        return it != logins.end() ? it.Value.second.time : 0;
    }
}

internal static partial class LoginList_cpp
{
    internal static bool ReadHexString(RegKeyStack keys, ref string value, string? name)
    {
        int size = keys.get_string_size(name);
        if (size == -1)
        {
            return false;
        }

        string text = "";
        if (keys.get_string(name, ref text, (uint)size) != size)
        {
            return false;
        }

        string wide = "";
        HexToWide(text, ref wide);
        value = Text.FromWide(wide);
        return true;
    }

    internal static void WriteHexString(RegKeyStack keys, string value, string? name)
    {
        string text = "";
        WideToHex(value, ref text);
        keys.set_string(name, text);
    }
}
