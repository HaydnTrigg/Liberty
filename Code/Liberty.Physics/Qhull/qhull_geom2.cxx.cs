using System;

using static Liberty.Physics.qhull_geom2_cxx;

namespace Liberty.Physics;

internal static class qhull_geom2_cxx
{
	internal static int qh_rand_seed = 1;

	internal const int qh_rand_a = 16807;
	internal const int qh_rand_m = 2147483647;
	internal const int qh_rand_q = 127773;
	internal const int qh_rand_r = 2836;
}

public static partial class qhull_geom
{

	public static realT qh_determinant(realT[][] rows, int dim, ref bool nearzero)
	{
		realT det = 0;
		int i;
		bool sign = false;

		nearzero = false;
		if (dim < 2)
		{
			ivp_message("qhull internal error (qh_determinate): only implemented for dimension >= 2\n");
			qh_errexit(qh_ERRqhull);
		}
		else if (dim == 2)
		{
			det = det2_(rows[0][0], rows[0][1],
				rows[1][0], rows[1][1]);
			if (fabs_(det) < qh.NEARzero[1])
				nearzero = true;
		}
		else if (dim == 3)
		{
			det = det3_(rows[0][0], rows[0][1], rows[0][2],
				rows[1][0], rows[1][1], rows[1][2],
				rows[2][0], rows[2][1], rows[2][2]);
			if (fabs_(det) < qh.NEARzero[2])
				nearzero = true;
		}
		else
		{
			qh_gausselim(rows, dim, dim, ref sign, ref nearzero);
			det = 1.0;
			for (i = dim; i-- != 0;)
				det *= (rows[i])[i];
			if (sign)
				det = -det;
		}
		return det;
	}

	public static void qh_detroundoff()
	{
		qh.MINdenom_1 = fmax_(1.0 / REALmax, REALmin);
		qh.MINdenom = qh.MINdenom_1 * qh.MAXabs_coord;
		qh.MINdenom_1_2 = sqrt(qh.MINdenom_1 * qh_DIM);
		qh.MINdenom_2 = qh.MINdenom_1_2 * qh.MAXabs_coord;
		qh.premerge_centrum += 2 * qh.DISTround;
		{
			realT maxrho;

			qh.ONEmerge = qh.DISTround;
			maxrho = qh_DIM * qh.premerge_centrum + qh.DISTround;
			if (qh.ONEmerge < maxrho) qh.ONEmerge = maxrho;
		}
		qh.NEARinside = qh.ONEmerge * qh_RATIOnearinside;
		if (qh.JOGGLEmax < qh.DISTround)
		{
			ivp_message($"qhull error: the joggle for 'QJn', {qh_printf_g(qh.JOGGLEmax, 0, 2)}, is below roundoff for distance computations, {qh_printf_g(qh.DISTround, 0, 2)}\n");
			qh_errexit(qh_ERRinput);
		}
		if (qh.MINvisible > REALmax / 2)
		{
			qh.MINvisible = qh.premerge_centrum;
			if (qh.MINvisible > qh.MINoutside)
				qh.MINvisible = qh.MINoutside;
		}
		if (qh.MAXcoplanar > REALmax / 2)
		{
			qh.MAXcoplanar = qh.MINvisible;
		}
		qh.WIDEfacet = qh.MINoutside;
		if (qh.WIDEfacet < (qh_WIDEcoplanar * qh.MAXcoplanar)) qh.WIDEfacet = (qh_WIDEcoplanar * qh.MAXcoplanar);
		if (qh.WIDEfacet < (qh_WIDEcoplanar * qh.MINvisible)) qh.WIDEfacet = (qh_WIDEcoplanar * qh.MINvisible);
		if (qh.MINvisible > qh.MINoutside + 3 * REALepsilon)
			ivp_message($"qhull input warning: minimum visibility V{qh_printf_g(qh.MINvisible, 0, 2)} is greater than \nminimum outside W{qh_printf_g(qh.MINoutside, 0, 2)}.  Flipped facets are likely.\n");
		qh.max_vertex = qh.DISTround;
		qh.min_vertex = -qh.DISTround;
	}

