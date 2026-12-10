global using static Liberty.Physics.IVP_COORDINATE_INDEX;

using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Physics;

public enum IVP_COORDINATE_INDEX
{
	IVP_INDEX_X = 0,
	IVP_INDEX_Y = 1,
	IVP_INDEX_Z = 2,
}

public partial struct IVP_U_Float_Point3
{
	public IVP_Array3<IVP_FLOAT> k;
}

public partial struct IVP_U_Float_Point
{
	public IVP_Array3<IVP_FLOAT> k;
	public IVP_FLOAT hesse_val;

	public IVP_U_Float_Point(IVP_DOUBLE x, IVP_DOUBLE y, IVP_DOUBLE z) { k[0] = (IVP_FLOAT)x; k[1] = (IVP_FLOAT)y; k[2] = (IVP_FLOAT)z; }

	public IVP_U_Float_Point(IVP_DOUBLE xi, IVP_DOUBLE yi, IVP_DOUBLE zi, IVP_DOUBLE val) { k[0] = (IVP_FLOAT)xi; k[1] = (IVP_FLOAT)yi; k[2] = (IVP_FLOAT)zi; hesse_val = val; }

	public void set4(in IVP_U_Float_Hesse h) { this.set(in h); this.hesse_val = h.hesse_val; }
}

public static partial class IVP_Inline_Math
{
	public static IVP_DOUBLE fabsd(IVP_DOUBLE f) { return fabsf(f); }
	public static IVP_DOUBLE ivp_sqrtf(IVP_DOUBLE f) { return sqrtf(f); }
	public static IVP_DOUBLE sqrtd(IVP_DOUBLE f) { return ivp_sqrtf(f); }
	public static IVP_DOUBLE ivp_sinf(IVP_DOUBLE f) { return sinf(f); }
	public static IVP_DOUBLE ivp_cosf(IVP_DOUBLE f) { return cosf(f); }
	public static IVP_DOUBLE sind(IVP_DOUBLE f) { return sinf(f); }
	public static IVP_DOUBLE cosd(IVP_DOUBLE f) { return cosf(f); }
	public static IVP_DOUBLE acosd(IVP_DOUBLE f) { return acosf(f); }
	public static IVP_DOUBLE asind(IVP_DOUBLE f) { return asinf(f); }
	public static IVP_DOUBLE atand(IVP_DOUBLE f) { return atanf(f); }
	public static IVP_DOUBLE ivp_expf(IVP_DOUBLE f) { return expf(f); }
	public static IVP_DOUBLE atan2d(IVP_DOUBLE f1, IVP_DOUBLE f2) { return atan2f(f1, f2); }
}

public partial struct IVP_U_Matrix
{
	public IVP_Array3<IVP_U_Float_Point> rows;
	public IVP_U_Point vv;

	public readonly IVP_DOUBLE get_elem(int row, int col) { return rows[row].k[col]; }
	public void set_elem(int row, int col, IVP_DOUBLE val) { rows[row].k[col] = val; }

	[UnscopedRef]
	public readonly ref readonly IVP_U_Point get_position() { return ref vv; }

	public void set_matrix(in IVP_U_Matrix mat) { this = mat; }
}

public partial struct IVP_U_Quat
{
	public IVP_DOUBLE x, y, z, w;

	public IVP_U_Quat(in IVP_U_Matrix3 m) { this.set_quaternion(in m); }
}
