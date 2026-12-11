using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics;

internal static class PhysicsMath
{
	public static void ToIvp(ref IVP_U_Float_Point point, in Vector v)
	{
		point.set(v.X, v.Y, v.Z);
	}

	public static void ToIvp(ref IVP_U_Quat quat, in Quaternion q)
	{
		quat.x = q.X;
		quat.y = q.Y;
		quat.z = q.Z;
		quat.w = q.W;
	}

	public static Vector ToVector(in IVP_U_Float_Point point)
	{
		return new Vector(point.k[0], point.k[1], point.k[2]);
	}

	public static Quaternion ToQuaternion(in IVP_U_Quat quat)
	{
		return new Quaternion(quat.w, quat.x, quat.y, quat.z);
	}
}
