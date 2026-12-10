global using static Liberty.Client.RichTextEditWin_h;

namespace Liberty.Client;

public partial class RichTextEditChar : IClone<RichTextEditChar>
{
    public char ch;
    public TextRenderAttributes attributes = new();

    public RichTextEditChar Clone()
    {
        RichTextEditChar copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RichTextEditChar other)
    {
        ch = other.ch;
        attributes.CopyFrom(other.attributes);
    }
}

public partial class RichTextEditWin : RichTextWin, Event.Handler
{
    public virtual void on_focus()
    {
    }

    public virtual void on_unfocus()
    {
    }

    public RenderDisplayList get_prefix()
    {
        return prefix;
    }

    public RenderDisplayList get_style()
    {
        return style;
    }

    public bool has_text()
    {
        return text.get_element_count() != 0;
    }

    public void reset_text(string? value)
    {
        clear_text();
        set_text(value, in global::System.Runtime.CompilerServices.Unsafe.NullRef<RGBA>());
    }

    public int cursor;
    public int selectionStart;
    public int selectionEnd;
    public int unknown4A8;
    public bool cursorOn;
    public float blinkTime;
    public float blinkPeriod;
    public RGBA cursorColor = new();
    public float cursorScale;
    public bool passCancel;
    public StdVector<RichTextEditChar> chars = new(() => new RichTextEditChar());
    public TextRenderAttributes attributes = new();
    public RenderDisplayList prefix = new();
    public RenderDisplayList text = new();
    public int styleKeys;
    public bool useStyle;
    public RenderDisplayList style = new();
    public bool password;
    public int caseMode;
    public int maxLength;
    public StdSet<char> charSet = new();
    public char replacement;
    public bool whitelist;
    public bool imeEnabled;
}

public static partial class RichTextEditWin_h
{
    public const int RICHTEXT_CASE_NONE = 0;
    public const int RICHTEXT_CASE_UPPER = 1;
    public const int RICHTEXT_CASE_LOWER = 2;
    public const int RICHTEXTEDIT_CANCEL = 0xF003;
    public const int RICHTEXTEDIT_ENTER = 0xF004;
}
