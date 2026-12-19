namespace Liberty.Client.Bases;

public class CharacterObjectDescription
{
    public readonly CharacterProperties Properties = new();

    public CharacterPlacementInfo? Place;

    public int Index;

    public bool Unplaced;
    public readonly Csys Csys = new();

    public CharacterObjectDescription()
    {
        Index = -1;
        Csys.SetIdentity();
    }
}
