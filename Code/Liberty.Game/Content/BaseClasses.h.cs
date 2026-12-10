
namespace Liberty.Game.Content;

public partial class BasePop : IDLL
{
    public static string NAME = "BasePop";

    public static BasePop? instance;
    public uint id;
    public StdMap<uint, StdVector<StdList<Character>.Iterator>> characters = new();
}

public partial class MissionVendorOffer : IClone<MissionVendorOffer>
{
    public uint handle;
    public uint id;
    public MissionCreateInfo info = new();

    public MissionVendorOffer Clone()
    {
        MissionVendorOffer copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionVendorOffer other)
    {
        handle = other.handle;
        id = other.id;
        info.CopyFrom(other.info);
    }
}

public partial class BaseVisit : IClone<BaseVisit>
{
    public StdVector<uint> news = new();
    public StdList<MissionVendorOffer> offers = new(() => new MissionVendorOffer());

    public BaseVisit Clone()
    {
        BaseVisit copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(BaseVisit other)
    {
        news.CopyFrom(other.news);
        offers.CopyFromDeep(other.offers);
    }
}

public partial class BaseSupport : IDLL
{
    public static string NAME = "BaseSupport";

    public static StdMap<uint, BaseVisit> players = new(() => new BaseVisit());
    public uint id;
}
