
namespace Liberty.Client;

public partial class RayPick
{
    public Vector origin;
    public Vector direction;
    public float length;
    public uint[] unknown1C = new uint[12];
    public bool unknown4C;
    public int instance;
    public int hits;
    public float nearest;
    public Vector ray_point;
    public Vector sphere_point;
}
