
namespace Liberty.Game.Common;

public partial class NewsBroadcastProperties : IClone<NewsBroadcastProperties>
{
    public uint get_key()
    {
        return id;
    }

    public uint id = 0xFFFFFFFF;
    public uint @base = 0;
    public bool breaking = false;
    public bool autoselect = false;
    public int icon = 0;
    public FmtStr category = new();
    public FmtStr headline = new();
    public FmtStr text = new();
    public string logo = "";
    public uint audio = 0;

    protected virtual void Destruct()
    {
        text.Delete();
        headline.Delete();
        category.Delete();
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
        id = other.id;
        @base = other.@base;
        breaking = other.breaking;
        autoselect = other.autoselect;
        icon = other.icon;
        category.CopyFrom(other.category);
        headline.CopyFrom(other.headline);
        text.CopyFrom(other.text);
        logo = other.logo;
        audio = other.audio;
    }
}
