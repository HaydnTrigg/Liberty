using System;
using System.Text;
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

	public static string GroupText(ReadOnlySpan<byte> bytes)
	{
		int length = bytes.IndexOf((byte)0);
		return Encoding.Latin1.GetString(length >= 0 ? bytes[..length] : bytes);
	}

	public static void CopyGroup(Span<byte> destination, ReadOnlySpan<byte> group)
	{
		int i = 0;
		for (; i < destination.Length && i < group.Length && group[i] != 0; i++)
		{
			destination[i] = group[i];
		}
		for (; i < destination.Length; i++)
		{
			destination[i] = 0;
		}
	}

	public static byte[] GroupBytes(string group)
	{
		return Encoding.Latin1.GetBytes(group);
	}

	public static int CompareGroups(ReadOnlySpan<byte> bytes, string group)
	{
		for (int i = 0; ; i++)
		{
			int a = i < bytes.Length ? bytes[i] : 0;
			int b = i < group.Length ? (byte)group[i] : 0;
			if (a != b || a == 0)
			{
				return a - b;
			}
		}
	}
}
