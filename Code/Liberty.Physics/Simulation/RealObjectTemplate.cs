using Liberty.Physics.Utility;
using Liberty.Physics.World;
using System.Diagnostics;

namespace Liberty.Physics.Simulation;

internal sealed class RealObjectTemplate
{
	public string NoCollisionGroupIdentifier = "";
	public bool PhysicallyUnmovable;
	public Material? DefaultMaterial;
	public float Mass = 1.0f;
	public bool RotationInertiaIsFactor = true;
	public FloatPoint RotationInertia = new(1.0f, 1.0f, 1.0f);
	public float AutoCheckRotationInertia = 0.03f;
	public float SpeedDampFactor = 0.01f;
	public FloatPoint RotationSpeedDampFactor = new(0.01f, 0.01f, 0.01f);
	public float ExtraRadius;
	public TransformMatrix? MassCenterOverride;

	public RealObjectTemplate()
	{
	}

	public RealObjectTemplate(in PhysicsBodyParameters parameters)
	{
		if (!string.IsNullOrEmpty(parameters.Group))
		{
			SetNoCollisionGroupIdentifier(parameters.Group);
		}
		DefaultMaterial = PhysicsWorld.s_material;
		Mass = parameters.Mass;
		SpeedDampFactor = parameters.LinearDamping;
		RotationSpeedDampFactor = parameters.AngularDamping;
		PhysicallyUnmovable = parameters.Unmovable;
		if (parameters.HasInertia)
		{
			RotationInertiaIsFactor = false;
			RotationInertia.Set(parameters.Inertia);
			AutoCheckRotationInertia = 0.0f;
		}
	}

	public RealObjectTemplate(string? group, bool unmovable)
	{
		SetNoCollisionGroupIdentifier(group);
		PhysicallyUnmovable = unmovable;
		DefaultMaterial = PhysicsWorld.s_material;
	}

	private void SetNoCollisionGroupIdentifier(string? identifier)
	{
		if (identifier == null)
		{
			NoCollisionGroupIdentifier = "";
			return;
		}
		if (identifier.Length > RealObject.NoCollisionGroupStringLength)
		{
			throw new UnreachableException();
		}
		int terminatorIndex = identifier.IndexOf('\0');
		NoCollisionGroupIdentifier = terminatorIndex >= 0 ? identifier[..terminatorIndex] : identifier;
	}
}
