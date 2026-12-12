namespace Liberty.Client.Bases;

public class CharacterHotspot : Hotspot
{
    public CharacterHotspot()
    {
        Target = null;
    }

    public void SetOwner(SupportObject? @object)
    {
        Enabled = true;
        Owner = @object;
    }
}
