using System.Collections.Generic;

namespace Liberty.Game.Content.RandomMissions;

public class VignetteTreePath : List<bool>
{
    public void CopyFrom(VignetteTreePath other)
    {
        Clear();
        AddRange(other);
    }
}
