namespace Liberty.Client.Flight;

public class EffectTypeInfo
{
    public string? Nickname;
    public float Priority;
    public float GenericPriority;
    public EffectLodType LodType;
    public float Radius;
    public bool ExistOffscreen;
    public bool UpdateOffscreen;
    public float RunTime;
    public float[] DrawDistanceRange = new float[2];
}
