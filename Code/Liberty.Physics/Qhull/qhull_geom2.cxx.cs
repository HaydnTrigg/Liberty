using System;
using System.Runtime.CompilerServices;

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

public static unsafe partial class qhull_geom
{

	public static coordT* qh_copypoints(coordT* points, int numpoints, int dimension)
	{
		int size;
		coordT* newpoints;

		size = numpoints * dimension * sizeof(coordT);
		if ((newpoints = (coordT*)p_malloc((uint)size)) == null)
		{
			qh_errexit(qh_ERRmem, null, null);
		}
		Buffer.MemoryCopy(points, newpoints, size, size);
		return newpoints;
	}

	public static void qh_crossproduct(int dim, realT* vecA, realT* vecB, realT* vecC)
	{
		if (dim == 3)
		{
			vecC[0] = det2_(vecA[1], vecA[2],
				vecB[1], vecB[2]);
			vecC[1] = -det2_(vecA[0], vecA[2],
				vecB[0], vecB[2]);
			vecC[2] = det2_(vecA[0], vecA[1],
				vecB[0], vecB[1]);
		}
	}

	public static realT qh_determinant(realT** rows, int dim, ref boolT nearzero)
	{
		realT det = 0;
		int i;
		boolT sign = False;

		nearzero = False;
		if (dim < 2)
		{
			ivp_message("qhull internal error (qh_determinate): only implemented for dimension >= 2\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		else if (dim == 2)
		{
			det = det2_(rows[0][0], rows[0][1],
				rows[1][0], rows[1][1]);
			if (fabs_(det) < qh.NEARzero[1])
				nearzero = True;
		}
		else if (dim == 3)
		{
			det = det3_(rows[0][0], rows[0][1], rows[0][2],
				rows[1][0], rows[1][1], rows[1][2],
				rows[2][0], rows[2][1], rows[2][2]);
			if (fabs_(det) < qh.NEARzero[2])
				nearzero = True;
		}
		else
		{
			qh_gausselim(rows, dim, dim, ref sign, ref nearzero);
			det = 1.0;
			for (i = dim; i-- != 0;)
				det *= (rows[i])[i];
			if (sign != 0)
				det = -det;
		}
		return det;
	}

	public static realT qh_detjoggle(pointT* points, int numpoints, int dimension)
	{
		realT abscoord, distround, joggle, maxcoord, mincoord;
		pointT* point, pointtemp;
		realT maxabs = -REALmax;
		realT sumabs = 0;
		realT maxwidth = 0;
		int k;

		for (k = 0; k < dimension; k++)
		{
			if (qh.SCALElast != 0 && k == dimension - 1)
				abscoord = maxwidth;
			else if (qh.DELAUNAY != 0 && k == dimension - 1)
				abscoord = 2 * maxabs * maxabs;
			else
			{
				maxcoord = -REALmax;
				mincoord = REALmax;
				for (point = (points), pointtemp = (points) + qh.hull_dim * (numpoints); point < pointtemp; point += qh.hull_dim)
				{
					if ((maxcoord) < (point[k])) (maxcoord) = (point[k]);
					if ((mincoord) > (point[k])) (mincoord) = (point[k]);
				}
				if ((maxwidth) < (maxcoord - mincoord)) (maxwidth) = (maxcoord - mincoord);
				abscoord = fmax_(maxcoord, -mincoord);
			}
			sumabs += abscoord;
			if ((maxabs) < (abscoord)) (maxabs) = (abscoord);
		}
		distround = qh_distround(qh.hull_dim, maxabs, sumabs);
		joggle = distround * qh_JOGGLEdefault;
		if ((joggle) < (REALepsilon * qh_JOGGLEdefault)) (joggle) = (REALepsilon * qh_JOGGLEdefault);
		return joggle;
	}

	public static void qh_detroundoff()
	{
		qh_option("_max-width", null, qh.MAXwidth);
		if (qh.SETroundoff == 0)
		{
			qh.DISTround = qh_distround(qh.hull_dim, qh.MAXabs_coord, qh.MAXsumcoord);
			if (qh.RANDOMdist != 0)
				qh.DISTround += qh.RANDOMfactor * qh.MAXabs_coord;
			qh_option("Error-roundoff", null, qh.DISTround);
		}
		qh.MINdenom_1 = fmax_(1.0 / REALmax, REALmin);
		qh.MINdenom = qh.MINdenom_1 * qh.MAXabs_coord;
		qh.MINdenom_1_2 = sqrt(qh.MINdenom_1 * qh.hull_dim);
		qh.MINdenom_2 = qh.MINdenom_1_2 * qh.MAXabs_coord;
		qh.ANGLEround = 1.01 * qh.hull_dim * REALepsilon;
		if (qh.RANDOMdist != 0)
			qh.ANGLEround += qh.RANDOMfactor;
		if (qh.premerge_cos < REALmax / 2)
		{
			qh.premerge_cos -= qh.ANGLEround;
			if (qh.RANDOMdist != 0)
				qh_option("Angle-premerge-with-random", null, qh.premerge_cos);
		}
		if (qh.postmerge_cos < REALmax / 2)
		{
			qh.postmerge_cos -= qh.ANGLEround;
			if (qh.RANDOMdist != 0)
				qh_option("Angle-postmerge-with-random", null, qh.postmerge_cos);
		}
		qh.premerge_centrum += 2 * qh.DISTround;
		qh.postmerge_centrum += 2 * qh.DISTround;
		if (qh.RANDOMdist != 0 && (qh.MERGEexact != 0 || qh.PREmerge != 0))
			qh_option("Centrum-premerge-with-random", null, qh.premerge_centrum);
		if (qh.RANDOMdist != 0 && qh.POSTmerge != 0)
			qh_option("Centrum-postmerge-with-random", null, qh.postmerge_centrum);
		{
			realT maxangle = 1.0, maxrho;

			if ((maxangle) > (qh.premerge_cos)) (maxangle) = (qh.premerge_cos);
			if ((maxangle) > (qh.postmerge_cos)) (maxangle) = (qh.postmerge_cos);
			qh.ONEmerge = sqrt((double)qh.hull_dim) * qh.MAXwidth *
				sqrt(1.0 - maxangle * maxangle) + qh.DISTround;
			maxrho = qh.hull_dim * qh.premerge_centrum + qh.DISTround;
			if ((qh.ONEmerge) < (maxrho)) (qh.ONEmerge) = (maxrho);
			maxrho = qh.hull_dim * qh.postmerge_centrum + qh.DISTround;
			if ((qh.ONEmerge) < (maxrho)) (qh.ONEmerge) = (maxrho);
			if (qh.MERGING != 0)
				qh_option("_one-merge", null, qh.ONEmerge);
		}
		qh.NEARinside = qh.ONEmerge * qh_RATIOnearinside;
		if (qh.JOGGLEmax < REALmax / 2 && (qh.KEEPcoplanar != 0 || qh.KEEPinside != 0))
		{
			realT maxdist;

			qh.KEEPnearinside = True;
			maxdist = sqrt((double)qh.hull_dim) * qh.JOGGLEmax + qh.DISTround;
			maxdist = 2 * maxdist;
			if ((qh.NEARinside) < (maxdist)) (qh.NEARinside) = (maxdist);
		}
		if (qh.KEEPnearinside != 0)
			qh_option("_near-inside", null, qh.NEARinside);
		if (qh.JOGGLEmax < qh.DISTround)
		{
			ivp_message($"qhull error: the joggle for 'QJn', {qh_printf_g(qh.JOGGLEmax, 0, 2)}, is below roundoff for distance computations, {qh_printf_g(qh.DISTround, 0, 2)}\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.MINvisible > REALmax / 2)
		{
			if (qh.MERGING == 0)
				qh.MINvisible = qh.DISTround;
			else if (qh.hull_dim <= 3)
				qh.MINvisible = qh.premerge_centrum;
			else
				qh.MINvisible = qh_COPLANARratio * qh.premerge_centrum;
			if (qh.APPROXhull != 0 && qh.MINvisible > qh.MINoutside)
				qh.MINvisible = qh.MINoutside;
			qh_option("Visible-distance", null, qh.MINvisible);
		}
		if (qh.MAXcoplanar > REALmax / 2)
		{
			qh.MAXcoplanar = qh.MINvisible;
			qh_option("U-coplanar-distance", null, qh.MAXcoplanar);
		}
		if (qh.APPROXhull == 0)
		{
			qh.MINoutside = 2 * qh.MINvisible;
			if (qh.premerge_cos < REALmax / 2)
				if ((qh.MINoutside) < ((1 - qh.premerge_cos) * qh.MAXabs_coord)) (qh.MINoutside) = ((1 - qh.premerge_cos) * qh.MAXabs_coord);
			qh_option("Width-outside", null, qh.MINoutside);
		}
		qh.WIDEfacet = qh.MINoutside;
		if ((qh.WIDEfacet) < (qh_WIDEcoplanar * qh.MAXcoplanar)) (qh.WIDEfacet) = (qh_WIDEcoplanar * qh.MAXcoplanar);
		if ((qh.WIDEfacet) < (qh_WIDEcoplanar * qh.MINvisible)) (qh.WIDEfacet) = (qh_WIDEcoplanar * qh.MINvisible);
		qh_option("_wide-facet", null, qh.WIDEfacet);
		if (qh.MINvisible > qh.MINoutside + 3 * REALepsilon
			&& qh.BESToutside == 0 && qh.FORCEoutput == 0)
			ivp_message($"qhull input warning: minimum visibility V{qh_printf_g(qh.MINvisible, 0, 2)} is greater than \nminimum outside W{qh_printf_g(qh.MINoutside, 0, 2)}.  Flipped facets are likely.\n");
		qh.max_vertex = qh.DISTround;
		qh.min_vertex = -qh.DISTround;
	}

	public static realT qh_detsimplex(pointT* apex, setT? points, int dim, ref boolT nearzero)
	{
		pointT* coorda, coordp, gmcoord, point;
		int pointp;
		coordT** rows;
		int k, i = 0;
		realT det;

		zinc_(Zdetsimplex);
		gmcoord = qh.gm_matrix;
		rows = qh.gm_row;
		point = null; if (points != null) for (pointp = 0; (point = qh_elempoint(points.e[pointp++].p)) != null;)
		{
			if (i == dim)
				break;
			rows[i++] = gmcoord;
			coordp = point;
			coorda = apex;
			for (k = dim; k-- != 0;)
				*(gmcoord++) = *coordp++ - *coorda++;
		}
		if (i < dim)
		{
			ivp_message($"qhull internal error (qh_detsimplex): #points {i} < dimension {dim}\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		det = qh_determinant(rows, dim, ref nearzero);
		return det;
	}

	public static realT qh_distnorm(int dim, pointT* point, pointT* normal, ref realT offsetp)
	{
		coordT* normalp = normal, coordp = point;
		realT dist;
		int k;

		dist = offsetp;
		for (k = dim; k-- != 0;)
			dist += *(coordp++) * *(normalp++);
		return dist;
	}

	public static realT qh_distround(int dimension, realT maxabs, realT maxsumabs)
	{
		realT maxdistsum, maxround;

		maxdistsum = sqrt((double)dimension) * maxabs;
		if ((maxdistsum) > (maxsumabs)) (maxdistsum) = (maxsumabs);
		maxround = REALepsilon * (dimension * maxdistsum * 1.01 + maxabs);
		return maxround;
	}

	public static realT qh_divzero(realT numer, realT denom, realT mindenom1, ref boolT zerodiv)
	{
		realT temp, numerx, denomx;

		if (numer < mindenom1 && numer > -mindenom1)
		{
			numerx = fabs_(numer);
			denomx = fabs_(denom);
			if (numerx < denomx)
			{
				zerodiv = False;
				return numer / denom;
			}
			else
			{
				zerodiv = True;
				return 0.0;
			}
		}
		temp = denom / numer;
		if (temp > mindenom1 || temp < -mindenom1)
		{
			zerodiv = False;
			return numer / denom;
		}
		else
		{
			zerodiv = True;
			return 0.0;
		}
	}

	public static realT qh_facetarea(facetT? facet)
	{
		vertexT? apex;
		pointT* centrum;
		realT area = 0.0;
		ridgeT? ridge;
		int ridgep;

		if (facet!.simplicial != 0)
		{
			apex = (vertexT?)SETfirst_(facet.vertices!);
			area = qh_facetarea_simplex(qh.hull_dim, apex!.point, facet.vertices,
				apex, facet.toporient, facet.normal, ref facet.offset);
		}
		else
		{
			if (qh.CENTERtype == qh_AScentrum)
				centrum = facet.center;
			else
				centrum = qh_getcentrum(facet);
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				area += qh_facetarea_simplex(qh.hull_dim, centrum, ridge.vertices,
					null, (ridge.top == facet) ? True : False, facet.normal, ref facet.offset);
			if (qh.CENTERtype != qh_AScentrum)
				qh_memfree(centrum, qh.normal_size);
		}
		if (facet.upperdelaunay != 0 && qh.DELAUNAY != 0)
			area = -area;
		return area;
	}

	public static realT qh_facetarea_simplex(int dim, coordT* apex, setT? vertices, vertexT? notvertex, boolT toporient, coordT* normal, ref realT offset)
	{
		pointT* coorda, coordp, gmcoord;
		coordT** rows;
		coordT* normalp;
		int k, i = 0;
		realT area, dist;
		vertexT? vertex;
		int vertexp;
		boolT nearzero = False;

		gmcoord = qh.gm_matrix;
		rows = qh.gm_row;
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if (vertex == notvertex)
				continue;
			rows[i++] = gmcoord;
			coorda = apex;
			coordp = vertex.point;
			normalp = normal;
			if (notvertex != null)
			{
				for (k = dim; k-- != 0;)
					*(gmcoord++) = *coordp++ - *coorda++;
			}
			else
			{
				dist = offset;
				for (k = dim; k-- != 0;)
					dist += *coordp++ * *normalp++;
				if (dist < -qh.WIDEfacet)
				{
					zinc_(Znoarea);
					return 0.0;
				}
				coordp = vertex.point;
				normalp = normal;
				for (k = dim; k-- != 0;)
					*(gmcoord++) = (*coordp++ - dist * *normalp++) - *coorda++;
			}
		}
		if (i != dim - 1)
		{
			ivp_message($"qhull internal error (qh_facetarea_simplex): #points {i} != dim {dim} -1\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		rows[i] = gmcoord;
		if (qh.DELAUNAY != 0)
		{
			for (i = 0; i < dim - 1; i++)
				rows[i][dim - 1] = 0.0;
			for (k = dim; k-- != 0;)
				*(gmcoord++) = 0.0;
			rows[dim - 1][dim - 1] = -1.0;
		}
		else
		{
			normalp = normal;
			for (k = dim; k-- != 0;)
				*(gmcoord++) = *normalp++;
		}
		zinc_(Zdetsimplex);
		area = qh_determinant(rows, dim, ref nearzero);
		if (toporient != 0)
			area = -area;
		area *= qh.AREAfactor;
		return area;
	}

	public static pointT* qh_facetcenter(setT? vertices)
	{
		setT? points = qh_settemp(qh_setsize(vertices));
		vertexT? vertex;
		int vertexp;
		pointT* center;

		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
			qh_setappend(ref points, qh_pointelem(vertex.point));
		center = qh_voronoi_center(qh.hull_dim - 1, points);
		qh_settempfree(ref points);
		return center;
	}

	public static boolT qh_findbestsharp(pointT* point, ref facetT? bestfacet, ref realT bestdist, ref int numpart)
	{
		facetT? facet;
		realT dist = 0;
		boolT issharp = False;
		int* quadrant;
		int k;

		quadrant = (int*)qh_memalloc(qh.hull_dim * sizeof(int));
		if (qh.newfacet_list != null) for (facet = qh.newfacet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet == qh.newfacet_list)
			{
				for (k = qh.hull_dim; k-- != 0;)
					quadrant[k] = (facet.normal[k] > 0) ? 1 : 0;
			}
			else if (issharp == 0)
			{
				for (k = qh.hull_dim; k-- != 0;)
				{
					if (quadrant[k] != ((facet.normal[k] > 0) ? 1 : 0))
					{
						issharp = True;
						break;
					}
				}
			}
			if (facet.visitid != qh.visit_id)
			{
				qh_distplane(point, facet, ref dist);
				(numpart)++;
				if (dist > bestdist)
				{
					if (facet.upperdelaunay == 0 || dist > qh.MINoutside)
					{
						bestdist = dist;
						bestfacet = facet;
					}
				}
			}
		}
		qh_memfree(quadrant, qh.hull_dim * sizeof(int));
		return issharp;
	}

	public static facetT? qh_findgooddist(pointT* point, facetT? facetA, ref realT distp, ref facetT? facetlist)
	{
		realT bestdist = -REALmax, dist = 0;
		facetT? neighbor, bestfacet = null, facet;
		int neighborp;
		boolT goodseen = False;

		if (facetA!.good != 0)
		{
			zinc_(Zcheckpart);
			qh_distplane(point, facetA, ref bestdist);
			bestfacet = facetA;
			goodseen = True;
		}
		qh_removefacet(facetA);
		qh_appendfacet(facetA);
		facetlist = facetA;
		facetA.visitid = ++qh.visit_id;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == qh.visit_id)
					continue;
				neighbor.visitid = qh.visit_id;
				if (goodseen != 0 && neighbor.good == 0)
					continue;
				zinc_(Zcheckpart);
				qh_distplane(point, neighbor, ref dist);
				if (dist > 0)
				{
					qh_removefacet(neighbor);
					qh_appendfacet(neighbor);
					if (neighbor.good != 0)
					{
						goodseen = True;
						if (dist > bestdist)
						{
							bestdist = dist;
							bestfacet = neighbor;
						}
					}
				}
			}
		}
		if (bestfacet != null)
		{
			distp = bestdist;
			return bestfacet;
		}
		return null;
	}

	public static void qh_getarea(facetT? facetlist)
	{
		realT area;
		realT dist = 0;
		facetT? facet;

		if (qh.REPORTfreq != 0)
			ivp_message("computing area of each facet and volume of the convex hull\n");
		qh.totarea = qh.totvol = 0.0;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.normal == null)
				continue;
			if (facet.upperdelaunay != 0 && qh.ATinfinity != 0)
				continue;
			facet.f.area = area = qh_facetarea(facet);
			facet.isarea = True;
			if (qh.DELAUNAY != 0)
			{
				if (facet.upperdelaunay == qh.UPPERdelaunay)
					qh.totarea += area;
			}
			else
			{
				qh.totarea += area;
				qh_distplane(qh.interior_point, facet, ref dist);
				qh.totvol += -dist * area / qh.hull_dim;
			}
			if (qh.PRINTstatistics != 0)
			{
				wadd_(Wareatot, area);
				wmax_(Wareamax, area);
				wmin_(Wareamin, area);
			}
		}
	}

	public static boolT qh_inthresholds(coordT* normal, ref realT angle)
	{
		boolT within = True;
		int k;
		realT threshold;

		if (!Unsafe.IsNullRef(ref angle))
			angle = 0.0;
		for (k = 0; k < qh.hull_dim; k++)
		{
			threshold = qh.lower_threshold[k];
			if (threshold > -REALmax / 2)
			{
				if (normal[k] < threshold)
					within = False;
				if (!Unsafe.IsNullRef(ref angle))
				{
					threshold -= normal[k];
					angle += fabs_(threshold);
				}
			}
			if (qh.upper_threshold[k] < REALmax / 2)
			{
				threshold = qh.upper_threshold[k];
				if (normal[k] > threshold)
					within = False;
				if (!Unsafe.IsNullRef(ref angle))
				{
					threshold -= normal[k];
					angle += fabs_(threshold);
				}
			}
		}
		return within;
	}

	public static void qh_joggleinput()
	{
		int size, i, seed;
		coordT* coordp, inputp;
		realT randr, randa, randb;

		if (qh.input_points == null)
		{
			qh.input_points = qh.first_point;
			qh.input_malloc = qh.POINTSmalloc;
			size = qh.num_points * qh.hull_dim * sizeof(coordT);
			if ((qh.first_point = (coordT*)p_malloc((uint)size)) == null)
			{
				qh_errexit(qh_ERRmem, null, null);
			}
			qh.POINTSmalloc = True;
			if (qh.JOGGLEmax == 0.0)
			{
				qh.JOGGLEmax = qh_detjoggle(qh.input_points, qh.num_points, qh.hull_dim);
				qh_option("QJoggle", null, qh.JOGGLEmax);
			}
		}
		else
		{
			if (qh.RERUN == 0 && qh.build_cnt > qh_JOGGLEretry)
			{
				if (((qh.build_cnt - qh_JOGGLEretry - 1) % qh_JOGGLEagain) == 0)
				{
					realT maxjoggle = qh.MAXwidth * qh_JOGGLEmaxincrease;
					if (qh.JOGGLEmax < maxjoggle)
					{
						qh.JOGGLEmax *= qh_JOGGLEincrease;
						if ((qh.JOGGLEmax) > (maxjoggle)) (qh.JOGGLEmax) = (maxjoggle);
					}
				}
			}
			qh_option("QJoggle", null, qh.JOGGLEmax);
		}
		if (qh.build_cnt > 1 && qh.JOGGLEmax > fmax_(qh.MAXwidth / 4, 0.1))
		{
			ivp_message($"qhull error: the current joggle for 'QJn', {qh_printf_g(qh.JOGGLEmax, 0, 2)}, is too large for the width\nof the input.  If possible, recompile Qhull with higher-precision reals.\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		seed = qh_RANDOMint;
		qh_option("_joggle-seed", seed, null);
		inputp = qh.input_points;
		coordp = qh.first_point;
		randa = 2.0 * qh.JOGGLEmax / qh_RANDOMmax;
		randb = -qh.JOGGLEmax;
		size = qh.num_points * qh.hull_dim;
		for (i = size; i-- != 0;)
		{
			randr = qh_RANDOMint;
			*(coordp++) = *(inputp++) + (randr * randa + randb);
		}
		if (qh.DELAUNAY != 0)
		{
			qh.last_low = qh.last_high = qh.last_newhigh = REALmax;
			qh_setdelaunay(qh.hull_dim, qh.num_points, qh.first_point);
		}
	}

	public static realT* qh_maxabsval(realT* normal, int dim)
	{
		realT maxval = -REALmax;
		realT* maxp = null, colp;
		realT absval;
		int k;

		for (k = dim, colp = normal; k-- != 0; colp++)
		{
			absval = fabs_(*colp);
			if (absval > maxval)
			{
				maxval = absval;
				maxp = colp;
			}
		}
		return maxp;
	}

	public static setT? qh_maxmin(pointT* points, int numpoints, int dimension)
	{
		int k;
		realT maxcoord, temp;
		pointT* minimum, maximum, point, pointtemp;
		setT? set;

		qh.max_outside = 0.0;
		qh.MAXabs_coord = 0.0;
		qh.MAXwidth = -REALmax;
		qh.MAXsumcoord = 0.0;
		qh.min_vertex = 0.0;
		qh.WAScoplanar = False;
		if (qh.ZEROcentrum != 0)
			qh.ZEROall_ok = True;
		set = qh_settemp(2 * dimension);
		for (k = 0; k < dimension; k++)
		{
			if (points == qh.GOODpointp)
				minimum = maximum = points + dimension;
			else
				minimum = maximum = points;
			for (point = (points), pointtemp = (points) + qh.hull_dim * (numpoints); point < pointtemp; point += qh.hull_dim)
			{
				if (point == qh.GOODpointp)
					continue;
				if (maximum[k] < point[k])
					maximum = point;
				else if (minimum[k] > point[k])
					minimum = point;
			}
			if (k == dimension - 1)
			{
				qh.MINlastcoord = minimum[k];
				qh.MAXlastcoord = maximum[k];
			}
			if (qh.SCALElast != 0 && k == dimension - 1)
				maxcoord = qh.MAXwidth;
			else
			{
				maxcoord = fmax_(maximum[k], -minimum[k]);
				if (qh.GOODpointp != null)
				{
					temp = fmax_(qh.GOODpointp[k], -qh.GOODpointp[k]);
					if ((maxcoord) < (temp)) (maxcoord) = (temp);
				}
				temp = maximum[k] - minimum[k];
				if ((qh.MAXwidth) < (temp)) (qh.MAXwidth) = (temp);
			}
			if ((qh.MAXabs_coord) < (maxcoord)) (qh.MAXabs_coord) = (maxcoord);
			qh.MAXsumcoord += maxcoord;
			qh_setappend(ref set, qh_pointelem(maximum));
			qh_setappend(ref set, qh_pointelem(minimum));
			qh.NEARzero[k] = 80 * qh.MAXsumcoord * REALepsilon;
		}
		return (set);
	}

	public static realT qh_maxouter()
	{
		realT dist;

		dist = fmax_(qh.max_outside, qh.DISTround);
		dist += qh.DISTround;
		return dist;
	}

	public static void qh_maxsimplex(int dim, setT? maxpoints, pointT* points, int numpoints, ref setT? simplex)
	{
		pointT* point, pointtemp, maxpoint, minx = null, maxx = null;
		int pointp;
		boolT nearzero = False, maxnearzero = False;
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
				for (point = (points), pointtemp = (points) + qh.hull_dim * (numpoints); point < pointtemp; point += qh.hull_dim)
				{
					if (point == qh.GOODpointp)
						continue;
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
				qh_precision("input has same x coordinate");
				if (zzval_(Zsetplane) > qh.hull_dim + 1)
				{
					qh_errexit(qh_ERRprec, null, null);
				}
				else
				{
					qh_errexit(qh_ERRinput, null, null);
				}
			}
		}
		for (k = sizinit; k < dim + 1; k++)
		{
			maxpoint = null;
			maxdet = -REALmax;
			point = null; if (maxpoints != null) for (pointp = 0; (point = qh_elempoint(maxpoints.e[pointp++].p)) != null;)
			{
				if (qh_setin(simplex, qh_pointelem(point)) == 0)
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
			if (maxpoint == null || maxnearzero != 0)
			{
				zinc_(Zsearchpoints);
				for (point = (points), pointtemp = (points) + qh.hull_dim * (numpoints); point < pointtemp; point += qh.hull_dim)
				{
					if (point == qh.GOODpointp)
						continue;
					if (qh_setin(simplex, qh_pointelem(point)) == 0)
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
				qh_errexit(qh_ERRqhull, null, null);
			}
			qh_setappend(ref simplex, qh_pointelem(maxpoint));
		}
	}

	public static boolT qh_orientoutside(facetT? facet)
	{
		int k;
		realT dist = 0;

		qh_distplane(qh.interior_point, facet, ref dist);
		if (dist > 0)
		{
			for (k = qh.hull_dim; k-- != 0;)
				facet!.normal[k] = -facet.normal[k];
			facet!.offset = -facet.offset;
			return True;
		}
		return False;
	}

	public static coordT qh_pointdist(pointT* point1, pointT* point2, int dim)
	{
		coordT dist, diff;
		int k;

		dist = 0.0;
		for (k = (dim > 0 ? dim : -dim); k-- != 0;)
		{
			diff = *point1++ - *point2++;
			dist += diff * diff;
		}
		if (dim > 0)
			return (sqrt(dist));
		return dist;
	}

	public static void qh_projectpoints(sbyte* project, int n, realT* points, int numpoints, int dim, realT* newpoints, int newdim)
	{
		int testdim = dim, oldk = 0, newk = 0, i, j = 0, k;
		realT* newp, oldp;

		for (k = 0; k < n; k++)
			testdim += project[k];
		if (testdim != newdim)
		{
			ivp_message($"qhull internal error (qh_projectpoints): newdim {newdim} should be {testdim} after projection\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		for (j = 0; j < n; j++)
		{
			if (project[j] == -1)
				oldk++;
			else
			{
				newp = newpoints + newk++;
				if (project[j] == +1)
				{
					if (oldk >= dim)
						continue;
					oldp = points + oldk;
				}
				else
					oldp = points + oldk++;
				for (i = numpoints; i-- != 0;)
				{
					*newp = *oldp;
					newp += newdim;
					oldp += dim;
				}
			}
			if (oldk >= dim)
				break;
		}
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

	public static realT qh_randomfactor()
	{
		realT randr;

		randr = qh_RANDOMint;
		return randr * qh.RANDOMa + qh.RANDOMb;
	}

	public static void qh_rotatepoints(realT* points, int numpoints, int dim, realT** row)
	{
		realT* point, rowi, coord = null, newval;
		realT sum;
		int i, j, k;

		for (point = points, j = numpoints; j-- != 0; point += dim)
		{
			newval = row[dim];
			for (i = 0; i < dim; i++)
			{
				rowi = row[i];
				coord = point;
				for (sum = 0.0, k = dim; k-- != 0;)
					sum += *rowi++ * *coord++;
				*(newval++) = sum;
			}
			for (k = dim; k-- != 0;)
				*(--coord) = *(--newval);
		}
	}

	public static void qh_scalelast(coordT* points, int numpoints, int dim, coordT low, coordT high, coordT newhigh)
	{
		realT scale, shift;
		coordT* coord;
		int i;
		boolT nearzero = False;

		qh.last_low = low;
		qh.last_high = high;
		qh.last_newhigh = newhigh;
		scale = qh_divzero(newhigh, high - low,
			qh.MINdenom_1, ref nearzero);
		if (nearzero != 0)
		{
			ivp_message($"qhull input error: last coordinate's new bounds [0, {qh_printf_g(newhigh, 2, 2)}] too wide for\nexisting bounds [{qh_printf_g(low, 2, 2)}, {qh_printf_g(high, 2, 2)}] with width {qh_printf_g(high - low, 2, 2)}\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		shift = -low * newhigh / (high - low);
		coord = points + dim - 1;
		for (i = numpoints; i-- != 0; coord += dim)
			*coord = *coord * scale + shift;
	}

	public static void qh_scalepoints(pointT* points, int numpoints, int dim, realT* newlows, realT* newhighs)
	{
		int i, k;
		realT shift, scale, low, high, newlow, newhigh, mincoord, maxcoord;
		realT* coord;
		boolT nearzero = False;

		for (k = 0; k < dim; k++)
		{
			newhigh = newhighs[k];
			newlow = newlows[k];
			if (newhigh > REALmax / 2 && newlow < -REALmax / 2)
				continue;
			low = REALmax;
			high = -REALmax;
			for (i = numpoints, coord = points + k; i-- != 0; coord += dim)
			{
				if ((low) > (*coord)) (low) = (*coord);
				if ((high) < (*coord)) (high) = (*coord);
			}
			if (newhigh > REALmax / 2)
				newhigh = high;
			if (newlow < -REALmax / 2)
				newlow = low;
			if (qh.DELAUNAY != 0 && k == dim - 1 && newhigh < newlow)
			{
				ivp_message($"qhull input error: 'Qb{k}' or 'QB{k}' inverts paraboloid since high bound {qh_printf_g(newhigh, 0, 2)} < low bound {qh_printf_g(newlow, 0, 2)}\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			scale = qh_divzero(newhigh - newlow, high - low,
				qh.MINdenom_1, ref nearzero);
			if (nearzero != 0)
			{
				ivp_message($"qhull input error: {k}'th dimension's new bounds [{qh_printf_g(newlow, 2, 2)}, {qh_printf_g(newhigh, 2, 2)}] too wide for\nexisting bounds [{qh_printf_g(low, 2, 2)}, {qh_printf_g(high, 2, 2)}]\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			shift = (newlow * high - low * newhigh) / (high - low);
			coord = points + k;
			for (i = numpoints; i-- != 0; coord += dim)
				*coord = *coord * scale + shift;
			coord = points + k;
			if (newlow < newhigh)
			{
				mincoord = newlow;
				maxcoord = newhigh;
			}
			else
			{
				mincoord = newhigh;
				maxcoord = newlow;
			}
			for (i = numpoints; i-- != 0; coord += dim)
			{
				if ((*coord) > (maxcoord)) (*coord) = (maxcoord);
				if ((*coord) < (mincoord)) (*coord) = (mincoord);
			}
		}
	}

	public static boolT qh_sethalfspace(int dim, coordT* coords, ref coordT* nextp, coordT* normal, coordT* offset, coordT* feasible)
	{
		coordT* normp = normal, feasiblep = feasible, coordp = coords;
		realT dist;
		realT r;
		int k;
		boolT zerodiv = False;

		dist = *offset;
		for (k = dim; k-- != 0;)
			dist += *(normp++) * *(feasiblep++);
		if (dist > 0)
			goto LABELerroroutside;
		normp = normal;
		if (dist < -qh.MINdenom)
		{
			for (k = dim; k-- != 0;)
				*(coordp++) = *(normp++) / -dist;
		}
		else
		{
			for (k = dim; k-- != 0;)
			{
				*(coordp++) = qh_divzero(*(normp++), -dist, qh.MINdenom_1, ref zerodiv);
				if (zerodiv != 0)
					goto LABELerroroutside;
			}
		}
		nextp = coordp;
		if (qh.IStracing >= 4)
		{
			ivp_message($"qh_sethalfspace: halfspace at offset {qh_printf_g(*offset, 6, 2)} to point: ");
			for (k = dim, coordp = coords; k-- != 0;)
			{
				r = *coordp++;
				ivp_message($" {qh_printf_g(r, 6, 2)}");
			}
			ivp_message("\n");
		}
		return True;
	LABELerroroutside:
		feasiblep = feasible;
		normp = normal;
		for (k = dim; k-- != 0;)
			ivp_message(qh_printf_g(r = *(feasiblep++), 6, 16) + " ");
		ivp_message("\n     halfspace: ");
		for (k = dim; k-- != 0;)
			ivp_message(qh_printf_g(r = *(normp++), 6, 16) + " ");
		ivp_message("\n     at offset: ");
		ivp_message(qh_printf_g(*offset, 6, 16) + " ");
		ivp_message(" and distance: ");
		ivp_message(qh_printf_g(dist, 6, 16) + " ");
		ivp_message("\n");
		return False;
	}

	public static pointT* qh_voronoi_center(int dim, setT? points)
	{
		pointT* point, point0;
		int pointp;
		pointT* center = (pointT*)qh_memalloc(qh.center_size);
		setT? simplex = null;
		int i, j, k, size = qh_setsize(points);
		coordT* gmcoord;
		realT* diffp, sum2row, sum2p;
		realT sum2, det, factor;
		boolT nearzero = False, infinite = False;

		if (size == dim + 1)
			simplex = points;
		else if (size < dim + 1)
		{
			ivp_message($"qhull internal error (qh_voronoi_center):\n  need at least {dim + 1} points to construct a Voronoi center\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		else
		{
			simplex = qh_settemp(dim + 1);
			qh_maxsimplex(dim, points, null, 0, ref simplex);
		}
		point0 = qh_elempoint(SETfirst_(simplex!));
		gmcoord = qh.gm_matrix;
		for (k = 0; k < dim; k++)
		{
			qh.gm_row[k] = gmcoord;
			point = null; if (simplex != null) for (pointp = 0; (point = qh_elempoint(simplex.e[pointp++].p)) != null;)
			{
				if (point != point0)
					*(gmcoord++) = point[k] - point0[k];
			}
		}
		sum2row = gmcoord;
		for (i = 0; i < dim; i++)
		{
			sum2 = 0.0;
			for (k = 0; k < dim; k++)
			{
				diffp = qh.gm_row[k] + i;
				sum2 += *diffp * *diffp;
			}
			*(gmcoord++) = sum2;
		}
		det = qh_determinant(qh.gm_row, dim, ref nearzero);
		factor = qh_divzero(0.5, det, qh.MINdenom, ref infinite);
		if (infinite != 0)
		{
			for (k = dim; k-- != 0;)
				center[k] = qh_INFINITE;
		}
		else
		{
			for (i = 0; i < dim; i++)
			{
				gmcoord = qh.gm_matrix;
				sum2p = sum2row;
				for (k = 0; k < dim; k++)
				{
					qh.gm_row[k] = gmcoord;
					if (k == i)
					{
						for (j = dim; j-- != 0;)
							*(gmcoord++) = *sum2p++;
					}
					else
					{
						point = null; if (simplex != null) for (pointp = 0; (point = qh_elempoint(simplex.e[pointp++].p)) != null;)
						{
							if (point != point0)
								*(gmcoord++) = point[k] - point0[k];
						}
					}
				}
				center[i] = qh_determinant(qh.gm_row, dim, ref nearzero) * factor + point0[i];
			}
			if (qh.IStracing >= 3)
			{
				ivp_message($"qh_voronoi_center: det {qh_printf_g(det, 2, 2)} factor {qh_printf_g(factor, 2, 2)} ");
				if (qh.IStracing >= 5)
				{
					point = null; if (simplex != null) for (pointp = 0; (point = qh_elempoint(simplex.e[pointp++].p)) != null;)
						ivp_message($"p{qh_pointid(point)} dist {qh_printf_g(qh_pointdist(point, center, dim), 0, 2)}, ");
					ivp_message("\n");
				}
			}
		}
		if (simplex != points)
			qh_settempfree(ref simplex);
		return center;
	}
}

public static unsafe partial class qhull
{

	public static boolT qh_gram_schmidt(int dim, realT** row)
	{
		realT* rowi, rowj;
		realT norm;
		int i, j, k;

		for (i = 0; i < dim; i++)
		{
			rowi = row[i];
			for (norm = 0.0, k = dim; k-- != 0; rowi++)
				norm += *rowi * *rowi;
			norm = sqrt(norm);
			wmin_(Wmindenom, norm);
			if (norm == 0.0)
				return False;
			for (k = dim; k-- != 0;)
				*(--rowi) /= norm;
			for (j = i + 1; j < dim; j++)
			{
				rowj = row[j];
				for (norm = 0.0, k = dim; k-- != 0;)
					norm += *rowi++ * *rowj++;
				for (k = dim; k-- != 0;)
					*(--rowj) -= *(--rowi) * norm;
			}
		}
		return True;
	}

	public static void qh_outerinner(facetT? facet, ref realT outerplane, ref realT innerplane)
	{
		realT dist = 0, mindist;
		vertexT? vertex;
		int vertexp;

		if (!Unsafe.IsNullRef(ref outerplane))
		{
			if (qh_MAXoutside == 0 || facet == null || qh.maxoutdone == 0)
			{
				outerplane = qh_maxouter();
			}
			else
			{
				outerplane = facet.maxoutside + qh.DISTround;
			}
			if (qh.JOGGLEmax < REALmax / 2)
				outerplane += qh.JOGGLEmax * sqrt((double)qh.hull_dim);
		}
		if (!Unsafe.IsNullRef(ref innerplane))
		{
			if (facet != null)
			{
				mindist = REALmax;
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					zinc_(Zdistio);
					qh_distplane(vertex.point, facet, ref dist);
					if ((mindist) > (dist)) (mindist) = (dist);
				}
				innerplane = mindist - qh.DISTround;
			}
			else
				innerplane = qh.min_vertex - qh.DISTround;
			if (qh.JOGGLEmax < REALmax / 2)
				innerplane -= qh.JOGGLEmax * sqrt((double)qh.hull_dim);
		}
	}

	public static void qh_projectinput()
	{
		int k, i;
		int newdim = qh.input_dim, newnum = qh.num_points;
		sbyte* project;
		int size = (qh.input_dim + 1) * sizeof(sbyte);
		pointT* newpoints, coord, infinity;
		realT paraboloid, maxboloid = 0;

		project = (sbyte*)qh_memalloc(size);
		new Span<byte>(project, size).Clear();
		for (k = 0; k < qh.input_dim; k++)
		{
			if (qh.lower_bound[k] == 0 && qh.upper_bound[k] == 0)
			{
				project[k] = -1;
				newdim--;
			}
		}
		if (qh.DELAUNAY != 0)
		{
			project[k] = 1;
			newdim++;
			if (qh.ATinfinity != 0)
				newnum++;
		}
		if (newdim != qh.hull_dim)
		{
			qh_errexit(qh_ERRqhull, null, null);
		}
		if ((newpoints = (coordT*)p_malloc((uint)(newnum * newdim * sizeof(coordT)))) == null)
		{
			qh_errexit(qh_ERRmem, null, null);
		}
		qh_projectpoints(project, qh.input_dim + 1, qh.first_point,
			qh.num_points, qh.input_dim, newpoints, newdim);
		qh_projectpoints(project, qh.input_dim + 1, qh.lower_bound,
			1, qh.input_dim + 1, qh.lower_bound, newdim + 1);
		qh_projectpoints(project, qh.input_dim + 1, qh.upper_bound,
			1, qh.input_dim + 1, qh.upper_bound, newdim + 1);
		qh_memfree(project, ((qh.input_dim + 1) * sizeof(sbyte)));
		if (qh.POINTSmalloc != 0)
			p_free(qh.first_point);
		qh.first_point = newpoints;
		qh.POINTSmalloc = True;
		if (qh.DELAUNAY != 0 && qh.ATinfinity != 0)
		{
			coord = qh.first_point;
			infinity = qh.first_point + qh.hull_dim * qh.num_points;
			for (k = qh.hull_dim - 1; k-- != 0;)
				infinity[k] = 0.0;
			for (i = qh.num_points; i-- != 0;)
			{
				paraboloid = 0.0;
				for (k = qh.hull_dim - 1; k-- != 0;)
				{
					paraboloid += *coord * *coord;
					infinity[k] += *coord;
					coord++;
				}
				*(coord++) = paraboloid;
				if ((maxboloid) < (paraboloid)) (maxboloid) = (paraboloid);
			}
			for (k = qh.hull_dim - 1; k-- != 0;)
				*(coord++) /= qh.num_points;
			*(coord++) = maxboloid * 1.1;
			qh.num_points++;
		}
		else if (qh.DELAUNAY != 0)
			qh_setdelaunay(qh.hull_dim, qh.num_points, qh.first_point);
	}

	public static void qh_randommatrix(realT* buffer, int dim, realT** rows)
	{
		int i, k;
		realT** rowi;
		realT* coord;
		realT realr;

		coord = buffer;
		rowi = rows;
		for (i = 0; i < dim; i++)
		{
			*(rowi++) = coord;
			for (k = 0; k < dim; k++)
			{
				realr = qh_RANDOMint;
				*(coord++) = 2.0 * realr / (qh_RANDOMmax + 1) - 1.0;
			}
		}
		*rowi = coord;
	}

	public static void qh_rotateinput(realT** rows)
	{
		if (qh.POINTSmalloc == 0)
		{
			qh.first_point = qh_copypoints(qh.first_point, qh.num_points, qh.hull_dim);
			qh.POINTSmalloc = True;
		}
		qh_rotatepoints(qh.first_point, qh.num_points, qh.hull_dim, rows);
	}

	public static void qh_scaleinput()
	{
		if (qh.POINTSmalloc == 0)
		{
			qh.first_point = qh_copypoints(qh.first_point, qh.num_points, qh.hull_dim);
			qh.POINTSmalloc = True;
		}
		qh_scalepoints(qh.first_point, qh.num_points, qh.hull_dim,
			qh.lower_bound, qh.upper_bound);
	}

	public static void qh_setdelaunay(int dim, int count, pointT* points)
	{
		int i, k;
		coordT* coordp;
		coordT coord;
		realT paraboloid;

		coordp = points;
		for (i = 0; i < count; i++)
		{
			coord = *coordp++;
			paraboloid = coord * coord;
			for (k = dim - 2; k-- != 0;)
			{
				coord = *coordp++;
				paraboloid += coord * coord;
			}
			*coordp++ = paraboloid;
		}
		if (qh.last_low < REALmax / 2)
			qh_scalelast(points, count, dim, qh.last_low, qh.last_high, qh.last_newhigh);
	}

	public static coordT* qh_sethalfspace_all(int dim, int count, coordT* halfspaces, pointT* feasible)
	{
		int i, newdim;
		pointT* newpoints;
		coordT* coordp, normalp, offsetp;

		newdim = dim - 1;
		if ((newpoints = (coordT*)p_malloc((uint)(count * newdim * sizeof(coordT)))) == null)
		{
			qh_errexit(qh_ERRmem, null, null);
		}
		coordp = newpoints;
		normalp = halfspaces;
		for (i = 0; i < count; i++)
		{
			offsetp = normalp + newdim;
			if (qh_sethalfspace(newdim, coordp, ref coordp, normalp, offsetp, feasible) == 0)
			{
				ivp_message($"The halfspace was at index {i}\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			normalp = offsetp + 1;
		}
		return newpoints;
	}
}
