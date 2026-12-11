
namespace Liberty.Game.Common;

public partial class CostumeHint : BaseHint
{
    protected override void Destruct()
    {
        base.Destruct();
    }

    public Costume costume = new();

    public void CopyFrom(CostumeHint other)
    {
        type = other.type;
        costume = other.costume;
    }
}
