namespace Liberty.Client.Bases;

public class CharacterPart
{
    public CharacterPart()
    {
        Instance = -1;
        Name = null;
        Used = false;
    }

    protected virtual void Destruct()
    {
        Instance = -1;
        Used = false;
    }

    public void Delete() => Destruct();

    public string? Name;
    public int Instance;
    public bool Used;
}
