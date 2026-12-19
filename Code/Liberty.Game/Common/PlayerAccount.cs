using System;
using System.Diagnostics;
using System.Text;
using Microsoft.Win32;

namespace Liberty.Game.Common;

public class PlayerAccount
{
    public MD5Hash? AccountName;
    public MD5Hash? AccountNameSignature;

    protected void TossHashes()
    {
        AccountName = null;
        AccountNameSignature = null;
    }

    public void LoadAccountFromStrings(string name, string signature)
    {
        TossHashes();
        AccountName = new MD5Hash();
        AccountNameSignature = new MD5Hash();
        AccountName.FromString(name);
        AccountNameSignature.FromString(signature);
    }

    public bool LoadAccount()
    {
        TossHashes();
        AccountName = new MD5Hash();
        AccountNameSignature = new MD5Hash();

        RegistryKey? key = Registry.CurrentUser.OpenSubKey(RegistryKeyName);
        if (key == null)
        {
            return false;
        }

        if (QueryString(key, "MPAccountName", RegistryTextCapacity) is string nameText)
        {
            AccountName.FromString(nameText);
        }
        if (QueryString(key, "MPAccountNameSig", RegistryTextCapacity) is string signatureText)
        {
            AccountNameSignature.FromString(signatureText);
        }
        key.Dispose();
        return true;
    }

    public void GenerateAccount(string? salt)
    {
        TossHashes();
        AccountName = new MD5Hash();
        AccountNameSignature = new MD5Hash();
        if (!AddMachineData(AccountName))
        {
            TossHashes();
            return;
        }
        if (salt != null)
        {
            AddString(AccountName, salt);
        }
        AccountName.ComputeValue();
        AddString(AccountNameSignature, AccountName.AsString());
        AccountNameSignature.ComputeValue();
    }

    public bool VerifyAccount()
    {
        if (AccountName == null || AccountNameSignature == null)
        {
            return false;
        }

        MD5Hash hash = new();
        AddString(hash, AccountName.AsString());
        hash.ComputeValue();
        return AccountNameSignature.HasSameState(hash);
    }

    public string? GetAccountNameString()
    {
        return AccountName != null ? AccountName.AsString() : "";
    }

    public string? GetAccountNameSignatureString()
    {
        return AccountNameSignature != null ? AccountNameSignature.AsString() : "";
    }

    public string GetServerSignature(string server)
    {
        if (AccountNameSignature == null)
        {
            return "";
        }

        MD5Hash hash = new();
        hash.FromString(server);

        hash.XorReversed(AccountNameSignature);
        return hash.AsString();
    }

    public static bool GenerateTextKey(ref string key)
    {
        MD5Hash machineHash = new();
        if (!AddMachineData(machineHash))
        {
            return false;
        }
        machineHash.ComputeValue();

        string rawKey = machineHash.AsString();
        Debug.Write($"Raw key: {rawKey}\n");

        MD5Hash checkHash = new();
        Debug.Write($"Raw key length: {rawKey.Length}\n");
        AddString(checkHash, rawKey);
        checkHash.ComputeValue();

        key = rawKey;
        key += "-";

        string hash = checkHash.AsString();
        Debug.Write($"Verify hash: {hash}\n");
        key += hash.Substring(hash.Length - KeyCheckLength);
        return true;
    }

    public static bool SetTextKey(ref string key)
    {
        Debug.Write($"Key length: {KeyTextLength}\n");
        if (!IsKeyValid(key))
        {
            return false;
        }

        RegistryKey? registryKey = Registry.CurrentUser.CreateSubKey(RegistryKeyName, writable: true);
        if (registryKey == null)
        {
            return false;
        }

        registryKey.SetValue("InstallKey", key, RegistryValueKind.String);

        MD5Hash name = new();
        AddString(name, key);
        name.ComputeValue();
        string nameString = name.AsString();
        registryKey.SetValue("MPAccountName", nameString, RegistryValueKind.String);

        MD5Hash signature = new();
        AddString(signature, nameString);
        signature.ComputeValue();
        string signatureString = signature.AsString();
        registryKey.SetValue("MPAccountNameSig", signatureString, RegistryValueKind.String);

        registryKey.Dispose();
        return true;
    }

    internal const string RegistryKeyName = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";

    internal const int KeyTextLength = 0x23;

    internal const int KeyCheckLength = 4;

    private const int RegistryTextCapacity = 0x400;

    internal static bool IsKeyValid(string key)
    {
        if (key.Length != PlayerAccount.KeyTextLength + 1 + PlayerAccount.KeyCheckLength)
        {
            return false;
        }

        MD5Hash hash = new();
        AddString(hash, key[..PlayerAccount.KeyTextLength]);
        hash.ComputeValue();

        string check = hash.AsString();
        return check[^PlayerAccount.KeyCheckLength..] == key[(PlayerAccount.KeyTextLength + 1)..];
    }

    internal static string? QueryString(RegistryKey key, string name, int size)
    {
        return key.GetValue(name) is string text && text.Length < size ? text : null;
    }

    internal static void AddString(MD5Hash hash, string text)
    {
        hash.AddData(Encoding.Latin1.GetBytes(text));
    }

    internal static bool AddMachineData(MD5Hash hash)
    {
        RegistryKey? key9x = Registry.LocalMachine.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\");
        RegistryKey? keyNT = Registry.LocalMachine.OpenSubKey("Software\\Microsoft\\Windows NT\\CurrentVersion\\");

        byte[] productId = new byte[0x400];
        uint size = (uint)productId.Length;
        bool found = false;
        if (key9x != null)
        {
            if (key9x.GetValue("DigitalProductId") is byte[] value && value.Length <= size)
            {
                value.CopyTo(productId, 0);
                size = (uint)value.Length;
                found = true;
            }
            key9x.Dispose();
        }
        if (keyNT != null)
        {
            if (!found && keyNT.GetValue("DigitalProductId") is byte[] value && value.Length <= size)
            {
                value.CopyTo(productId, 0);
                size = (uint)value.Length;
                found = true;
            }
            keyNT.Dispose();
        }
        if (!found)
        {
            Guid.NewGuid().ToByteArray().CopyTo(productId, 0);
            size = 16;
        }
        hash.AddData(MemoryExtensions.AsSpan(productId, 0, (int)size));

        PlayerAccount.AddString(hash, Environment.UserName);
        return true;
    }
}
