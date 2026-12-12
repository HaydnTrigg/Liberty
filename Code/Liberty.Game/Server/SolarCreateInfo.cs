namespace Liberty.Game.Server;

public class SolarCreateInfo : EquippedObjectCreateInfo
{
    public SolarCreateInfo()
    {
        Dynamic = false;
        ObserverReputation = -1;
    }

    public bool Dynamic;
    public int ObserverReputation;
}
