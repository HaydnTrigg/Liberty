global using static Liberty.Physics.IvpMath;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Physics;

public static partial class IvpMath
{
	public static int ToInt(float value) => FloatConversion.FloatToInt(value);

	public static float sqrtf(float x) => MathF.Sqrt(x);
	public static float sinf(float x) => MathF.Sin(x);
	public static float cosf(float x) => MathF.Cos(x);
	public static float asinf(float x) => MathF.Asin(x);
	public static float acosf(float x) => MathF.Acos(x);
	public static float atanf(float x) => MathF.Atan(x);
	public static float expf(float x) => MathF.Exp(x);
	public static float floorf(float x) => IntPtr.Size == 8 ? crt_floorf(x) : MathF.Floor(x);
	public static float ceilf(float x) => MathF.Ceiling(x);
	public static float fabsf(float x) => MathF.Abs(x);

	public static double sqrt(double x) => Math.Sqrt(x);
	public static double log(double x) => Math.Log(x);

	[LibraryImport("ucrtbase.dll", EntryPoint = "floorf")]
	[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
	[SuppressGCTransition]
	private static partial float crt_floorf(float x);
}
