namespace Liberty.Physics;

public partial struct IVP_U_Float_Point
{
	public void set_to_zero()
	{
		k[0] = 0.0f;
		k[1] = 0.0f;
		k[2] = 0.0f;
	}

	public void set(in IVP_U_Float_Point p_source)
	{
		IVP_DOUBLE a = p_source.k[0];
		IVP_DOUBLE b = p_source.k[1];
		IVP_DOUBLE c = p_source.k[2];
		k[0] = (IVP_FLOAT)a;
		k[1] = (IVP_FLOAT)b;
		k[2] = (IVP_FLOAT)c;
	}

	public void set_multiple(in IVP_U_Float_Point v, IVP_DOUBLE f)
	{
		IVP_DOUBLE a = v.k[0] * f;
		IVP_DOUBLE b = v.k[1] * f;
		IVP_DOUBLE c = v.k[2] * f;
		k[0] = (IVP_FLOAT)a;
		k[1] = (IVP_FLOAT)b;
		k[2] = (IVP_FLOAT)c;
	}

	public void set_negative(in IVP_U_Float_Point p_source)
	{
		IVP_DOUBLE a = p_source.k[0];
		IVP_DOUBLE b = p_source.k[1]; a = -a;
		IVP_DOUBLE c = p_source.k[2]; b = -b;
		c = -c;
		k[0] = (IVP_FLOAT)a;
		k[1] = (IVP_FLOAT)b;
		k[2] = (IVP_FLOAT)c;
	}

	public void mult(IVP_DOUBLE factor)
	{
		IVP_DOUBLE a, b, c;
		a = k[0] * factor;
		b = k[1] * factor;
		c = k[2] * factor;
		k[0] = (IVP_FLOAT)a; k[1] = (IVP_FLOAT)b; k[2] = (IVP_FLOAT)c;
	}

	public readonly IVP_DOUBLE dot_product(in IVP_U_Float_Point v2)
	{
		return k[0] * v2.k[0] + k[1] * v2.k[1] + k[2] * v2.k[2];
	}

	public void add_multiple(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2, IVP_DOUBLE factor2)
	{
		IVP_DOUBLE a, b, c;

		a = v2.k[0] * factor2;
		b = v2.k[1] * factor2; a += v1.k[0];
		c = v2.k[2] * factor2; b += v1.k[1];
		c += v1.k[2];
		k[0] = a;
		k[1] = b;
		k[2] = c;
	}

	public void set_pairwise_mult(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		IVP_DOUBLE a, b, c;
		a = v1.k[0] * v2.k[0];
		b = v1.k[1] * v2.k[1];
		c = v1.k[2] * v2.k[2];

		k[0] = a;
		k[1] = b;
		k[2] = c;
	}

	public void add(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		IVP_DOUBLE a = v1.k[0] + v2.k[0];
		IVP_DOUBLE b = v1.k[1] + v2.k[1];
		IVP_DOUBLE c = v1.k[2] + v2.k[2];
		k[0] = (IVP_FLOAT)a; k[1] = (IVP_FLOAT)b; k[2] = (IVP_FLOAT)c;
	}

	public void subtract(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		IVP_DOUBLE a, b, c;
		a = v1.k[0] - v2.k[0];
		b = v1.k[1] - v2.k[1];
		c = v1.k[2] - v2.k[2];

		k[0] = (IVP_FLOAT)a;
		k[1] = (IVP_FLOAT)b;
		k[2] = (IVP_FLOAT)c;
	}

	public void inline_subtract_and_mult(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2, IVP_DOUBLE factor)
	{
		IVP_DOUBLE a, b, c;
		a = (v1.k[0] - v2.k[0]);
		b = (v1.k[1] - v2.k[1]); a *= factor;
		c = (v1.k[2] - v2.k[2]); b *= factor;
		c *= factor;
		k[0] = a;
		k[1] = b;
		k[2] = c;
	}

	public readonly IVP_DOUBLE quad_length()
	{
		return k[0] * k[0] + k[1] * k[1] + k[2] * k[2];
	}

	public readonly IVP_DOUBLE quad_distance_to(in IVP_U_Float_Point p)
	{
		IVP_DOUBLE a = k[0] - p.k[0];
		IVP_DOUBLE b = k[1] - p.k[1];
		IVP_DOUBLE c = k[2] - p.k[2];
		a *= a; b *= b; c *= c;
		return a + b + c;
	}

	public readonly IVP_DOUBLE get_dist(in IVP_U_Float_Point p)
	{
		return this.dot_product(in p) + hesse_val;
	}

	public void inline_calc_cross_product(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		IVP_DOUBLE a = v1.k[1] * v2.k[2];
		IVP_DOUBLE a2 = v2.k[1] * v1.k[2];
		IVP_DOUBLE b = v1.k[2] * v2.k[0];
		IVP_DOUBLE b2 = v2.k[2] * v1.k[0]; a -= a2;
		IVP_DOUBLE c = v1.k[0] * v2.k[1];
		IVP_DOUBLE c2 = v2.k[0] * v1.k[1]; b -= b2;
		k[0] = (IVP_FLOAT)a; k[1] = (IVP_FLOAT)b; c -= c2;
		k[2] = (IVP_FLOAT)c;
	}

	public void inline_calc_cross_product_and_normize(in IVP_U_Float_Point v1, in IVP_U_Float_Point v2)
	{
		IVP_DOUBLE a = v1.k[1] * v2.k[2];
		IVP_DOUBLE a2 = v2.k[1] * v1.k[2];
		IVP_DOUBLE b = v1.k[2] * v2.k[0];
		IVP_DOUBLE b2 = v2.k[2] * v1.k[0]; a -= a2;
		IVP_DOUBLE c = v1.k[0] * v2.k[1];
		IVP_DOUBLE c2 = v2.k[0] * v1.k[1]; b -= b2;
		k[0] = (IVP_FLOAT)a; k[1] = (IVP_FLOAT)b; c -= c2;
		k[2] = (IVP_FLOAT)c;
		this.normize();
	}

