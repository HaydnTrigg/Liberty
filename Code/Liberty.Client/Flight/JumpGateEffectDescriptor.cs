namespace Liberty.Client.Flight;

public class JumpGateEffectDescriptor
{
    internal const int MaxGlows = 5;

    public IdString Nickname = new();
    public JumpGateGlowDescriptor[] Glows = Arrays.New<JumpGateGlowDescriptor>(MaxGlows);
    public int GlowCount = 0;
    public float JumpOutTime = 0.0f;
    public float JumpOutTunnelTime = 0.0f;
    public float JumpInTunnelTime = 0.0f;
    public float JumpInTime = 0.0f;
    public float KillTimeBeforeDone = 0.0f;
    public IdString JumpTunnelEffect = new();
    public IdString JumpTunnel = new();
    public global::Liberty.Client.Common.Rgb JumpAmbient;
    public global::Liberty.Client.Common.Rgb JumpBackgroundColor;
}
