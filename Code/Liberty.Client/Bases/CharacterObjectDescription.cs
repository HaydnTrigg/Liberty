namespace Liberty.Client.Bases;

public class CharacterObjectDescription
{
    public CharacterProperties Properties = new();

    public CharacterPlacementInfo? Place;

    public int Index;

    public bool Unplaced;
    public Csys Csys = new();

    public CharacterObjectDescription()
    {
        Place = null;
        Unplaced = false;
        Index = -1;
        Csys.SetIdentity();
    }
}
