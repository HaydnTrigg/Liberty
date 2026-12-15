using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Common;

public class WString
{
    public WString()
    {
        Value = null;
        Capacity = 0;
    }

    public WString(string? text)
    {
        Value = null;
        Capacity = 0;
        Assign(text);
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void CopyFrom(WString other)
    {
        Assign(other.Value);
    }

    public void CopyFrom(string? text)
    {
        Assign(text);
    }

    public void Destroy()
    {
        if (Value != null)
        {
            Value = null;
            Capacity = 0;
        }
    }

    public void Clear()
    {
        if (Value != null && Value.Length != 0)
            Value = "";
    }

    public void Reserve(uint count)
    {
        if (count > Capacity)
        {
            if (Value == null)
                Value = "";
            Capacity = count;
        }
    }

    [MemberNotNullWhen(false, nameof(Value))]
    public bool Empty()
    {
        return Value == null || Value.Length == 0;
    }

    public string RequiredText => Value ?? throw new global::System.InvalidOperationException("The string has no text.");

    public new string? ToString()
    {
        return Value;
    }

    public uint Length()
    {
        return Value != null ? (uint)Value.Length : 0;
    }

    public void Append(string text)
    {
        uint count = (uint)text.Length;
        if (count > 0)
        {
            uint start = Length();
            Reserve(start + count + 1);
            Value += text;
        }
    }

    public void AddAssign(string text)
    {
        Append(text);
    }

    public bool NotEqual(string? text)
    {
        if (ReferenceEquals(Value, text))
            return false;
        return (text ?? "") != (Value ?? "");
    }

    public void Assign(string? text, uint length = ~0u)
    {
        if (text != null)
        {
            if (length == ~0u)
                length = (uint)text.Length;
            Reserve(length + 1);
            Value = length < (uint)text.Length ? text.Substring(0, (int)length) : text;
        }
        else
            Clear();
    }

    public string? Value;

    public uint Capacity;

    public static void AssignResource(WString text, StringId id)
    {
        string buffer = "";
        int length = ResourceStrings.Load(id, ref buffer, 4096);
        if (length == 0)
            text.Assign("IDS?");
        else
            text.Assign(buffer, (uint)length);
    }
}
