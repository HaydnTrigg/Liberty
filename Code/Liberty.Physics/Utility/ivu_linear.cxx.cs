namespace Liberty.Physics;

public static partial class IVP_Inline_Math
{
	public static IVP_FLOAT isqrt_float(IVP_FLOAT quad)
	{
		return IVP_Fast_Math.isqrt(quad, 2);
	}

	public static IVP_DOUBLE isqrt_double(IVP_DOUBLE quad)
	{
		return IVP_Fast_Math.isqrt(quad, 3);
	}
}

public partial struct IVP_U_Float_Point
{
	public void set_interpolate(in IVP_U_Float_Point p0, in IVP_U_Float_Point p1, IVP_DOUBLE s)
	{
		IVP_DOUBLE @is = 1.0f - s;
		IVP_DOUBLE a = p0.k[0] * @is;
		IVP_DOUBLE a2 = p1.k[0] * s;
		IVP_DOUBLE b = p0.k[1] * @is;
		IVP_DOUBLE b2 = p1.k[1] * s; a += a2;
		IVP_DOUBLE c = p0.k[2] * @is;
		IVP_DOUBLE c2 = p1.k[2] * s; b += b2;

		k[0] = (IVP_FLOAT)a; k[1] = (IVP_FLOAT)b; k[2] = (IVP_FLOAT)(c + c2);
	}

	public readonly IVP_DOUBLE real_length()
	{
		return IVP_Inline_Math.sqrtd(this.quad_length());
	}

	public IVP_DOUBLE real_length_plus_normize()
	{
		IVP_DOUBLE qlength = this.quad_length();
		if (qlength < P_DOUBLE_EPS)
		{
			return 0.0f;
		}
		IVP_DOUBLE f = IVP_Fast_Math.isqrt(qlength, 3);
		this.mult(f);
		return f * qlength;
	}

	public IVP_RETURN_TYPE fast_normize()
	{
		IVP_DOUBLE length = this.quad_length();
		if (length < P_DOUBLE_EPS) return IVP_FAULT;
		IVP_DOUBLE f = IVP_Fast_Math.isqrt(length, 2);
		this.mult(f);
		return IVP_OK;
	}

	public IVP_RETURN_TYPE normize()
	{
		IVP_DOUBLE length = this.quad_length();
		if (length < P_DOUBLE_EPS) return IVP_FAULT;
		IVP_DOUBLE f = IVP_Fast_Math.isqrt(length, 2);
		this.mult(f);
		return IVP_OK;
	}

	public void set_orthogonal_part(in IVP_U_Float_Point vector, in IVP_U_Float_Point normal_v)
	{
		IVP_DOUBLE part_direction = vector.dot_product(in normal_v);
		this.add_multiple(in vector, in normal_v, -part_direction);
	}

	public void calc_cross_product(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		inline_calc_cross_product(in v1, in v2);
	}

	public void solve_quadratic_equation_accurate(in IVP_U_Point p)
	{
		if (IVP_Inline_Math.fabsd(p.k[0]) < P_DOUBLE_EPS)
		{
			k[0] = 0;
			if (IVP_Inline_Math.fabsd(p.k[1]) < P_DOUBLE_EPS)
			{
				k[0] = -1.0f;
				return;
			}
			k[1] = k[2] = -p.k[2] / p.k[1];
			return;
		}
		IVP_DOUBLE b2 = p.k[1] * p.k[1];
		IVP_DOUBLE ac4 = p.k[0] * p.k[2] * 4.0f;
		k[0] = b2 - ac4;
		if (k[0] >= 0)
		{
			IVP_DOUBLE i2a = .5f / p.k[0];
			IVP_DOUBLE sr = IVP_Inline_Math.sqrtd(k[0]);
			IVP_DOUBLE l1 = (-p.k[1] - sr) * i2a;
			IVP_DOUBLE l2 = (-p.k[1] + sr) * i2a;
			k[1] = l1;
			k[2] = l2;
		}
	}

	public readonly IVP_DOUBLE fast_real_length()
	{
		IVP_DOUBLE ql = this.quad_length();
		return IVP_Fast_Math.sqrt(ql);
	}

