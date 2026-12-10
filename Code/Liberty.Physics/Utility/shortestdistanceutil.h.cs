namespace Liberty.Physics;

public static class ShortestDistanceUtil
{
	public static void PointToEdge(in IVP_U_Point p, in IVP_U_Point s1, in IVP_U_Point s2, ref IVP_U_Point C)
	{
		IVP_U_Point l = default; l.set(in s1);
		IVP_U_Point d = default;
		l.subtract(in p);
		d.subtract(in s2, in s1);

		IVP_DOUBLE t = -(l.dot_product(in d) / d.dot_product(in d));

		if (t < 0.0f || t > 1.0f)
		{
			if (t < 0.0f)
			{
				t = 0.0f;
			}
			else
			{
				t = 1.0f;
			}
		}

		C.add_multiple(in s1, in d, t);
		return;
	}

	public static void PointToTriangle(in IVP_U_Point p, in IVP_U_Point t1, in IVP_U_Point t2, in IVP_U_Point t3, ref IVP_U_Point C)
	{
		IVP_U_Point edge1 = default, edge2 = default, edge3 = default;
		edge1.add_multiple(in t2, in t1, -1.0f);
		edge2.add_multiple(in t3, in t1, -1.0f);
		edge3.add_multiple(in t3, in t2, -1.0f);

#pragma warning disable CS0162
		for (int i = 0; i < 1; i++)
		{
			IVP_U_Point dir = default; dir.inline_calc_cross_product_and_normize(in edge2, in edge1);

			IVP_U_Point h = default; h.inline_calc_cross_product(in dir, in edge2);
			IVP_DOUBLE det = edge1.dot_product(in h);

			if (det > -0.00001f && det < 0.00001f)
			{
				return;
			}

			IVP_DOUBLE inv_det = 1.0f / det;
			IVP_U_Point s = default; s.add_multiple(in p, in t1, -1.0f);
			IVP_DOUBLE u = inv_det * s.dot_product(in h);

			IVP_U_Point q = default; q.inline_calc_cross_product(in s, in edge1);
			IVP_DOUBLE v = inv_det * dir.dot_product(in q);

			C.set_multiple(in t1, 1.0f - u - v);
			C.add_multiple(in t2, u);
			C.add_multiple(in t3, v);

			if (u < 0.0f || u > 1.0f)
				break;

			if (v < 0.0f || v > 1.0f)
				break;

			if (u + v > 1.0f)
				break;

			return;
		}
#pragma warning restore CS0162

		{
			IVP_U_Point cp1 = default, cp2 = default, cp3 = default;

			ShortestDistanceUtil.PointToEdge(in C, in t1, in t2, ref cp1);
			ShortestDistanceUtil.PointToEdge(in C, in t1, in t3, ref cp2);
			ShortestDistanceUtil.PointToEdge(in C, in t2, in t3, ref cp3);

			IVP_U_Point dv1 = default; dv1.add_multiple(in C, in cp1, -1.0f);
			IVP_U_Point dv2 = default; dv2.add_multiple(in C, in cp2, -1.0f);
			IVP_U_Point dv3 = default; dv3.add_multiple(in C, in cp3, -1.0f);

			IVP_DOUBLE ds1 = dv1.quad_length();
			IVP_DOUBLE ds2 = dv2.quad_length();
			IVP_DOUBLE ds3 = dv3.quad_length();

			if (ds1 <= ds2 && ds1 <= ds3)
				C.set(in cp1);
			else if (ds2 <= ds1 && ds2 <= ds3)
				C.set(in cp2);
			else if (ds3 <= ds1 && ds3 <= ds1)
				C.set(in cp3);
			else
				throw ivp_fatal_error();
		}

		return;
	}
}
