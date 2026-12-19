namespace Liberty.Game.Server;

public class SolarCreateInfo : EquippedObjectCreateInfo
{
    public SolarCreateInfo()
    {
        ObserverReputation = -1;
    }

    public bool Dynamic;
    public int ObserverReputation;
}
