namespace Liberty.Game.Common;

public class NewsBroadcastProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0xFFFFFFFF;
    public BaseId Base = BaseId.None;
    public bool Breaking = false;
    public bool Autoselect = false;
    public NewsIcon Icon = NewsIcon.None;
    public FormattedText Category = new();
    public FormattedText Headline = new();
    public FormattedText Text = new();
    public string Logo = "";
    public uint Audio = 0;

    protected virtual void Destruct()
    {
        Text.Delete();
        Headline.Delete();
        Category.Delete();
    }

    public void Delete() => Destruct();

    public NewsBroadcastProperties Clone()
    {
        NewsBroadcastProperties copy = new NewsBroadcastProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(NewsBroadcastProperties other)
    {
        Id = other.Id;
        Base = other.Base;
        Breaking = other.Breaking;
        Autoselect = other.Autoselect;
        Icon = other.Icon;
        Category.CopyFrom(other.Category);
        Headline.CopyFrom(other.Headline);
        Text.CopyFrom(other.Text);
        Logo = other.Logo;
        Audio = other.Audio;
    }

    public void Initialize(NewsBroadcastDescription description)
    {
        Id = unchecked((uint)(-1));
        Base = description.Base;
        Breaking = description.Breaking;
        Autoselect = description.Autoselect;
        Icon = description.Icon;
        Category.CopyFrom(description.Category);
        Headline.CopyFrom(description.Headline);
        Text.CopyFrom(description.Text);
        Logo = description.Logo != null ? description.Logo : "";
        Audio = NicknameId.Create(description.Audio);
    }

    public string? GetLogoTexture()
    {
        return Logo.Length != 0 ? Logo : "genericnews";
    }
}