	public static realT qh_detsimplex(pointT[] apex, setT? points, int dim, ref bool nearzero)
	{
		pointT[] point;
		int pointp;
		coordT[][] rows;
		int k, i = 0;
		realT det;

		rows = qh.gm_row;
		point = null; if (points != null) for (pointp = 0; (point = qh_elempoint(points.e[pointp++].p)) != null;)
		{
			if (i == dim)
				break;
			coordT[] gmcoord = rows[i] = qh.gm_matrix[i];
			i++;
			for (k = 0; k < dim; k++)
				gmcoord[k] = point[k] - apex[k];
		}
		if (i < dim)
		{
			ivp_message($"qhull internal error (qh_detsimplex): #points {i} < dimension {dim}\n");
			qh_errexit(qh_ERRqhull);
		}
		det = qh_determinant(rows, dim, ref nearzero);
		return det;
	}

	public static realT qh_divzero(realT numer, realT denom, realT mindenom1, ref bool zerodiv)
	{
		realT temp, numerx, denomx;

		if (numer < mindenom1 && numer > -mindenom1)
		{
			numerx = fabs_(numer);
			denomx = fabs_(denom);
			if (numerx < denomx)
			{
				zerodiv = false;
				return numer / denom;
			}
			else
			{
				zerodiv = true;
				return 0.0;
			}
		}
		temp = denom / numer;
		if (temp > mindenom1 || temp < -mindenom1)
		{
			zerodiv = false;
			return numer / denom;
		}
		else
		{
			zerodiv = true;
			return 0.0;
		}
	}

