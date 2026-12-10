using static Liberty.Game.Common.CPlayerAccount_cpp;

namespace Liberty.Game.Common;

public partial class CPlayerAccount
{
    public CPlayerAccount()
    {
        accountName = null;
        accountNameSig = null;
    }

    protected virtual void Destruct()
    {
        TossHashes();
    }

    public void Delete() => Destruct();

    protected void TossHashes()
    {
        accountName = null;
        accountNameSig = null;
    }

    public bool LoadAccountFromStrings(string? name, string? sig)
    {
        TossHashes();
        accountName = new MD5Hash();
        accountNameSig = new MD5Hash();
        accountName.FromString(name);
        accountNameSig.FromString(sig);
        return true;
    }

    public bool LoadAccount()
    {
        TossHashes();
        accountName = new MD5Hash();
        accountNameSig = new MD5Hash();

        global::Microsoft.Win32.RegistryKey? key = global::Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ACCOUNT_KEY);
        if (key == null)
        {
            return false;
        }

        if (QueryString(key, "MPAccountName", 0x400) is string data)
        {
            accountName.FromString(data);
        }
        if (QueryString(key, "MPAccountNameSig", 0x400) is string data1)
        {
            accountNameSig.FromString(data1);
        }
        key.Dispose();
        return true;
    }

    public void GenerateAccount(string? data)
    {
        TossHashes();
        accountName = new MD5Hash();
        accountNameSig = new MD5Hash();
        if (!AddMachineData(accountName))
        {
            TossHashes();
            return;
        }
        if (data != null)
        {
            AddString(accountName, data);
        }
        accountName.CalcValue();
        AddString(accountNameSig, accountName.AsString());
        accountNameSig.CalcValue();
    }

    public bool VerifyAccount()
    {
        if (accountName == null || accountNameSig == null)
        {
            return false;
        }

        MD5Hash hash = new();
        AddString(hash, accountName.AsString());
        hash.CalcValue();
        return accountNameSig.Compare(hash);
    }

    public string? GetAccountNameChar()
    {
        return accountName != null ? accountName.AsString() : "";
    }

    public string? GetAccountNameSigChar()
    {
        return accountNameSig != null ? accountNameSig.AsString() : "";
    }

    public string GetAccountName()
    {
        return MakeWideString(accountName != null ? accountName.AsString() : "");
    }

    public string GetAccountNameSig()
    {
        return MakeWideString(accountNameSig != null ? accountNameSig.AsString() : "");
    }

    public string GetServerSignature(string? server)
    {
        if (accountNameSig == null)
        {
            return "";
        }

        MD5Hash hash = new();
        hash.FromString(server);

        global::System.Span<byte> mine = hash.GetStatePtr();
        global::System.ReadOnlySpan<byte> theirs = accountNameSig.GetStatePtr();
        for (int i = 0; i < 16; i++)
        {
            mine[i] ^= theirs[15 - i];
        }
        return MakeWideString(hash.AsString());
    }

    public static bool GenerateTextKey(ref string key)
    {
        MD5Hash raw = new();
        if (!AddMachineData(raw))
        {
            return false;
        }
        if (g_dwAccountIndex != 0)
        {
            raw.AddData(global::System.BitConverter.GetBytes(g_dwAccountIndex));
        }
        raw.CalcValue();

        string rawKey = raw.AsString();
        global::System.Diagnostics.Debug.Write(CFormat.Sprintf("Raw key: %s\n", rawKey));

        MD5Hash verify = new();
        global::System.Diagnostics.Debug.Write(CFormat.Sprintf("Raw key length: %d\n", rawKey.Length));
        AddString(verify, rawKey);
        verify.CalcValue();

        key = rawKey;
        key += "-";

        string hash = verify.AsString();
        global::System.Diagnostics.Debug.Write(CFormat.Sprintf("Verify hash: %s\n", hash));
        key += hash.Substring(hash.Length - KEY_CHECK_LENGTH);
        return true;
    }

    public static bool SetTextKey(ref string key)
    {
        global::System.Diagnostics.Debug.Write(CFormat.Sprintf("Key length: %d\n", KEY_TEXT_LENGTH));
        if (!IsKeyValid(key))
        {
            return false;
        }

        global::Microsoft.Win32.RegistryKey? regKey = global::Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ACCOUNT_KEY, writable: true);
        if (regKey == null)
        {
            return false;
        }

        regKey.SetValue("InstallKey", key, global::Microsoft.Win32.RegistryValueKind.String);

        MD5Hash name = new();
        AddString(name, key);
        name.CalcValue();
        string nameString = name.AsString();
        regKey.SetValue("MPAccountName", nameString, global::Microsoft.Win32.RegistryValueKind.String);

        MD5Hash sig = new();
        AddString(sig, nameString);
        sig.CalcValue();
        string sigString = sig.AsString();
        regKey.SetValue("MPAccountNameSig", sigString, global::Microsoft.Win32.RegistryValueKind.String);

        regKey.Dispose();
        return true;
    }

    public static bool GetTextKey(ref string key)
    {
        global::Microsoft.Win32.RegistryKey? regKey = global::Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ACCOUNT_KEY);
        bool result = false;
        if (regKey != null)
        {
            if (QueryString(regKey, "InstallKey", KEY_TEXT_LENGTH + 1 + KEY_CHECK_LENGTH + 2) is string value &&
                IsKeyValid(value))
            {
                key = value;
                result = true;
            }
            regKey.Dispose();
        }
        return result;
    }

    public static void SetAcctIndex(uint arg0)
    {
    }
}

