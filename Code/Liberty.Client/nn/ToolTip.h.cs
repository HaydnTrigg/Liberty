
namespace Liberty.Client;

public partial class ToolTipInfo : global::System.IDisposable
{
    public ToolTipInfo()
    {
        clear();
    }

    public void clear()
    {
        ids = 0;
        id = -1;
        command = 0;
        text.assign(null);
        hasPos = false;
    }

    public int id;
    public uint ids;
    public WString text = new();
    public TextBlock block = new();
    public int command;
    public Vector pos;
    public Vector offset;
    public bool hasPos;

    protected virtual void Destruct()
    {
        block.Delete();
        text.Delete();
    }

    public void Delete() => Destruct();

    public void Dispose() => Delete();
}

public partial class ToolTip : TextWin
{
    public ToolTip()
    {
        init();
        visible = false;
        toolTipWindow = this;
    }

    public override bool hit_test(in Vector mouse)
    {
        return false;
    }

    public bool is_same(ToolTipInfo tip)
    {
        if (info.id != tip.id || info.hasPos != tip.hasPos)
        {
            return false;
        }
        return !info.hasPos || (info.pos.X == tip.pos.X && info.pos.Y == tip.pos.Y);
    }

    public new void hide()
    {
        visible = false;
        dismissed = false;
    }

    public float unknownEC;
    public float lineHeight;
    public ToolTipInfo info = new();
    public bool wasShown;
    public bool dismissed;
    public float delay;
    public float hoverTime;
    public bool requested;
    public float showDelay;
    public uint unknown16C;
}

public static partial class Globals
{
    public static ToolTip? toolTipWindow;
}
