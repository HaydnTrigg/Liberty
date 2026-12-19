using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class JumpGateEffectDescriptor
{
    internal const int MaxGlows = 5;

    public IdString Nickname = new();
    public readonly JumpGateGlowDescriptor[] Glows = Arrays.New<JumpGateGlowDescriptor>(MaxGlows);
    public int GlowCount;
    public float JumpOutTime;
    public float JumpOutTunnelTime;
    public float JumpInTunnelTime;
    public float JumpInTime;
    public float KillTimeBeforeDone;
    public IdString JumpTunnelEffect = new();
    public IdString JumpTunnel = new();
    public Rgb JumpAmbient;
    public Rgb JumpBackgroundColor;
}
