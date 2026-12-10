using System;

namespace Liberty.Physics;

public partial struct IVP_U_Quat
{
	public void get_angles(ref IVP_U_Float_Point angles_out)
	{
		IVP_DOUBLE f = 2.0f;
		angles_out.k[0] = f * IVP_Inline_Math.asind(x);
		angles_out.k[1] = f * IVP_Inline_Math.asind(y);
		angles_out.k[2] = f * IVP_Inline_Math.asind(z);
	}

	private static IVP_FLOAT ivp_very_fast_sin(IVP_FLOAT x)
	{
		return x - x * x * x * (1.0f / 6.0f);
	}

	public void set_very_fast_multiple(in IVP_U_Float_Point angles, IVP_DOUBLE factor)
	{
		IVP_DOUBLE f = factor * .5f;
		x = ivp_very_fast_sin(angles.k[0] * f);
		y = ivp_very_fast_sin(angles.k[1] * f);
		z = ivp_very_fast_sin(angles.k[2] * f);
		w = IVP_Inline_Math.sqrtd(1.0f - (x * x + y * y + z * z));
	}

	public void set_fast_multiple_with_clip(in IVP_U_Float_Point angles, IVP_DOUBLE factor)
	{
		IVP_DOUBLE f = factor * .5f;
		x = IVP_Inline_Math.ivp_sinf(angles.k[0] * f);
		y = IVP_Inline_Math.ivp_sinf(angles.k[1] * f);
		z = IVP_Inline_Math.ivp_sinf(angles.k[2] * f);

		IVP_DOUBLE qlen = x * x + y * y + z * z;
		if (qlen > 1.0f)
		{
			IVP_DOUBLE ilen = (1.0f - P_RES_EPS) / IVP_Inline_Math.sqrtd(qlen);
			x *= ilen;
			y *= ilen;
			z *= ilen;
			qlen = x * x + y * y + z * z;
		}
		w = IVP_Inline_Math.sqrtd(1.0f - qlen);
	}

	public readonly void set_matrix(ref IVP_U_Matrix3 mat)
	{
		IVP_DOUBLE wx, wy, wz, xx, yy, yz, xy, xz, zz, x2, y2, z2;

		x2 = this.x + this.x; y2 = this.y + this.y; z2 = this.z + this.z;
		xx = this.x * x2; xy = this.x * y2; xz = this.x * z2;
		yy = this.y * y2; yz = this.y * z2; zz = this.z * z2;
		wx = this.w * x2; wy = this.w * y2; wz = this.w * z2;

		mat.set_elem(0, 0, 1.0f - (yy + zz));
		mat.set_elem(0, 1, xy - wz);
		mat.set_elem(0, 2, xz + wy);

		mat.set_elem(1, 0, xy + wz);
		mat.set_elem(1, 1, 1.0f - (xx + zz));
		mat.set_elem(1, 2, yz - wx);

		mat.set_elem(2, 0, xz - wy);
		mat.set_elem(2, 1, yz + wx);
		mat.set_elem(2, 2, 1.0f - (xx + yy));
	}

	public void set_quaternion(in IVP_U_Matrix3 m)
	{
		IVP_DOUBLE tr = m.get_elem(0, 0) + m.get_elem(1, 1) + m.get_elem(2, 2);

		if (tr > 0.0f)
		{
			IVP_DOUBLE s = IVP_Inline_Math.sqrtd(tr + 1.0f);

			this.w = 0.5f * s;

			s = 0.5f / s;

			this.x = (m.get_elem(2, 1) - m.get_elem(1, 2)) * s;
			this.y = (m.get_elem(0, 2) - m.get_elem(2, 0)) * s;
			this.z = (m.get_elem(1, 0) - m.get_elem(0, 1)) * s;
		}
		else
		{
			Span<IVP_DOUBLE> q = stackalloc IVP_DOUBLE[4];
			int i, j, k;
			Span<int> nxt = [1, 2, 0];

			i = 0;

			if (m.get_elem(1, 1) > m.get_elem(0, 0)) i = 1;
			if (m.get_elem(2, 2) > m.get_elem(i, i)) i = 2;

			j = nxt[i];
			k = nxt[j];

			IVP_DOUBLE s = IVP_Inline_Math.sqrtd(m.get_elem(i, i) - (m.get_elem(j, j) + m.get_elem(k, k)) + 1.0f);

			q[i] = s * 0.5f;

			if (s != 0.0f) s = 0.5f / s;

			q[3] = (m.get_elem(k, j) - m.get_elem(j, k)) * s;
			q[j] = (m.get_elem(j, i) + m.get_elem(i, j)) * s;
			q[k] = (m.get_elem(k, i) + m.get_elem(i, k)) * s;

			this.x = q[0];
			this.y = q[1];
			this.z = q[2];
			this.w = q[3];
		}
		this.normize_quat();
	}

