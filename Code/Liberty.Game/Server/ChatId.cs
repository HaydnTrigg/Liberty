namespace Liberty.Game.Server;

public struct ChatId
{
    public ChatId()
    {
        Id = 0;
        IsChannel = false;
    }

    public ChatId(uint client)
    {
        Id = (ushort)client;
        IsChannel = false;
    }

    public ChatId(ushort number, bool isChannel)
    {
        Id = number;
        IsChannel = isChannel;
    }

    public static bool operator ==(ChatId left, ChatId right)
    {
        return left.Value() == right.Value();
    }

    public override readonly bool Equals(object? value)
    {
        return value is ChatId other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return (int)Value();
    }

    public static bool operator !=(ChatId left, ChatId right)
    {
        return left.Value() != right.Value();
    }

    public static implicit operator ChatId(uint client) => new ChatId(client);

    public readonly uint Value()
    {
        return Id | ((uint)(IsChannel ? 1 : 0) << 16);
    }

    public ushort Id;

    public bool IsChannel;

    public static readonly ChatId Console = new(0, false);

    public static readonly ChatId Universe = new(0, true);

    public static readonly ChatId System = new(1, true);

    public static readonly ChatId Local = new(2, true);

    public static readonly ChatId Group = new(3, true);

    public static readonly ChatId GroupControl = new(4, true);
}
