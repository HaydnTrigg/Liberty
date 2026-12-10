using Liberty.Engine.Mathematics;

namespace Liberty.Physics;

public sealed class PhysicsWorldParms
{
	public float SimRate;
	public int MaxSpawnedMindists;
	public float MaxVelocity;
	public float MaxAngularVelocityPerPsi;
	public double Friction;
	public double Elasticity;
	public double MinTimeBetweenCollisions;
	public readonly float[] LookAheadWorld = new float[5];
	public readonly float[] LookAheadIntra = new float[5];
}

public struct PhysicsBodyParms
{
	public float Mass;
	public float LinearDamping;
	public Vector AngularDamping;
	public bool Unmoveable;
	public string Group;
	public bool HasInertia;
	public Vector Inertia;
	public bool MassCenterIdentity;
}

public struct PhysicsPhantomParms
{
	public Vector Position;
	public Quaternion Orientation;
	public string Group;
	public bool Unmoveable;
	public bool FullCollision;
}

public struct PhysicsGolemParms
{
	public float Force, Damp, Torque, AngularDamp;
	public Vector MaxForce;
	public float MaxTorque;
	public float MaxDeltaPosition;
	public float MaxDeltaOrientation;
	public bool Remote;
}

public struct PhysicsCollision
{
	public object? UserA;
	public object? UserB;
	public uint PartA;
	public uint PartB;
	public Vector Position;
	public Vector Normal;
	public Vector Speed;
}

public struct PhysicsRayHit
{
	public object? User;
	public float Distance;
	public Vector NormalOS;
	public uint Part;
}

public struct PhysicsBeamHit
{
	public object? User;
	public uint Part;
	public float Distance;
	public Vector NormalWS;
	public Vector SurfaceSpeedWS;
}

public struct PhysicsIntruder
{
	public object? User;
	public Vector Closest;
	public float QuadDistance;
}

public struct PhysicsBodyState
{
	public Vector Position;
	public Vector Speed;
	public Vector RotSpeed;
	public Quaternion Orientation;
	public bool Moving;
}

public enum PhysicsObjectEvent
{
	Revived = 0,
	Frozen = 1,
	Deleted = 2,
}
