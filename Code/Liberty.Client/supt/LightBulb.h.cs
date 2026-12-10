
namespace Liberty.Client;

public partial class LightBulb
{
    public Vector color;
    public Vector min_color;
    public Vector bulb_color;
    public Vector glow_color;
    public float rate;
    public float phase;
    public float bulb_size;
    public float glow_size;
    public float on_fraction;
    public float cone_min;
    public float cone_max;
    public Transform transform = Transform.Identity;
}
