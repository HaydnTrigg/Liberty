namespace Liberty.Client.Bases;

public class CharacterHotspot : Hotspot
{
    public void SetOwner(SupportObject? @object)
    {
        Enabled = true;
        Owner = @object;
    }
}
