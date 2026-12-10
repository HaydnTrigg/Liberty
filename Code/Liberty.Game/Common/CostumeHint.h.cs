
namespace Liberty.Game.Common;

public partial class CostumeHint : BaseHint, IClone<CostumeHint>
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public Costume costume = new();

    public CostumeHint Clone()
    {
        CostumeHint copy = new CostumeHint();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CostumeHint other)
    {
        type = other.type;
        costume = other.costume;
    }
}
