
namespace Liberty.Client;

public partial class JumpEffect
{
    public float get_jump_out_time()
    {
        return jumpOutTime;
    }

    public JumpShipEffectDesc? shipDesc;
    public float jumpOutTime;
    public float jumpOutTunnelTime;
    public float jumpInTunnelTime;
    public float jumpInTime;
    public float killTime;
    public ID_String tunnelEffectName = new();
    public global::Liberty.Client.RGB? ambient;
    public global::Liberty.Client.RGB? backgroundColor;
    public GateTunnel? tunnel;
    public EffectInstance outEffect = new();
    public EffectInstance tunnelEffect = new();
    public EffectInstance inEffect = new();
    public EffectInstance doneEffect = new();
    public Ship? ship;
    public bool unknown6C;
    public bool tunnelEffectStopped;
    public float time;
    public Vector arrivalPosition;
    public Matrix3 arrivalOrientation;
    public uint destSystem;
    public Transform transform = Transform.Identity;
    public bool jumpingIn;
}