	public static bool qh_findbestsharp(pointT[] point, ref facetT? bestfacet, ref realT bestdist)
	{
		facetT? facet;
		realT dist = 0;
		bool issharp = false;
		int[] quadrant;
		int k;

		quadrant = new int[qh_DIM];
		if (qh.newfacet_list != null) for (facet = qh.newfacet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet == qh.newfacet_list)
			{
				for (k = qh_DIM; k-- != 0;)
					quadrant[k] = (facet.normal[k] > 0) ? 1 : 0;
			}
			else if (!issharp)
			{
				for (k = qh_DIM; k-- != 0;)
				{
					if (quadrant[k] != ((facet.normal[k] > 0) ? 1 : 0))
					{
						issharp = true;
						break;
					}
				}
			}
			if (facet.visitid != qh.visit_id)
			{
				qh_distplane(point, facet, ref dist);
				if (dist > bestdist)
				{
					if (!facet.upperdelaunay || dist > qh.MINoutside)
					{
						bestdist = dist;
						bestfacet = facet;
					}
				}
			}
		}
		return issharp;
	}

	public static void qh_joggleinput()
	{
		int i, k;
		realT randr, randa, randb;

		qh.input_points = qh.first_point;
		qh.first_point = new pointT[qh.num_points][];
		_ = qh_RANDOMint;
		randa = 2.0 * qh.JOGGLEmax / qh_RANDOMmax;
		randb = -qh.JOGGLEmax;
		for (i = 0; i < qh.num_points; i++)
		{
			qh.first_point[i] = new pointT[qh_DIM];
			for (k = 0; k < qh_DIM; k++)
			{
				randr = qh_RANDOMint;
				qh.first_point[i][k] = qh.input_points[i][k] + (randr * randa + randb);
			}
		}
	}

	public static int qh_maxabsval(realT[] normal, int dim)
	{
		realT maxval = -REALmax;
		int maxp = -1, colp;
		realT absval;
		int k;

		for (k = dim, colp = 0; k-- != 0; colp++)
		{
			absval = fabs_(normal[colp]);
			if (absval > maxval)
			{
				maxval = absval;
				maxp = colp;
			}
		}
		return maxp;
	}

	public static setT? qh_maxmin(pointT[][] points, int numpoints, int dimension)
	{
		int k, i;
		realT maxcoord, temp;
		pointT[] minimum, maximum, point;
		setT? set;

		qh.max_outside = 0.0;
		qh.MAXabs_coord = 0.0;
		qh.MAXwidth = -REALmax;
		qh.MAXsumcoord = 0.0;
		qh.min_vertex = 0.0;
		qh.WAScoplanar = false;
		qh.ZEROall_ok = true;
		set = qh_settemp(2 * dimension);
		for (k = 0; k < dimension; k++)
		{
			minimum = maximum = points[0];
			for (i = 0; i < numpoints; i++)
			{
				point = points[i];
				if (maximum[k] < point[k])
					maximum = point;
				else if (minimum[k] > point[k])
					minimum = point;
			}
			maxcoord = fmax_(maximum[k], -minimum[k]);
			temp = maximum[k] - minimum[k];
			if (qh.MAXwidth < temp) qh.MAXwidth = temp;
			if (qh.MAXabs_coord < maxcoord) qh.MAXabs_coord = maxcoord;
			qh.MAXsumcoord += maxcoord;
			qh_setappend(ref set, qh_pointelem(maximum));
			qh_setappend(ref set, qh_pointelem(minimum));
			qh.NEARzero[k] = 80 * qh.MAXsumcoord * REALepsilon;
		}
		return set;
	}

	public static void qh_maxsimplex(int dim, setT? maxpoints, pointT[][] points, int numpoints, ref setT? simplex)
	{
		pointT[] point, maxpoint, minx = null, maxx = null;
		int pointp, i;
		bool nearzero = false, maxnearzero = false;
		int k, sizinit;
		realT maxdet = -REALmax, det, mincoord = REALmax, maxcoord = -REALmax;

		sizinit = qh_setsize(simplex);
		if (sizinit < 2)
		{
			if (qh_setsize(maxpoints) >= 2)
			{
				point = null; if (maxpoints != null) for (pointp = 0; (point = qh_elempoint(maxpoints.e[pointp++].p)) != null;)
				{
					if (maxcoord < point[0])
					{
						maxcoord = point[0];
						maxx = point;
					}
					if (mincoord > point[0])
					{
						mincoord = point[0];
						minx = point;
					}
				}
			}
			else
			{
				for (i = 0; i < numpoints; i++)
				{
					point = points[i];
					if (maxcoord < point[0])
					{
						maxcoord = point[0];
						maxx = point;
					}
					if (mincoord > point[0])
					{
						mincoord = point[0];
						minx = point;
					}
				}
			}
			qh_setunique(ref simplex, qh_pointelem(minx));
			if (qh_setsize(simplex) < 2)
				qh_setunique(ref simplex, qh_pointelem(maxx));
			sizinit = qh_setsize(simplex);
			if (sizinit < 2)
			{
				if (qh.setplanes > qh_DIM + 1)
				{
					qh_errexit(qh_ERRprec);
				}
				else
				{
					qh_errexit(qh_ERRinput);
				}
			}
		}
		for (k = sizinit; k < dim + 1; k++)
		{
			maxpoint = null;
			maxdet = -REALmax;
			point = null; if (maxpoints != null) for (pointp = 0; (point = qh_elempoint(maxpoints.e[pointp++].p)) != null;)
			{
				if (!qh_setin(simplex, qh_pointelem(point)))
				{
					det = qh_detsimplex(point, simplex, k, ref nearzero);
					if ((det = fabs_(det)) > maxdet)
					{
						maxdet = det;
						maxpoint = point;
						maxnearzero = nearzero;
					}
				}
			}
			if (maxpoint == null || maxnearzero)
			{
				for (i = 0; i < numpoints; i++)
				{
					point = points[i];
					if (!qh_setin(simplex, qh_pointelem(point)))
					{
						det = qh_detsimplex(point, simplex, k, ref nearzero);
						if ((det = fabs_(det)) > maxdet)
						{
							maxdet = det;
							maxpoint = point;
							maxnearzero = nearzero;
						}
					}
				}
			}
			if (maxpoint == null)
			{
				ivp_message("qhull internal error (qh_maxsimplex): not enough points available\n");
				qh_errexit(qh_ERRqhull);
			}
			qh_setappend(ref simplex, qh_pointelem(maxpoint));
		}
	}

	public static bool qh_orientoutside(facetT? facet)
	{
		int k;
		realT dist = 0;

		qh_distplane(qh.interior_point, facet, ref dist);
		if (dist > 0)
		{
			for (k = qh_DIM; k-- != 0;)
				facet!.normal[k] = -facet.normal[k];
			facet!.offset = -facet.offset;
			return true;
		}
		return false;
	}

	public static int qh_rand()
	{
		int lo, hi, test;
		int seed = qh_rand_seed;

		hi = seed / qh_rand_q;
		lo = seed % qh_rand_q;
		test = unchecked(qh_rand_a * lo - qh_rand_r * hi);
		if (test > 0)
			seed = test;
		else
			seed = unchecked(test + qh_rand_m);
		qh_rand_seed = seed;
		return seed;
	}

	public static void qh_srand(int seed)
	{
		if (seed < 1)
			qh_rand_seed = 1;
		else if (seed >= qh_rand_m)
			qh_rand_seed = qh_rand_m - 1;
		else
			qh_rand_seed = seed;
	}
}

public static partial class qhull
{
}
