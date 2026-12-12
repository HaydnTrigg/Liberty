namespace Liberty.Client.Interface;

public class RegistryKeyStack : global::System.IDisposable
{
    public const int MaxKeys = 32;

    public RegistryKeyStack()
    {
        Count = 0;
    }

    protected virtual void Destruct()
    {
        Close();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public void SetRoot(global::Microsoft.Win32.RegistryKey? root)
    {
        Close();
        Push(root);
    }

    public global::Microsoft.Win32.RegistryKey? Top()
    {
        if (Count > 0)
        {
            return Keys[Count - 1];
        }
        return null;
    }

    public void Push(global::Microsoft.Win32.RegistryKey? key)
    {
        Keys[Count++] = key;
    }

    public global::Microsoft.Win32.RegistryKey? Pop()
    {
        if (Count > 0)
        {
            return Keys[--Count];
        }
        return null;
    }

    public void CloseTop()
    {
        if (Count > 0)
        {
            Pop()?.Dispose();
        }
    }

    public void Close()
    {
        while (Count > 0)
        {
            Pop()?.Dispose();
        }
    }

    public global::Microsoft.Win32.RegistryKey? Open(string? name, uint access)
    {
        global::Microsoft.Win32.RegistryKey? parent = Top();
        if (parent == null)
        {
            return null;
        }
        if (Count >= MaxKeys)
        {
            return null;
        }

        global::Microsoft.Win32.RegistryKey? key = parent.OpenSubKey(name ?? "", (access & KeyWrite) == KeyWrite);
        if (key != null)
        {
            Push(key);
            return key;
        }
        return null;
    }

    public global::Microsoft.Win32.RegistryKey? Create(string? name)
    {
        global::Microsoft.Win32.RegistryKey? parent = Top();
        if (parent == null)
        {
            return null;
        }
        if (Count >= MaxKeys)
        {
            return null;
        }

        global::Microsoft.Win32.RegistryKey? key = parent.CreateSubKey(name ?? "", writable: true);
        if (key != null)
        {
            Push(key);
            return key;
        }
        return null;
    }

    public bool Remove(string? name)
    {
        global::Microsoft.Win32.RegistryKey? parent = Top();
        if (parent == null)
        {
            return false;
        }
        try
        {
            parent.DeleteSubKey(name ?? "", throwOnMissingSubKey: true);
            return true;
        }
        catch (global::System.Exception exception) when (exception is global::System.ArgumentException or global::System.InvalidOperationException or
            global::System.UnauthorizedAccessException or global::System.IO.IOException or global::System.Security.SecurityException)
        {
            return false;
        }
    }

    public int GetStringSize(string? name)
    {
        global::Microsoft.Win32.RegistryKey? key = Top();
        if (key == null || key.GetValue(name) is not string text)
        {
            return -1;
        }
        if (key.GetValueKind(name) != global::Microsoft.Win32.RegistryValueKind.String)
        {
            return -1;
        }
        return text.Length + 1;
    }

    public int GetString(string? name, ref string buffer, uint size)
    {
        global::Microsoft.Win32.RegistryKey? key = Top();
        if (key == null || key.GetValue(name) is not string text)
        {
            return -1;
        }
        if (key.GetValueKind(name) != global::Microsoft.Win32.RegistryValueKind.String)
        {
            return -1;
        }
        if ((uint)text.Length + 1 > size)
        {
            return -1;
        }
        buffer = text;
        return text.Length + 1;
    }

    public bool GetInt(string? name, ref int value)
    {
        const int Size = 32 - 1;
        global::Microsoft.Win32.RegistryKey? key = Top();
        if (key == null)
        {
            return false;
        }
        object? data = key.GetValue(name, null, global::Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (data == null)
        {
            return false;
        }
        global::Microsoft.Win32.RegistryValueKind type = key.GetValueKind(name);
        if (type == global::Microsoft.Win32.RegistryValueKind.DWord)
        {
            value = (int)data;
        }
        else if (type == global::Microsoft.Win32.RegistryValueKind.String)
        {
            string text = (string)data;
            if (text.Length + 1 > Size)
            {
                return false;
            }
            value = LeadingNumber.Integer(text);
        }
        else
        {
            return false;
        }
        return true;
    }

    public void SetString(string? name, string? value)
    {
        Top()?.SetValue(name, value!, global::Microsoft.Win32.RegistryValueKind.String);
    }

    public void SetInt(string? name, int value)
    {
        Top()?.SetValue(name, value, global::Microsoft.Win32.RegistryValueKind.DWord);
    }

    public int Count;

    public global::Microsoft.Win32.RegistryKey?[] Keys = new global::Microsoft.Win32.RegistryKey?[MaxKeys];

    public const uint KeyRead = 0x20019;

    public const uint KeyWrite = 0x20006;
}
