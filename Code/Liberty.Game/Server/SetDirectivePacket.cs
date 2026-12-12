namespace Liberty.Game.Server;

public struct SetDirectivePacket
{
    public SetDirectivePacket()
    {
        DockUseIndex = false;
        DelayTime = 0;
        DockTarget = 0;
        DockDirectionRing = 0;
        DockIndex = -1;
        PaceObject = 0;
        PaceNearDistance = 0;
        PaceFarDistance = 0;
        FollowTarget = 0;
        FollowDistance = 0;
        FollowOffset = new Vector(0, 0, 0);
        FollowMaxRange = 0;
        GotoType = 3;
        GotoPosition = new Vector(0, 0, 0);
        GotoTarget = 0;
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

    public uint Kind;
    public bool DockUseIndex;
    public float DelayTime;
    public uint DockTarget;
    public uint DockDirectionRing;
    public int DockIndex;
    public uint PaceObject;
    public float PaceNearDistance;
    public float PaceFarDistance;
    public uint FollowTarget;
    public float FollowDistance;
    public Vector FollowOffset;
    public float FollowMaxRange;
    public uint GotoType;
    public Vector GotoPosition;
    public uint GotoTarget;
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
