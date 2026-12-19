using Liberty.Physics.Utility;
using Liberty.Physics.World;

namespace Liberty.Physics.Simulation;

internal sealed class RealObjectTemplate
{
	public CollisionGroup Group;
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
		Group = parameters.Group;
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

	public RealObjectTemplate(CollisionGroup group, bool unmovable)
	{
		Group = group;
		PhysicallyUnmovable = unmovable;
		DefaultMaterial = PhysicsWorld.s_material;
	}
}
