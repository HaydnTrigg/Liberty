namespace Liberty.Game.Server;

public struct SetDirectivePacket
{
    public SetDirectivePacket()
    {
        DockUseIndex = false;
        DelayTime = 0;
        DockTarget = ObjectId.None;
        DockDirectionRing = ObjectId.None;
        DockIndex = -1;
        PaceObject = ObjectId.None;
        PaceNearDistance = 0;
        PaceFarDistance = 0;
        FollowTarget = ObjectId.None;
        FollowDistance = 0;
        FollowOffset = new Vector(0, 0, 0);
        FollowMaxRange = 0;
        GotoType = GotoType.None;
        GotoPosition = new Vector(0, 0, 0);
        GotoTarget = ObjectId.None;
        GotoSpline0 = new Vector(0, 0, 0);
        GotoSpline1 = new Vector(0, 0, 0);
        GotoSpline2 = new Vector(0, 0, 0);
        GotoSpline3 = new Vector(0, 0, 0);
        GotoRange = 0;
        GotoThrust = 0;
        GotoKeepMoving = false;
        GotoForceCruise = false;
        GotoNoCruise = false;
        GotoNoAvoidance = false;
    }

    public DirectiveKind Kind;
    public bool DockUseIndex;
    public float DelayTime;
    public ObjectId DockTarget;
    public ObjectId DockDirectionRing;
    public int DockIndex;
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
}
