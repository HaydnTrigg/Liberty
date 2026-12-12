using System.Collections.Generic;

namespace Liberty.Game.Content;

public class MissionWingGroup
{
    public IdString Label = new();

    public int Leader;

    public IdString MemberLabel = new();

    public List<int> Ships = new();
}
