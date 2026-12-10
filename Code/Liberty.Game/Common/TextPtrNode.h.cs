
namespace Liberty.Game.Common;

public partial class TextPtrNode : RDLNode
{
    public override void Update(float delta)
    {
    }

    public string? get_text()
    {
        return text;
    }

    public int get_text_length()
    {
        return length;
    }

    public override TextPtrNode? ToTextPtrNode()
    {
        return this;
    }

    private string? text;
    private int length;
}
