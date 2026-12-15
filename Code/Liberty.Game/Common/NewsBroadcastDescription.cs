namespace Liberty.Game.Common;

public class NewsBroadcastDescription
{
    public NewsBroadcastDescription()
    {
        Clear();
    }

    public void Clear()
    {
        Base = BaseId.None;
        Breaking = false;
        Autoselect = false;
        Icon = NewsIcon.None;
        Category.Clear();
        Headline.Clear();
        Text.Clear();
        Logo = null;
        Audio = null;
    }

    public BaseId Base;
    public bool Breaking;
    public bool Autoselect;
    public NewsIcon Icon;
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
