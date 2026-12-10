using System;

namespace Liberty.Physics;

public partial struct IVP_U_Float_Point
{
	public void set(IVP_FLOAT k0, IVP_FLOAT k1, IVP_FLOAT k2)
	{
		k[0] = k0; k[1] = k1; k[2] = k2;
	}

	public void set(ReadOnlySpan<IVP_FLOAT> p)
	{
		k[0] = p[0];
		k[1] = p[1];
		k[2] = p[2];
	}

	public void subtract(in IVP_U_Float_Point v2)
	{
		this.subtract(in this, in v2);
	}

	public void add(in IVP_U_Float_Point v2)
	{
		this.add(in this, in v2);
	}

	public void add_multiple(in IVP_U_Float_Point v2, IVP_DOUBLE f)
	{
		this.add_multiple(in this, in v2, f);
	}

	public void set_multiple(in IVP_U_Quat q_source, IVP_DOUBLE f)
	{
		this.set_multiple(in System.Runtime.CompilerServices.Unsafe.As<IVP_U_Quat, IVP_U_Float_Point>(ref System.Runtime.CompilerServices.Unsafe.AsRef(in q_source)), f);
	}
}

public partial struct IVP_U_Float_Point3
{
	public void set(ReadOnlySpan<IVP_FLOAT> p)
	{
		k[0] = p[0];
		k[1] = p[1];
		k[2] = p[2];
	}
}

public static partial class IVP_Inline_Math
{
	public static IVP_FLOAT save_acosf(IVP_FLOAT angle)
	{
		return angle >= 1.0f ? 0.0f : IVP_Inline_Math.acosd(angle);
	}

	public static int int_div_2(int a)
	{
		return a / 2;
	}

	public static IVP_FLOAT fast_approx_asin(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		IVP_FLOAT triple_angle = angle * quad_angle;
		IVP_FLOAT quint_angle = triple_angle * quad_angle;
		return angle + (1.0f / 6.0f) * triple_angle + (3.0f / 40.0f) * quint_angle;
	}

	public static IVP_FLOAT approx5_sin(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		IVP_FLOAT triple_angle = angle * quad_angle;
		IVP_FLOAT quint_angle = triple_angle * quad_angle;
		return angle - (1.0f / 6.0f) * triple_angle + (1.0f / 120.0f) * quint_angle;
	}

	public static IVP_FLOAT approx5_cos(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		return 1.0f - (1.0f / 2.0f) * quad_angle + (1.0f / 24.0f) * quad_angle * quad_angle;
	}

	public static IVP_FLOAT upper_limit_asin(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		IVP_FLOAT triple_angle = angle * quad_angle;
		IVP_FLOAT quint_angle = triple_angle * quad_angle;
		return angle + (1.0f / 6.0f) * triple_angle + 0.40414f * quint_angle;
	}

	public static IVP_FLOAT fast_asin(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		IVP_FLOAT triple_angle = angle * quad_angle;
		IVP_FLOAT quint_angle = triple_angle * quad_angle;
		return angle + 0.12f * triple_angle + 0.29f * quint_angle;
	}

	public static IVP_FLOAT fast_anywhere_asin(IVP_FLOAT angle)
	{
		IVP_FLOAT quad_angle = angle * angle;
		IVP_FLOAT triple_angle = angle * quad_angle;
		IVP_FLOAT quint_angle = triple_angle * quad_angle;
		return 1.1f * angle - 0.419f * triple_angle + 0.76f * quint_angle;
	}

	public static IVP_RETURN_TYPE invert_2x2_matrix(
		IVP_DOUBLE a1_in, IVP_DOUBLE b1_in,
		IVP_DOUBLE a2_in, IVP_DOUBLE b2_in,
		ref IVP_DOUBLE i_a1_out, ref IVP_DOUBLE i_b1_out,
		ref IVP_DOUBLE i_a2_out, ref IVP_DOUBLE i_b2_out)
	{
		IVP_DOUBLE D;
		D = (a1_in * b2_in) - (b1_in * a2_in);
		if (D * D < P_DOUBLE_EPS * P_DOUBLE_EPS)
		{
			return IVP_FAULT;
		}

		IVP_DOUBLE DI = 1.0f / D;
		i_a1_out = b2_in * DI;
		i_b1_out = -a2_in * DI;
		i_a2_out = -b1_in * DI;
		i_b2_out = a1_in * DI;
		return IVP_OK;
	}
}

public partial struct IVP_U_Matrix
{
	public readonly void get_row(IVP_COORDINATE_INDEX row, ref IVP_U_Float_Point row_out)
	{
		row_out.set(in rows[(int)row]);
	}

	public readonly void get_col(IVP_COORDINATE_INDEX col, ref IVP_U_Float_Point col_out)
	{
		col_out.k[0] = get_elem(0, (int)col);
		col_out.k[1] = get_elem(1, (int)col);
		col_out.k[2] = get_elem(2, (int)col);
	}

	public void set_row(IVP_COORDINATE_INDEX row, in IVP_U_Float_Point row_in)
	{
		rows[(int)row].set(in row_in);
	}

	public void set_col(IVP_COORDINATE_INDEX col, in IVP_U_Float_Point col_in)
	{
		set_elem(0, (int)col, col_in.k[0]);
		set_elem(1, (int)col, col_in.k[1]);
		set_elem(2, (int)col, col_in.k[2]);
	}
}
