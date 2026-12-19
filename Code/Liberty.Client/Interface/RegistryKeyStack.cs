using System;
using System.IO;
using System.Security;
using Liberty.Files.Ini;
using Microsoft.Win32;

namespace Liberty.Client.Interface;

public class RegistryKeyStack : IDisposable
{
    public const int MaxKeys = 32;

    public RegistryKeyStack() => Count = 0;

    public virtual void Delete() => Close();

    public void Dispose() => Delete();

    public void SetRoot(RegistryKey? root)
    {
        Close();
        Push(root);
    }

    public RegistryKey? Top()
    {
        if (Count > 0)
        {
            return Keys[Count - 1];
        }
        return null;
    }

    public void Push(RegistryKey? key) => Keys[Count++] = key;

    public RegistryKey? Pop()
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

    public RegistryKey? Open(string? name)
    {
        if (Top() is not { } parent)
        {
            return null;
        }
        if (Count >= MaxKeys)
        {
            return null;
        }

        if (parent.OpenSubKey(name ?? "") is { } key)
        {
            Push(key);
            return key;
        }
        return null;
    }

    public RegistryKey? Create(string? name)
    {
        if (Top() is not { } parent)
        {
            return null;
        }
        if (Count >= MaxKeys)
        {
            return null;
        }

        if (parent.CreateSubKey(name ?? "", writable: true) is { } key)
        {
            Push(key);
            return key;
        }
        return null;
    }

    public bool Remove(string? name)
    {
        if (Top() is not { } parent)
        {
            return false;
        }
        try
        {
            parent.DeleteSubKey(name ?? "", throwOnMissingSubKey: true);
            return true;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or
            UnauthorizedAccessException or IOException or SecurityException)
        {
            return false;
        }
    }

    public int GetStringSize(string? name)
    {
        RegistryKey? key = Top();
        if (key == null || key.GetValue(name) is not string text)
        {
            return -1;
        }
        if (key.GetValueKind(name) != RegistryValueKind.String)
        {
            return -1;
        }
        return text.Length + 1;
    }

    public int GetString(string? name, ref string buffer, uint size)
    {
        RegistryKey? key = Top();
        if (key == null || key.GetValue(name) is not string text)
        {
            return -1;
        }
        if (key.GetValueKind(name) != RegistryValueKind.String)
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
        if (Top() is not { } key)
        {
            return false;
        }
        if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is not { } data)
        {
            return false;
        }
        RegistryValueKind type = key.GetValueKind(name);
        if (type == RegistryValueKind.DWord)
        {
            value = (int)data;
        }
        else if (type == RegistryValueKind.String)
        {
            string text = (string)data;
            if (text.Length + 1 > Size)
            {
                return false;
            }
            value = Numbers.ParseClampedInt(text);
        }
        else
        {
            return false;
        }
        return true;
    }

    public void SetString(string? name, string value) => Top()?.SetValue(name, value, RegistryValueKind.String);

    public void SetInt(string? name, int value) => Top()?.SetValue(name, value, RegistryValueKind.DWord);

    public int Count;

    public readonly RegistryKey?[] Keys = new RegistryKey?[MaxKeys];
}
