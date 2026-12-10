
namespace Liberty.Game.Common;

public partial class CArchGroupManager
{
    public CArchGroupManager()
    {
        owner = null;
    }

    public int Size()
    {
        return groups.size();
    }

    protected const int MAX_GROUP_DEPTH = 0x7FFF;
    public CEqObj? owner;
    public StdMap<ushort, CArchGroup?> groups = new();
}
