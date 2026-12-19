namespace Liberty.Client.Interface;

public class RichTextEditCharacter
{
    public char Character;

    public readonly TextRenderAttributes Attributes = new();

    public RichTextEditCharacter Clone()
    {
        RichTextEditCharacter copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(RichTextEditCharacter other)
    {
        Character = other.Character;
        Attributes.CopyFrom(other.Attributes);
    }
}
