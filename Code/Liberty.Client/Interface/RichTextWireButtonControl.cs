using System;
using Liberty.Game.Common;

namespace Liberty.Client.Interface;

public class RichTextWireButtonControl : WireButtonControl
{
    public RichTextWireButtonControl()
    {
        RichText = null;
    }

    public RichTextWindow? RichText;

    public RichTextWindow RequiredRichText => RichText ?? throw new InvalidOperationException("The button has no text window.");

    public ref RichTextWindow? RichTextReference => ref RichText;

    public void Initialize(string? sound, in Vector position, in Vector size, bool white, StringId toolTip, StringId infocard, UserCommand command, FrameSides? sides = null)
    {
        base.Initialize(sound, position, size, white, toolTip, command, sides);

        string? text = Name;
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
        RichText.SetVerticalAlign(RichTextAlignment.Center);
        if (infocard != StringId.None)
        {
            RenderDisplayList list = new();
            list.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Button)));
            list.Nodes.Add(new RdlEntry(new JustifyNode(TextJustify.Center)));
            global::Liberty.Client.Interface.RichText.ReadInfocard(infocard, list);
            RichText.Append(list);
            list.Delete();
        }
    }
}
