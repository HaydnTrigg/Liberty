
namespace Liberty.Game.Common;

public partial class CETractor : CInternalEquip
{
    public StdVector<TractorArm> GetTractorArms()
    {
        return arms;
    }

    public Archetype.Tractor? TractorArch()
    {
        return (Archetype.Tractor?)archetype;
    }

    public Transform source = Transform.Identity;
    public StdVector<TractorArm> arms = new();
}
