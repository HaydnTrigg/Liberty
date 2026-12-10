global using static Liberty.Physics.IvpMath;

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Liberty.Platform;

namespace Liberty.Physics;

public static partial class IvpMath
{
	public static int ToInt(float value) => FloatConversion.FloatToInt(value);

	public static int ToInt(double value) => FloatConversion.DoubleToInt(value);

	public static float sqrtf(float x) => MathF.Sqrt(x);
	public static float sinf(float x) => MathF.Sin(x);
	public static float cosf(float x) => MathF.Cos(x);
	public static float asinf(float x) => MathF.Asin(x);
	public static float acosf(float x) => MathF.Acos(x);
	public static float atanf(float x) => MathF.Atan(x);
	public static float atan2f(float y, float x) => MathF.Atan2(y, x);
	public static float expf(float x) => MathF.Exp(x);
	public static float floorf(float x) => IntPtr.Size == 8 ? crt_floorf(x) : MathF.Floor(x);
	public static float ceilf(float x) => MathF.Ceiling(x);
	public static float fabsf(float x) => MathF.Abs(x);

	public static float sqrt(float x) => sqrtf(x);
	public static float sin(float x) => sinf(x);
	public static float cos(float x) => cosf(x);
	public static float asin(float x) => asinf(x);
	public static float acos(float x) => acosf(x);
	public static float atan(float x) => atanf(x);
	public static float atan2(float y, float x) => atan2f(y, x);
	public static float exp(float x) => expf(x);
	public static float floor(float x) => floorf(x);
	public static float ceil(float x) => ceilf(x);
	public static float fabs(float x) => fabsf(x);

	public static double sqrt(double x) => Math.Sqrt(x);
	public static double sin(double x) => Math.Sin(x);
	public static double cos(double x) => Math.Cos(x);
	public static double asin(double x) => Math.Asin(x);
	public static double acos(double x) => Math.Acos(x);
	public static double atan(double x) => Math.Atan(x);
	public static double atan2(double y, double x) => Math.Atan2(y, x);
	public static double exp(double x) => Math.Exp(x);
	public static double log(double x) => Math.Log(x);
	public static double floor(double x) => Math.Floor(x);
	public static double ceil(double x) => Math.Ceiling(x);
	public static double fabs(double x) => Math.Abs(x);

	[LibraryImport("ucrtbase.dll", EntryPoint = "floorf")]
	[UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
	[SuppressGCTransition]
	private static partial float crt_floorf(float x);
}
