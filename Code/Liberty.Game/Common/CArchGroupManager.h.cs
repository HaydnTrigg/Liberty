using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CArchGroupManager
{
    public CArchGroupManager()
    {
        owner = null;
    }

    protected const int MAX_GROUP_DEPTH = 0x7FFF;
    public CEqObj? owner;
    public SortedList<ushort, CArchGroup> groups = [];
}
