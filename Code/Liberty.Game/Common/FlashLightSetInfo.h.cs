
namespace Liberty.Game.Common;

public partial class FlashLightSetInfo
{
    public Vector color;
    public float scale;
    public float gap;
    public float blink;
    public float endPause;
    public int kind;
    public string?[] hardpoints = new string?[64];
    public string?[] setpoints = new string?[64];
    public Csys[] points = Arrays.New<Csys>(64);
    public int pointCount;
    public int lineLights;
    public int lightCount;
    public Csys[] lightCsys = Arrays.New<Csys>(64);
}
