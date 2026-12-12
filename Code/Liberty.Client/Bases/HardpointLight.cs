using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class HardpointLight
{
    public HardpointLight(ArchetypeClient.Light? archetype, int hardpoint)
    {
        Light = new LightBulb(archetype);
        this.Hardpoint = hardpoint;
        Csys frame = new();
        frame.SetIdentity();
        Light.SetFrame(frame);
    }

    public LightBulb Light;

    public int Hardpoint;
}