	public void set_interpolate_smoothly(in IVP_U_Quat from, in IVP_U_Quat to, IVP_DOUBLE t)
	{
		IVP_DOUBLE cosom = from.x * to.x + from.y * to.y + from.z * to.z
			+ from.w * to.w;

		IVP_FLOAT sign;
		if (cosom > 0.0f)
		{
			sign = 1.0f;
		}
		else
		{
			cosom = -cosom;
			sign = -1.0f;
		}

		if (cosom < 1.0f - 0.001f )
		{
			IVP_DOUBLE scale0, scale1;
			IVP_DOUBLE omega = IVP_Inline_Math.acosd(cosom);
			IVP_DOUBLE i_sinom = 1.0f / IVP_Inline_Math.sqrtd(1.0f - cosom * cosom);
			scale0 = IVP_Inline_Math.sind((1.0f - t) * omega) * i_sinom;
			scale1 = IVP_Inline_Math.sind(t * omega) * i_sinom * sign;
			this.x = scale0 * from.x + scale1 * to.x;
			this.y = scale0 * from.y + scale1 * to.y;
			this.z = scale0 * from.z + scale1 * to.z;
			this.w = scale0 * from.w + scale1 * to.w;
		}
		else
		{
			this.x = from.x + t * (sign * to.x - from.x);
			this.y = from.y + t * (sign * to.y - from.y);
			this.z = from.z + t * (sign * to.z - from.z);
			this.w = from.w + t * (sign * to.w - from.w);
			this.normize_correct_step(3);
		}
	}

	public void normize_quat()
	{
		IVP_DOUBLE dist, square;
		square = this.x * this.x + this.y * this.y + this.z * this.z
			+ this.w * this.w;

		if (square > P_DOUBLE_EPS)
		{
			dist = (IVP_DOUBLE)(1.0f / IVP_Inline_Math.sqrtd(square));
			this.x *= dist;
			this.y *= dist;
			this.z *= dist;
			this.w *= dist;
		}
	}

	public void fast_normize_quat()
	{
		IVP_DOUBLE square;
		square = this.x * this.x + this.y * this.y + this.z * this.z + this.w * this.w;
		if (IVP_Inline_Math.fabsd(1.0f - (square)) > P_DOUBLE_RES)
		{
			IVP_DOUBLE factor = 1.5f - 0.5f * square;
			do
			{
				factor += 0.5f * (1.0f - (factor * factor * square));
			} while (IVP_Inline_Math.fabsd(1.0f - (factor * factor * square)) > P_DOUBLE_RES);
			this.x *= factor;
			this.y *= factor;
			this.z *= factor;
			this.w *= factor;
		}
	}

	public void set_invert_unit_quat(in IVP_U_Quat q1)
	{
		this.x = -q1.x;
		this.y = -q1.y;
		this.z = -q1.z;
		this.w = q1.w;
	}

	public void set_mult_quat(in IVP_U_Quat q1, in IVP_U_Quat q2)
	{
		this.inline_set_mult_quat(in q1, in q2);
	}

	public void set_div_unit_quat(in IVP_U_Quat q1, in IVP_U_Quat q2)
	{
		IVP_U_Quat q = default;
		q.set_invert_unit_quat(in q2);
		this.inline_set_mult_quat(in q1, in q);
	}

	public void set_invert_mult(in IVP_U_Quat q1, in IVP_U_Quat q2)
	{
		IVP_U_Quat q = default;
		q.set_invert_unit_quat(in q1);
		this.inline_set_mult_quat(in q, in q2);
	}
}