	public void inline_set_vert_to_area_defined_by_three_points(in IVP_U_Float_Point tp0, in IVP_U_Float_Point tp1, in IVP_U_Float_Point tp2)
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
	}
}

public partial struct IVP_U_Matrix
{
	public readonly void inline_vimult4(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		IVP_DOUBLE a = p_in.k[0] - vv.k[0];
		IVP_DOUBLE b = p_in.k[1] - vv.k[1];
		IVP_DOUBLE c = p_in.k[2] - vv.k[2];

		p_out.k[0] = get_elem(0, 0) * a + get_elem(1, 0) * b + get_elem(2, 0) * c;
		p_out.k[1] = get_elem(0, 1) * a + get_elem(1, 1) * b + get_elem(2, 1) * c;
		p_out.k[2] = get_elem(0, 2) * a + get_elem(1, 2) * b + get_elem(2, 2) * c;
	}

	public readonly void inline_vmult3(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		IVP_DOUBLE a = get_elem(0, 0) * p_in.k[0] + get_elem(0, 1) * p_in.k[1] + get_elem(0, 2) * p_in.k[2];
		IVP_DOUBLE b = get_elem(1, 0) * p_in.k[0] + get_elem(1, 1) * p_in.k[1] + get_elem(1, 2) * p_in.k[2];
		IVP_DOUBLE c = get_elem(2, 0) * p_in.k[0] + get_elem(2, 1) * p_in.k[1] + get_elem(2, 2) * p_in.k[2];
		p_out.k[0] = (IVP_FLOAT)a; p_out.k[1] = (IVP_FLOAT)b; p_out.k[2] = (IVP_FLOAT)c;
	}

	public readonly void inline_vimult3(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		IVP_DOUBLE a = get_elem(0, 0) * p_in.k[0] + get_elem(1, 0) * p_in.k[1] + get_elem(2, 0) * p_in.k[2];
		IVP_DOUBLE b = get_elem(0, 1) * p_in.k[0] + get_elem(1, 1) * p_in.k[1] + get_elem(2, 1) * p_in.k[2];
		IVP_DOUBLE c = get_elem(0, 2) * p_in.k[0] + get_elem(1, 2) * p_in.k[1] + get_elem(2, 2) * p_in.k[2];
		p_out.k[0] = (IVP_FLOAT)a; p_out.k[1] = (IVP_FLOAT)b; p_out.k[2] = (IVP_FLOAT)c;
	}

	public readonly void inline_vmult4(in IVP_U_Float_Point p_in, ref IVP_U_Float_Point p_out)
	{
		IVP_DOUBLE h = p_in.k[0];
		IVP_DOUBLE a = h * get_elem(0, 0);
		IVP_DOUBLE b = h * get_elem(1, 0);
		IVP_DOUBLE c = h * get_elem(2, 0);
		IVP_DOUBLE x, y;
		h = p_in.k[1]; x = h * get_elem(0, 1); y = h * get_elem(1, 1); a += x; x = h * get_elem(2, 1); b += y; c += x;
		h = p_in.k[2]; x = h * get_elem(0, 2); y = h * get_elem(1, 2); a += x; x = h * get_elem(2, 2); b += y; c += x;
		a += vv.k[0]; b += vv.k[1]; c += vv.k[2];
		p_out.k[0] = (IVP_FLOAT)a; p_out.k[1] = (IVP_FLOAT)b; p_out.k[2] = (IVP_FLOAT)c;
	}
}

public partial struct IVP_U_Quat
{
	public void init()
	{
		x = y = z = 0.0f;
		w = 1.0f;
	}

	public readonly IVP_DOUBLE acos_quat(in IVP_U_Quat q)
	{
		return x * q.x + y * q.y + z * q.z + w * q.w;
	}

	public void inline_set_mult_quat(in IVP_U_Quat q1, in IVP_U_Quat q2)
	{
		IVP_DOUBLE xx, yy, zz, ww;
		xx = q1.w * q2.x + q1.x * q2.w + q1.y * q2.z - q1.z * q2.y;
		yy = q1.w * q2.y + q1.y * q2.w + q1.z * q2.x - q1.x * q2.z;
		zz = q1.w * q2.z + q1.z * q2.w + q1.x * q2.y - q1.y * q2.x;
		ww = q1.w * q2.w - q1.x * q2.x - q1.y * q2.y - q1.z * q2.z;
		this.x = xx;
		this.y = yy;
		this.z = zz;
		this.w = ww;
	}

	public void normize_correct_step(int steps)
	{
		IVP_DOUBLE square = this.x * this.x + this.y * this.y + this.z * this.z + this.w * this.w;
		square *= 0.5f;
		IVP_DOUBLE factor = 1.5f - square;
		if (steps > 1) factor += 0.5f - (factor * factor * square);
		if (steps > 2) factor += 0.5f - (factor * factor * square);
		if (steps > 3) factor += 0.5f - (factor * factor * square);
		if (steps > 4) factor += 0.5f - (factor * factor * square);
		if (steps > 5) factor += 0.5f - (factor * factor * square);
		this.x *= factor;
		this.y *= factor;
		this.z *= factor;
		this.w *= factor;
	}

	public void set(in IVP_U_Quat source)
	{
		x = (IVP_FLOAT)source.x;
		y = (IVP_FLOAT)source.y;
		z = (IVP_FLOAT)source.z;
		w = (IVP_FLOAT)source.w;
	}
}
