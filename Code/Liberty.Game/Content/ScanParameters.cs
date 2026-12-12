namespace Liberty.Game.Content;

public class ScanParameters
{
    public ScanParameters()
    {
        Chance = 1.0f;
        Announce = true;
    }

    public VectorSet<ScanCargo> Cargo = new();
    public float Chance;
    public bool Announce;
}
