using System.Collections.Generic;

namespace Liberty.Game.Common;

public partial class CETractor : CInternalEquip
{
    public Archetype.Tractor? TractorArch()
    {
        return (Archetype.Tractor?)archetype;
    }

    public Transform source = Transform.Identity;
    public List<TractorArm> arms = [];
}
