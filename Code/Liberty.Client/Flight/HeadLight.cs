using Liberty.Client.Common;
using Liberty.Platform;

namespace Liberty.Client.Flight;

public class HeadLight : GameLight
{
    public HeadLight(FlashLight owner)
    {
        this.Owner = owner;
    }

    public FlashLight Owner;

    public bool Setup(ArchetypeClient.Light equipment)
    {
        Rgb rgb = default;
        rgb.R = Rgba.ComponentToByte(equipment.Color.X);
        rgb.G = Rgba.ComponentToByte(equipment.Color.Y);
        rgb.B = Rgba.ComponentToByte(equipment.Color.Z);
        SetColor(rgb);
        SetFalloff(equipment.Intensity);
        if (equipment.LightsourceCone < 180.0f)
        {
            SetType(LightType.Spot, true);
            SetCone(equipment.LightsourceCone);
        }
        else
        {
            SetType(LightType.Point, true);
        }
        return Enable();
    }

    public override void Update(float seconds)
    {
        base.Update(seconds);
        Transform world = Transform.Identity;
        Owner.GetWorldTransform(ref world);
        SetTransform(world);
    }
}
