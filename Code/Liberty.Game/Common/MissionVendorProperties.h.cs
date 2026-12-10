
namespace Liberty.Game.Common;

public partial class MissionVendorProperties : IClone<MissionVendorProperties>
{
    public uint get_key()
    {
        return id;
    }

    public uint id = 0xFFFFFFFF;
    public uint @base = 0;
    public uint offerID = 0;
    public uint responseType = 0;
    public int type = 0;
    public FmtStr text0 = new();
    public FmtStr text1 = new();
    public FmtStr text2 = new();
    public uint reward = 0;

    protected virtual void Destruct()
    {
        text2.Delete();
        text1.Delete();
        text0.Delete();
    }

    public void Delete() => Destruct();

    public MissionVendorProperties Clone()
    {
        MissionVendorProperties copy = new MissionVendorProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionVendorProperties other)
    {
        id = other.id;
        @base = other.@base;
        offerID = other.offerID;
        responseType = other.responseType;
        type = other.type;
        text0.CopyFrom(other.text0);
        text1.CopyFrom(other.text1);
        text2.CopyFrom(other.text2);
        reward = other.reward;
    }
}
