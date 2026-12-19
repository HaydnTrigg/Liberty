using System;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class ToolTipInfo : IDisposable
{
    public ToolTipInfo() => Clear();

    public void Clear()
    {
        TextId = StringId.None;
        Id = -1;
        Command = UserCommand.None;
        Text.Assign(null);
        HasPosition = false;
    }

    public int Id;

    public StringId TextId;

    public readonly WString Text = new();

    public readonly TextBlock Block = new();

    public UserCommand Command;

    public Vector Position;

    public Vector Offset;

    public bool HasPosition;

    public virtual void Delete()
    {
        Block.Delete();
        Text.Delete();
    }

    public void Dispose() => Delete();
}
