namespace Liberty.Client.Interface;

public class RichTextWireButtonControl : WireButtonControl
{
    public RichTextWireButtonControl()
    {
        RichText = null;
    }

    public RichTextWindow? RichText;

    public ref RichTextWindow? RichTextReference => ref RichText;

    public void Initialize(string? sound, in Vector position, in Vector size, bool white, int toolTip, uint infocard, int command, int sides)
    {
        base.Initialize(sound, position, size, white, toolTip, command, sides);

        string text = Name;
        text += "Text";
        RichText = (RichTextWindow?)WindowManager.CreateWindow(text, "RichTextWin", this, null);
        if (RichText == null)
        {
            return;
        }

        RichText.SetPosition(new Vector(Offset.X - this.Size.X, Offset.Y + this.Size.Y, Offset.Z));
        RichText.SetSize(this.Size.X * 2, this.Size.Y * 2);
        RichText.SetAutoScrollBar(false);
        RichText.SetNoHit(true);
        RichText.SetVerticalAlign(BaseRichTextWindow.AlignCenter);
        if (infocard != 0)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Button)));
            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            global::Liberty.Client.Interface.RichText.ReadInfocard(infocard, list);
            RichText.Append(list);
            list.Delete();
        }
    }
}
