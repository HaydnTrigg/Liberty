namespace Liberty.Game.Common;

public class NewsBroadcastDescription
{
    public NewsBroadcastDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Base = 0;
        Breaking = false;
        Autoselect = false;
        Icon = 0;
        Category.Clear();
        Headline.Clear();
        Text.Clear();
        Logo = null;
        Audio = null;
    }

    public uint Base;
    public bool Breaking;
    public bool Autoselect;
    public int Icon;
    public FormattedText Category = new();
    public FormattedText Headline = new();
    public FormattedText Text = new();
    public string? Logo;
    public string? Audio;

    protected virtual void Destruct()
    {
        Text.Delete();
        Headline.Delete();
        Category.Delete();
    }

    public void Delete() => Destruct();
}
