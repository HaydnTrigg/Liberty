using System.Collections.Generic;
using Liberty.Game.Common;

namespace Liberty.Game.Content;

public class MissionWingGroup
{
    public IdString Label = new();

    public int Leader;

    public IdString MemberLabel = new();

    public List<ObjectId> Ships = new();
}
