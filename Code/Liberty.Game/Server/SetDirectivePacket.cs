namespace Liberty.Game.Server;

public class SetDirectivePacket() : Packet(PacketType.SetDirective)
{
    public DirectiveKind Kind;
    public bool DockUseIndex;
    public float DelayTime;
    public ObjectId DockTarget;
    public ObjectId DockDirectionRing;
    public int DockIndex = -1;
    public ObjectId PaceObject;
    public float PaceNearDistance;
    public float PaceFarDistance;
    public ObjectId FollowTarget;
    public float FollowDistance;
    public Vector FollowOffset;
    public float FollowMaxRange;
    public GotoType GotoType;
    public Vector GotoPosition;
    public ObjectId GotoTarget;
    public Vector GotoSpline0;
    public Vector GotoSpline1;
    public Vector GotoSpline2;
    public Vector GotoSpline3;
    public float GotoRange;
    public float GotoThrust;
    public bool GotoKeepMoving;
    public bool GotoForceCruise;
    public bool GotoNoCruise;
    public bool GotoNoAvoidance;

    protected override void Transfer()
    {
        TransferEnum(ref Kind);
        Transfer(ref DockUseIndex);
        Transfer(ref DelayTime);
        Transfer(ref DockTarget);
        Transfer(ref DockDirectionRing);
        Transfer(ref DockIndex);
        Transfer(ref PaceObject);
        Transfer(ref PaceNearDistance);
        Transfer(ref PaceFarDistance);
        Transfer(ref FollowTarget);
        Transfer(ref FollowDistance);
        Transfer(ref FollowOffset);
        Transfer(ref FollowMaxRange);
        TransferEnum(ref GotoType);
        Transfer(ref GotoPosition);
        Transfer(ref GotoTarget);
        Transfer(ref GotoSpline0);
        Transfer(ref GotoSpline1);
        Transfer(ref GotoSpline2);
        Transfer(ref GotoSpline3);
        Transfer(ref GotoRange);
        Transfer(ref GotoThrust);
        Transfer(ref GotoKeepMoving);
        Transfer(ref GotoForceCruise);
        Transfer(ref GotoNoCruise);
        Transfer(ref GotoNoAvoidance);
    }
}
