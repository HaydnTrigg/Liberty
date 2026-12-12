namespace Liberty.Game.Common;

public class CostumeHint : BaseHint
{
    public const uint HintType = 1;

    protected override void Destruct()
    {
        base.Destruct();
    }

    public Costume Costume = new();

    public void CopyFrom(CostumeHint other)
    {
        Type = other.Type;
        Costume = other.Costume;
    }

    public CostumeHint()
    {
        Type = HintType;
    }
}
