using Liberty.Engine.Mathematics;
using Liberty.Physics.Utility;

namespace Liberty.Physics.World;

internal static class PhysicsMath
{
	public static void ToPhysics(ref FloatPoint point, in Vector vector)
	{
		point.Set(vector.X, vector.Y, vector.Z);
	}

	public static void ToPhysics(ref FloatQuaternion rotation, in Quaternion quaternion)
	{
		rotation.X = quaternion.X;
		rotation.Y = quaternion.Y;
		rotation.Z = quaternion.Z;
		rotation.W = quaternion.W;
	}

	public static Vector ToVector(in FloatPoint point)
	{
		return new Vector(point.Coordinates[0], point.Coordinates[1], point.Coordinates[2]);
	}

	public static Quaternion ToQuaternion(in FloatQuaternion rotation)
	{
		return new Quaternion(rotation.W, rotation.X, rotation.Y, rotation.Z);
	}
}
