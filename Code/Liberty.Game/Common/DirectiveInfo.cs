namespace Liberty.Game.Common;

public class DirectiveInfo
{
    public DirectiveInfo()
    {
        Kind = 0;
        FireWeapons = 0;
        Behavior = -1;
    }

    public int Kind;
    public int FireWeapons;
    public int Behavior;

    public void CopyFrom(DirectiveInfo other)
    {
        Kind = other.Kind;
        FireWeapons = other.FireWeapons;
        Behavior = other.Behavior;
    }
}