internal static partial class CPlayerAccount_cpp
{
    internal const string ACCOUNT_KEY = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";

    internal const int KEY_TEXT_LENGTH = 0x23;
    internal const int KEY_CHECK_LENGTH = 4;

    internal static bool IsKeyValid(string? key)
    {
        byte[] bytes = CRuntime.Ansi(key!);
        if (bytes.Length != KEY_TEXT_LENGTH + 1 + KEY_CHECK_LENGTH)
        {
            return false;
        }

        MD5Hash hash = new();
        hash.AddData(global::System.MemoryExtensions.AsSpan(bytes, 0, KEY_TEXT_LENGTH));
        hash.CalcValue();

        string check = hash.AsString();
        return CRuntime.StrCmp(check.Substring(check.Length - KEY_CHECK_LENGTH),
            CRuntime.FromAnsi(global::System.MemoryExtensions.AsSpan(bytes, KEY_TEXT_LENGTH + 1))) == 0;
    }

    internal static string? QueryString(global::Microsoft.Win32.RegistryKey key, string name, int size)
    {
        return key.GetValue(name) is string text && text.Length < size ? text : null;
    }

    internal static void AddString(MD5Hash hash, string? text)
    {
        hash.AddData(CRuntime.Ansi(text));
    }

    internal static bool AddMachineData(MD5Hash hash)
    {
        global::Microsoft.Win32.RegistryKey? key9x = global::Microsoft.Win32.Registry.LocalMachine.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\");
        global::Microsoft.Win32.RegistryKey? keyNT = global::Microsoft.Win32.Registry.LocalMachine.OpenSubKey("Software\\Microsoft\\Windows NT\\CurrentVersion\\");

        byte[] id = new byte[0x400];
        uint size = (uint)id.Length;
        bool found = false;
        if (key9x != null)
        {
            if (key9x.GetValue("DigitalProductId") is byte[] value && value.Length <= size)
            {
                value.CopyTo(id, 0);
                size = (uint)value.Length;
                found = true;
            }
            key9x.Dispose();
        }
        if (keyNT != null)
        {
            if (!found && keyNT.GetValue("DigitalProductId") is byte[] value && value.Length <= size)
            {
                value.CopyTo(id, 0);
                size = (uint)value.Length;
                found = true;
            }
            keyNT.Dispose();
        }
        if (!found)
        {
            global::System.Guid.NewGuid().ToByteArray().CopyTo(id, 0);
            size = 16;
        }
        hash.AddData(global::System.MemoryExtensions.AsSpan(id, 0, (int)size));

        string user = global::System.Environment.UserName;
        bool gotUser = true;
        if (!gotUser)
        {
            user = CFormat.Sprintf("%lu", CRuntime.GetTickCount());
        }
        AddString(hash, user);
        return true;
    }

    internal static string MakeWideString(string? text)
    {
        string result = "";
        byte[] bytes = CRuntime.Ansi(text);
        for (int c = 0; c < bytes.Length && bytes[c] != 0; c++)
        {
            result += (char)bytes[c];
        }
        return result;
    }
}
