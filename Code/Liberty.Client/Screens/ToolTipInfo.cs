using Liberty.Client.Common;

using Liberty.Client.Interface;
namespace Liberty.Client.Screens;

public class ToolTipInfo : global::System.IDisposable
{
    public ToolTipInfo()
    {
        Clear();
    }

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

    public WString Text = new();

    public TextBlock Block = new();

    public UserCommand Command;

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
