using System;

namespace Liberty.Physics;

public partial struct IVP_U_Matrix
{
	public readonly void inline_mimult3(in IVP_U_Matrix3 mb, ref IVP_U_Matrix3 m_out)
	{
		IVP_Array3<IVP_U_Point> col = default;
		this.get_col(IVP_INDEX_X, ref col[0]);
		this.get_col(IVP_INDEX_Y, ref col[1]);
		this.get_col(IVP_INDEX_Z, ref col[2]);
		for (int c = 0; c < 3; c++)
		{
			mb.inline_vimult3(in col[c], ref col[c]);
		}
		m_out.rows[0].set(in col[0]);
		m_out.rows[1].set(in col[1]);
		m_out.rows[2].set(in col[2]);
	}

	public readonly void inline_mmult3(in IVP_U_Matrix3 mb, ref IVP_U_Matrix3 m_out)
	{
		IVP_Array3<IVP_U_Point> row = default;
		for (int r = 0; r < 3; r++)
		{
			mb.inline_vimult3(in rows[r], ref row[r]);
		}
		m_out.rows[0].set(in row[0]);
		m_out.rows[1].set(in row[1]);
		m_out.rows[2].set(in row[2]);
	}

	public readonly void inline_mmult4(in IVP_U_Matrix mb, ref IVP_U_Matrix m_out)
	{
		IVP_U_Point v_shift_korr = default;
		this.vmult3(in mb.vv, ref v_shift_korr);
		inline_mmult3(in mb, ref m_out);
		m_out.vv.add(in this.vv, in v_shift_korr);
	}

	public readonly void inline_mimult4(in IVP_U_Matrix mb, ref IVP_U_Matrix m_out)
	{
		IVP_U_Point v_shift_korr = default;
		v_shift_korr.subtract(in mb.vv, in this.vv);
		this.vimult3(in v_shift_korr, ref m_out.vv);
		this.inline_mimult3(in mb, ref m_out);
	}

	public readonly void get_4x4_column_major(Span<IVP_FLOAT> o)
	{
		o[0] = get_elem(0, 0);
		o[1] = get_elem(1, 0);
		o[2] = get_elem(2, 0);
		o[3] = 0.0f;

		o[4] = get_elem(0, 1);
		o[5] = get_elem(1, 1);
		o[6] = get_elem(2, 1);
		o[7] = 0.0f;

		o[8] = get_elem(0, 2);
		o[9] = get_elem(1, 2);
		o[10] = get_elem(2, 2);
		o[11] = 0.0f;

		o[12] = vv.k[0];
		o[13] = vv.k[1];
		o[14] = vv.k[2];
		o[15] = 1.0f;
	}
}

public partial struct IVP_U_Quat
{
	public readonly IVP_DOUBLE inline_estimate_q_diff_to(in IVP_U_Float_Quat to)
	{
		IVP_DOUBLE cosom2 = this.x * to.x + this.y * to.y + this.z * to.z + this.w * to.w;
		IVP_DOUBLE qcosom2 = cosom2 * cosom2;
		IVP_DOUBLE qsin2 = 1 - qcosom2;
		return qsin2 * 2;
	}
}
