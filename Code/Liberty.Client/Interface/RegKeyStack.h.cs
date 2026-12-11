global using static Liberty.Client.RegKeyStack_h;

namespace Liberty.Client;

public static partial class RegKeyStack_h
{
    public const uint KEY_READ = 0x20019;
    public const uint KEY_WRITE = 0x20006;
}

public partial class RegKeyStack : global::System.IDisposable
{
    public const int MAX_KEYS = 32;

    public RegKeyStack()
    {
        count = 0;
    }

    protected virtual void Destruct()
    {
        close();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();

    public void set_root(global::Microsoft.Win32.RegistryKey? root)
    {
        close();
        push(root);
    }

    public global::Microsoft.Win32.RegistryKey? top()
    {
        if (count > 0)
        {
            return keys[count - 1];
        }
        return null;
    }

    public void push(global::Microsoft.Win32.RegistryKey? key)
    {
        keys[count++] = key;
    }

    public global::Microsoft.Win32.RegistryKey? pop()
    {
        if (count > 0)
        {
            return keys[--count];
        }
        return null;
    }

    public void close_top()
    {
        if (count > 0)
        {
            pop()?.Dispose();
        }
    }

    public void close()
    {
        while (count > 0)
        {
            pop()?.Dispose();
        }
    }

    public global::Microsoft.Win32.RegistryKey? open(string? name, uint access)
    {
        global::Microsoft.Win32.RegistryKey? parent = top();
        if (parent == null)
        {
            return null;
        }
        if (count >= MAX_KEYS)
        {
            return null;
        }

        global::Microsoft.Win32.RegistryKey? key = parent.OpenSubKey(name ?? "", (access & KEY_WRITE) == KEY_WRITE);
        if (key != null)
        {
            push(key);
            return key;
        }
        return null;
    }

    public global::Microsoft.Win32.RegistryKey? create(string? name)
    {
        global::Microsoft.Win32.RegistryKey? parent = top();
        if (parent == null)
        {
            return null;
        }
        if (count >= MAX_KEYS)
        {
            return null;
        }

        global::Microsoft.Win32.RegistryKey? key = parent.CreateSubKey(name ?? "", writable: true);
        if (key != null)
        {
            push(key);
            return key;
        }
        return null;
    }

    public bool remove(string? name)
    {
        global::Microsoft.Win32.RegistryKey? parent = top();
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

    public int get_string_size(string? name)
    {
        global::Microsoft.Win32.RegistryKey? key = top();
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

    public int get_string(string? name, ref string buffer, uint size)
    {
        global::Microsoft.Win32.RegistryKey? key = top();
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

    public bool get_int(string? name, ref int value)
    {
        const int size = 32 - 1;
        global::Microsoft.Win32.RegistryKey? key = top();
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
            if (text.Length + 1 > size)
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

    public void set_string(string? name, string? value)
    {
        top()?.SetValue(name, value!, global::Microsoft.Win32.RegistryValueKind.String);
    }

    public void set_int(string? name, int value)
    {
        top()?.SetValue(name, value, global::Microsoft.Win32.RegistryValueKind.DWord);
    }

    public int count;
    public global::Microsoft.Win32.RegistryKey?[] keys = new global::Microsoft.Win32.RegistryKey?[MAX_KEYS];
}
