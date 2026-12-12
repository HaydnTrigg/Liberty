using System.Collections.Generic;
using Liberty.Client.Interface;

namespace Liberty.Client.Network;

public class LoginList
{
    private const uint KeyRead = 0x20019;

    public void SetAccount(string account)
    {
        Login(Current).Account = account;
    }

    public uint Current = 0;
    public SortedDictionary<uint, LoginInfo> Logins = new();

    public void Load()
    {
        Logins.Clear();

        RegistryKeyStack keys = new RegistryKeyStack();
        keys.SetRoot(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.Open(ClientConfig.RegistryKey, KeyRead) != null)
        {
            int id = 0;
            for (int loginNumber = 1; keys.Open($"MP\\Logins\\Login{loginNumber}", KeyRead) != null; loginNumber++)
            {
                keys.GetInt("id", ref id);
                LoginInfo login = Login((uint)id);
                ReadHexString(keys, ref login.Account, "account");
                ReadHexString(keys, ref login.Password, "password");

                int time = 0;
                if (keys.GetInt("time", ref time))
                {
                    login.LastLoginTime = time;
                }
                else
                {
                    login.LastLoginTime = 0;
                }

                keys.CloseTop();
            }
            keys.CloseTop();
        }
        keys.Close();
    }

    public void Save()
    {
        RegistryKeyStack keys = new RegistryKeyStack();
        keys.SetRoot(global::Microsoft.Win32.Registry.CurrentUser);
        if (keys.Create(ClientConfig.RegistryKey) != null && keys.Create("MP\\Logins") != null)
        {
            int loginNumber = 1;
            foreach ((uint id, LoginInfo login) in Logins)
            {
                if (keys.Create($"Login{loginNumber}") != null)
                {
                    keys.SetInt("id", (int)id);
                    WriteHexString(keys, login.Account, "account");
                    WriteHexString(keys, login.Password, "password");
                    keys.SetInt("time", login.LastLoginTime);
                    keys.CloseTop();
                }
                loginNumber++;
            }

            while (keys.Remove($"Login{loginNumber}"))
            {
                loginNumber++;
            }
            keys.CloseTop();
        }
        keys.Close();
    }

    public bool Has(uint id)
    {
        return Logins.ContainsKey(id);
    }

    public void SetTime(int time)
    {
        Login(Current).LastLoginTime = time;
    }

    public int GetTime(uint id)
    {
        return Logins.TryGetValue(id, out LoginInfo? login) ? login.LastLoginTime : 0;
    }

    private LoginInfo Login(uint id)
    {
        if (!Logins.TryGetValue(id, out LoginInfo? login))
        {
            login = new LoginInfo();
            Logins.Add(id, login);
        }
        return login;
    }

    internal static void ReadHexString(RegistryKeyStack keys, ref string value, string? name)
    {
        int size = keys.GetStringSize(name);
        if (size == -1)
        {
            return;
        }

        string text = "";
        if (keys.GetString(name, ref text, (uint)size) != size)
        {
            return;
        }

        string wide = "";
        TextConversions.FromHex(text, ref wide);
        value = Text.BeforeNul(wide);
    }

    internal static void WriteHexString(RegistryKeyStack keys, string value, string? name)
    {
        string text = "";
        TextConversions.ToHex(value, ref text);
        keys.SetString(name, text);
    }
}
