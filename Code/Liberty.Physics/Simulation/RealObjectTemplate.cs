using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class RealObjectTemplate : ObjectTemplate
{
	internal string _noCollisionGroupIdentifier = "";

	public bool PhysicallyUnmovable;
	public Material? DefaultMaterial;

	public string GetNoCollisionGroupIdentifier() { return _noCollisionGroupIdentifier; }

	public float Mass;

	public bool RotationInertiaIsFactor;
	public FloatPoint RotationInertia;
	public float AutoCheckRotationInertia;

	public float SpeedDampFactor;
	public FloatPoint RotationSpeedDampFactor;
	public float ExtraRadius;

	public TransformMatrix? MassCenterOverride;

	public World.IPhysicsObjectUser? ClientData;

	public RealObjectTemplate()
	{
		this.Mass = 1.0f;
		this.RotationInertiaIsFactor = true;
		this.RotationInertia.Set(1.0f, 1.0f, 1.0f);
		this.AutoCheckRotationInertia = 0.03f;
		this.SpeedDampFactor = 0.01f;
		this.RotationSpeedDampFactor.Set(0.01f, 0.01f, 0.01f);
		return;
	}

	public void SetNoCollisionGroupIdentifier(string? identifier)
	{
		if (identifier == null)
		{
			_noCollisionGroupIdentifier = "";
			return;
		}
		if (identifier.Length > RealObject.NoCollisionGroupStringLength)
		{
			throw PhysicsLog.FatalError();
		}
		int terminatorIndex = identifier.IndexOf('\0');
		_noCollisionGroupIdentifier = terminatorIndex >= 0 ? identifier[..terminatorIndex] : identifier;
	}
}
