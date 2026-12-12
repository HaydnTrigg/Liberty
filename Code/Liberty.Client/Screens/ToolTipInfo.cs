using Liberty.Client.Common;

namespace Liberty.Client.Screens;

public class ToolTipInfo : global::System.IDisposable
{
    public ToolTipInfo()
    {
        Clear();
    }

    public void Clear()
    {
        TextId = 0;
        Id = -1;
        Command = 0;
        Text.Assign(null);
        HasPosition = false;
    }

    public int Id;

    public uint TextId;

    public WString Text = new();

    public TextBlock Block = new();

    public int Command;

    public Vector Position;

    public Vector Offset;

    public bool HasPosition;

    protected virtual void Destruct()
    {
        Block.Delete();
        Text.Delete();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();
}
