
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class BasePop : IDLL
{
    public const string NAME = "BasePop";

    public uint id;
    public Dictionary<uint, List<Character>> characters = new();
}

public partial class MissionVendorOffer
{
    public uint handle;
    public uint id;
    public MissionCreateInfo info = new();
}

public partial class BaseVisit
{
    public List<uint> news = new();
    public List<MissionVendorOffer> offers = new();
}

public partial class BaseSupport : IDLL
{
    public const string NAME = "BaseSupport";
}

public sealed partial class ContentModule
{
    internal BasePop? base_pop;
    internal readonly Dictionary<uint, BaseVisit> base_visits = new();
}