	public void line_min(in IVP_U_Point p)
	{
		int i;
		for (i = 2; i >= 0; i--)
		{
			if (p.k[i] < k[i]) k[i] = p.k[i];
		}
	}

	public void line_max(in IVP_U_Point p)
	{
		int i;
		for (i = 2; i >= 0; i--)
		{
			if (p.k[i] > k[i]) k[i] = p.k[i];
		}
	}

	public void calc_hesse(in IVP_U_Float_Point tp0, in IVP_U_Float_Point tp1, in IVP_U_Float_Point tp2)
	{
		IVP_DOUBLE a0, a1, a2, b0, b1, b2;

		IVP_DOUBLE fp0 = tp0.k[0];
		IVP_DOUBLE fp1 = tp0.k[1];
		IVP_DOUBLE fp2 = tp0.k[2];
		a0 = tp1.k[0] - fp0;
		a1 = tp1.k[1] - fp1;
		a2 = tp1.k[2] - fp2;
		b0 = tp2.k[0] - fp0;
		b1 = tp2.k[1] - fp1;
		b2 = tp2.k[2] - fp2;

		IVP_DOUBLE c0 = b1 * a2 - a1 * b2;
		IVP_DOUBLE c1 = b2 * a0 - a2 * b0;
		IVP_DOUBLE c2 = b0 * a1 - a0 * b1;

		this.k[0] = c0;
		this.k[1] = c1;
		this.k[2] = c2;
		this.hesse_val = -(this.k[0] * fp0 +
			this.k[1] * fp1 + this.k[2] * fp2);
	}

	public void normize_hesse()
	{
		IVP_DOUBLE l = 1.0f / this.real_length();
		this.mult(l);
		hesse_val *= l;
	}

	public void calc_an_orthogonal(in IVP_U_Point ip)
	{
		this.set(in ip);

		int max_pos = 0;
		IVP_DOUBLE max = 0.0f;
		int i;
		for (i = 2; i >= 0; i--)
		{
			IVP_DOUBLE h1 = IVP_Inline_Math.fabsd(k[i]);
			if (h1 > max)
			{
				max = h1;
				max_pos = i;
			}
		}
		k[max_pos] *= -1;
		IVP_DOUBLE h;
		int other_pos = max_pos - 1;
		if (other_pos < 0) other_pos = 2;
		h = k[max_pos];
		k[max_pos] = k[other_pos];
		k[other_pos] = h;

		this.calc_cross_product(in this, in ip);
	}
}

public partial struct IVP_U_Matrix
{
	public void init()
	{
		this = default;
		set_elem(0, 0, 1.0f);
		set_elem(1, 1, 1.0f);
		set_elem(2, 2, 1.0f);
	}

	public readonly void mmult4(in IVP_U_Matrix mb, ref IVP_U_Matrix m_out)
	{
		inline_mmult4(in mb, ref m_out);
	}

	public readonly void mimult4(in IVP_U_Matrix mb, ref IVP_U_Matrix m_out)
	{
		inline_mimult4(in mb, ref m_out);
	}

	public void set_transpose(in IVP_U_Matrix @in)
	{
		set_elem(0, 0, @in.get_elem(0, 0));
		set_elem(1, 1, @in.get_elem(1, 1));
		set_elem(2, 2, @in.get_elem(2, 2));
		for (int i = 1; i < 3; i++)
		{
			for (int j = 0; j < i; j++)
			{
				IVP_DOUBLE v = @in.get_elem(i, j);
				set_elem(i, j, @in.get_elem(j, i));
				set_elem(j, i, v);
			}
		}

		IVP_U_Point v_shift_korr = default;
		this.vmult3(in @in.vv, ref v_shift_korr);
		vv.set_negative(in v_shift_korr);
	}

	public readonly void vimult4(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		inline_vimult4(in p_in, ref p_out);
	}

	public readonly void vmult4(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		inline_vmult4(in p_in, ref p_out);
	}

	public readonly void vmult3(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		inline_vmult3(in p_in, ref p_out);
	}

	public readonly void vimult3(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		inline_vimult3(in p_in, ref p_out);
	}
}
