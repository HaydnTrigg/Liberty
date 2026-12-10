using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static unsafe partial class qhull_geom
{

	public static void qh_backnormal(realT** rows, int numrow, int numcol, boolT sign, coordT* normal, ref boolT nearzero)
	{
		int i, j;
		coordT* normalp, normal_tail, ai, ak;
		realT diagonal;
		boolT waszero;
		int zerocol = -1;

		normalp = normal + numcol - 1;
		*normalp-- = (sign != 0 ? -1.0 : 1.0);
		for (i = numrow; i-- != 0;)
		{
			*normalp = 0.0;
			ai = rows[i] + i + 1;
			ak = normalp + 1;
			for (j = i + 1; j < numcol; j++)
				*normalp -= *ai++ * *ak++;
			diagonal = (rows[i])[i];
			if (fabs_(diagonal) > qh.MINdenom_2)
				*(normalp--) /= diagonal;
			else
			{
				waszero = False;
				*normalp = qh_divzero(*normalp, diagonal, qh.MINdenom_1_2, ref waszero);
				if (waszero != 0)
				{
					zerocol = i;
					*(normalp--) = (sign != 0 ? -1.0 : 1.0);
					for (normal_tail = normalp + 2; normal_tail < normal + numcol; normal_tail++)
						*normal_tail = 0.0;
				}
				else
					normalp--;
			}
		}
		if (zerocol != -1)
		{
			nearzero = True;
		}
	}

	public static void qh_distplane(pointT* point, facetT? facet, ref realT dist)
	{
		coordT* normal = facet!.normal;

		dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2];
	}

	public static void qh_gausselim(realT** rows, int numrow, int numcol, ref boolT sign, ref boolT nearzero)
	{
		realT* ai, ak, rowp, pivotrow;
		realT n, pivot, pivot_abs = 0.0, temp;
		int i, j, k, pivoti;

		nearzero = False;
		for (k = 0; k < numrow; k++)
		{
			pivot_abs = fabs_((rows[k])[k]);
			pivoti = k;
			for (i = k + 1; i < numrow; i++)
			{
				if ((temp = fabs_((rows[i])[k])) > pivot_abs)
				{
					pivot_abs = temp;
					pivoti = i;
				}
			}
			if (pivoti != k)
			{
				rowp = rows[pivoti];
				rows[pivoti] = rows[k];
				rows[k] = rowp;
				sign ^= 1;
			}
			if (pivot_abs <= qh.NEARzero[k])
			{
				nearzero = True;
				if (pivot_abs == 0.0)
				{
					goto LABELnextcol;
				}
			}
			pivotrow = rows[k] + k;
			pivot = *pivotrow++;
			for (i = k + 1; i < numrow; i++)
			{
				ai = rows[i] + k;
				ak = pivotrow;
				n = (*ai++) / pivot;
				for (j = numcol - (k + 1); j-- != 0;)
					*ai++ -= n * *ak++;
			}
		LABELnextcol:
			;
		}
	}

	public static realT qh_getangle(pointT* vect1, pointT* vect2)
	{
		realT angle = 0;
		int k;

		for (k = qh_DIM; k-- != 0;)
			angle += *vect1++ * *vect2++;
		return angle;
	}

	public static pointT* qh_getcenter(setT? vertices)
	{
		int k;
		pointT* center, coord;
		vertexT? vertex;
		int vertexp;
		int count = qh_setsize(vertices);

		if (count < 2)
		{
			ivp_message($"qhull internal error (qh_getcenter): not defined for {count} points\n");
			qh_errexit(qh_ERRqhull);
		}
		center = (pointT*)qh_memalloc(qh.normal_size);
		for (k = 0; k < qh_DIM; k++)
		{
			coord = center + k;
			*coord = 0.0;
			vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
				*coord += vertex.point[k];
			*coord /= count;
		}
		return center;
	}

	public static pointT* qh_getcentrum(facetT? facet)
	{
		realT dist = 0;
		pointT* centrum, point;

		point = qh_getcenter(facet!.vertices);
		qh_distplane(point, facet, ref dist);
		centrum = qh_projectpoint(point, facet, dist);
		qh_memfree(point, qh.normal_size);
		return centrum;
	}

	public static realT qh_getdistance(facetT? facet, facetT? neighbor, ref realT mindist, ref realT maxdist)
	{
		vertexT? vertex;
		int vertexp;
		realT dist = 0, maxd, mind;

		vertex = null; if (facet!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			vertex.seen = False;
		vertex = null; if (neighbor!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)neighbor.vertices.e[vertexp++].p) != null;)
			vertex.seen = True;
		mind = 0.0;
		maxd = 0.0;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			if (vertex.seen == 0)
			{
				qh_distplane(vertex.point, neighbor, ref dist);
				if (dist < mind)
					mind = dist;
				else if (dist > maxd)
					maxd = dist;
			}
		}
		mindist = mind;
		maxdist = maxd;
		mind = -mind;
		if (maxd > mind)
			return maxd;
		else
			return mind;
	}

	public static void qh_normalize2(coordT* normal, boolT toporient)
	{
		int k;
		realT* colp, maxp, norm1, norm2;
		realT norm, temp;
		boolT zerodiv = False;

		norm1 = normal + 1;
		norm2 = normal + 2;
		norm = sqrt((*normal) * (*normal) + (*norm1) * (*norm1) + (*norm2) * (*norm2));
		if (norm > qh.MINdenom)
		{
			if (toporient == 0)
				norm = -norm;
			*normal /= norm;
			*norm1 /= norm;
			*norm2 /= norm;
		}
		else if (norm == 0.0)
		{
			temp = sqrt(1.0 / qh_DIM);
			for (k = qh_DIM, colp = normal; k-- != 0;)
				*colp++ = temp;
		}
		else
		{
			if (toporient == 0)
				norm = -norm;
			for (k = qh_DIM, colp = normal; k-- != 0; colp++)
			{
				temp = qh_divzero(*colp, norm, qh.MINdenom_1, ref zerodiv);
				if (zerodiv == 0)
					*colp = temp;
				else
				{
					maxp = qh_maxabsval(normal, qh_DIM);
					temp = ((*maxp * norm >= 0.0) ? 1.0 : -1.0);
					for (k = qh_DIM, colp = normal; k-- != 0; colp++)
						*colp = 0.0;
					*maxp = temp;
					return;
				}
			}
		}
	}

	public static pointT* qh_projectpoint(pointT* point, facetT? facet, realT dist)
	{
		pointT* newpoint, np, normal;
		int normsize = qh.normal_size, k;

		newpoint = (pointT*)qh_memalloc(normsize);
		np = newpoint;
		normal = facet!.normal;
		for (k = qh_DIM; k-- != 0;)
			*(np++) = *point++ - dist * *normal++;
		return newpoint;
	}

	public static void qh_setfacetplane(facetT? facet)
	{
		pointT* point;
		vertexT? vertex;
		int vertexp;
		int k, i, normsize = qh.normal_size;
		realT dist = 0;
		coordT* coord, gmcoord;
		pointT* point0 = ((vertexT?)SETfirst_(facet!.vertices!))!.point;
		boolT nearzero = False;

		qh.setplanes++;
		if (facet.normal == null)
			facet.normal = (coordT*)qh_memalloc(normsize);
		i = 0;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			qh.gm_row[i++] = vertex.point;
		qh_sethyperplane_det(qh.gm_row, point0, facet.toporient,
			facet.normal, ref facet.offset, ref nearzero);
		if (nearzero != 0)
		{
			i = 0;
			gmcoord = qh.gm_matrix;
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.point != point0)
				{
					qh.gm_row[i++] = gmcoord;
					coord = vertex.point;
					point = point0;
					for (k = qh_DIM; k-- != 0;)
						*(gmcoord++) = *coord++ - *point++;
				}
			}
			qh.gm_row[i] = gmcoord;
			qh_sethyperplane_gauss(qh.gm_row, point0, facet.toporient,
				facet.normal, ref facet.offset, ref nearzero);
			if (nearzero != 0)
			{
				if (qh_orientoutside(facet) != 0)
				{
				}
			}
		}
		facet.upperdelaunay = False;
		if (qh.JOGGLEmax < REALmax)
		{
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.point != point0)
				{
					qh_distplane(vertex.point, facet, ref dist);
					dist = fabs_(dist);
					if (dist > qh.maxnewvertexdist)
					{
						qh.maxnewvertexdist = dist;
						if (dist > qh.max_outside)
							qh.max_outside = dist;
					}
				}
			}
		}
	}

	public static void qh_sethyperplane_det(coordT** rows, coordT* point0, boolT toporient, coordT* normal, ref realT offset, ref boolT nearzero)
	{
		realT maxround, dist;
		int i;
		pointT* point;

		normal[0] = det2_((*(rows[2] + 1) - *(rows[0] + 1)), (*(rows[2] + 2) - *(rows[0] + 2)),
			(*(rows[1] + 1) - *(rows[0] + 1)), (*(rows[1] + 2) - *(rows[0] + 2)));
		normal[1] = det2_((*(rows[1]) - *(rows[0])), (*(rows[1] + 2) - *(rows[0] + 2)),
			(*(rows[2]) - *(rows[0])), (*(rows[2] + 2) - *(rows[0] + 2)));
		normal[2] = det2_((*(rows[2]) - *(rows[0])), (*(rows[2] + 1) - *(rows[0] + 1)),
			(*(rows[1]) - *(rows[0])), (*(rows[1] + 1) - *(rows[0] + 1)));
		qh_normalize2(normal, toporient);
		offset = -(point0[0] * normal[0] + point0[1] * normal[1]
			+ point0[2] * normal[2]);
		maxround = qh.DISTround;
		for (i = qh_DIM; i-- != 0;)
		{
			point = rows[i];
			if (point != point0)
			{
				dist = offset + (point[0] * normal[0] + point[1] * normal[1]
					+ point[2] * normal[2]);
				if (dist > maxround || dist < -maxround)
				{
					nearzero = True;
					break;
				}
			}
		}
		if (nearzero != 0)
		{
		}
	}

	public static void qh_sethyperplane_gauss(coordT** rows, pointT* point0, boolT toporient, coordT* normal, ref coordT offset, ref boolT nearzero)
	{
		coordT* pointcoord, normalcoef;
		int k;
		boolT sign = toporient, nearzero2 = False;

		qh_gausselim(rows, qh_DIM - 1, qh_DIM, ref sign, ref nearzero);
		for (k = qh_DIM - 1; k-- != 0;)
		{
			if ((rows[k])[k] < 0)
				sign ^= 1;
		}
		qh_backnormal(rows, qh_DIM - 1, qh_DIM, sign, normal, ref nearzero2);
		if (nearzero2 != 0)
			nearzero = True;
		qh_normalize2(normal, True);
		pointcoord = point0;
		normalcoef = normal;
		offset = -(*pointcoord++ * *normalcoef++);
		for (k = qh_DIM - 1; k-- != 0;)
			offset -= *pointcoord++ * *normalcoef++;
	}
}

public static unsafe partial class qhull
{

	public static facetT? qh_findbest(pointT* point, facetT? startfacet, boolT bestoutside, boolT newfacets, boolT noupper, ref realT dist, ref boolT isoutside)
	{
		realT bestdist = -REALmax / 2 , searchdist;
		realT cutoff, mincutoff;
		facetT? facet, neighbor, bestfacet = null;
		int neighborp;
		int searchsize = 0;
		boolT newbest;
		boolT ischeckmax = (bestoutside != 0 && newfacets == 0 && Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT ispartition = (newfacets != 0 && !Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT isfindfacet = (newfacets == 0 && !Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT testhorizon = (ispartition != 0) ? True : False;

		if (ischeckmax == 0 && ispartition == 0 && isfindfacet == 0)
		{
			ivp_message("qhull internal error (qh_findbest): unknown combination of arguments\n");
			qh_errexit(qh_ERRqhull);
		}
		if (!Unsafe.IsNullRef(ref isoutside))
			isoutside = True;

		if (startfacet!.flipped == 0)
		{
			qh_distplane(point, startfacet, ref dist);
			if (startfacet.upperdelaunay == 0 || (noupper == 0 && dist >= qh.MINoutside))
			{
				bestdist = dist;
				bestfacet = startfacet;
				if (bestoutside == 0 && dist >= qh.MINoutside)
					goto LABELreturn_best;
			}
			if (ischeckmax != 0 && dist > startfacet.maxoutside)
				startfacet.maxoutside = dist;
		}
		if (ispartition != 0)
			searchdist = 2 * qh.DISTround;
		else
			searchdist = qh.max_outside + 2 * qh.DISTround
				+ fmax_(qh.MINvisible, qh.MAXcoplanar);
		cutoff = bestdist - searchdist;
		mincutoff = 0;
		if (ischeckmax != 0)
		{
			mincutoff = -(qh.DISTround - fmax_(qh.MINvisible, qh.MAXcoplanar));
			if (cutoff > mincutoff) cutoff = mincutoff;
		}
		startfacet.visitid = ++qh.visit_id;
		facet = startfacet;
		do
		{
			LABELrestart:
			newbest = False;
			neighbor = null; if (facet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (ispartition != 0 && neighbor.newfacet == 0)
					continue;
				if (neighbor.flipped == 0)
				{
					if (neighbor.visitid == qh.visit_id)
						continue;
					neighbor.visitid = qh.visit_id;
					qh_distplane(point, neighbor, ref dist);
					if (bestoutside == 0 && dist >= qh.MINoutside
						&& (noupper == 0 || neighbor.upperdelaunay == 0))
					{
						bestfacet = neighbor;
						goto LABELreturn_best;
					}
					if (ischeckmax != 0)
					{
						if (dist > neighbor.maxoutside)
							neighbor.maxoutside = dist;
						else if (bestfacet != null && dist < cutoff)
							continue;
					}
					else
					if (bestfacet != null && dist < cutoff)
						continue;
					if (dist > bestdist)
					{
						if (neighbor.upperdelaunay == 0
							|| (bestoutside != 0 && noupper == 0 && dist >= qh.MINoutside))
						{
							if (ischeckmax != 0 && qh_MAXoutside != 0)
							{
								bestdist = dist;
								bestfacet = neighbor;
								cutoff = bestdist - searchdist;
								if (cutoff > mincutoff) cutoff = mincutoff;
							}
							else if (dist > bestdist + searchdist)
							{
								bestdist = dist;
								bestfacet = neighbor;
								cutoff = bestdist - searchdist;
								searchsize = 0;
								facet = neighbor;
								if (newbest != 0)
									facet.visitid = ++qh.visit_id;
								goto LABELrestart;
							}
							else
							{
								bestdist = dist;
								bestfacet = neighbor;
								cutoff = bestdist - searchdist;
							}
							newbest = True;
						}
					}
				}
				if (searchsize++ == 0)
				{
					qh.searchset!.e[0].p = neighbor;
					qh_settruncate(qh.searchset, 1);
				}
				else
					qh_setappend(ref qh.searchset, neighbor);
			}
		} while
			(searchsize != 0 && (facet = (facetT?)qh_setdellast(qh.searchset)) != null);
		if (ischeckmax == 0)
		{
			if (bestfacet == null)
			{
				ivp_message($"qh_findbest: point p-1 starting at f{startfacet.id} bestoutside? {bestoutside} newfacets {newfacets}\n");
				qh_errexit(qh_ERRqhull);
			}
			if (ispartition != 0 && qh.findbest_notsharp == 0 && bestdist < -qh.DISTround)
			{
				if (qh_findbestsharp(point, ref bestfacet, ref bestdist) != 0)
					qh.findbestnew = True;
				else
					qh.findbest_notsharp = True;
			}
			if (testhorizon != 0)
			{
				facet = (facetT?)SETfirst_(bestfacet!.neighbors!);
				qh_distplane(point, facet, ref dist);
				if (dist > bestdist
					&& (facet!.upperdelaunay == 0 || (noupper == 0 && dist >= qh.MINoutside)))
				{
					bestdist = dist;
					bestfacet = facet;
				}
			}
		}
		dist = bestdist;
		if (!Unsafe.IsNullRef(ref isoutside) && bestdist < qh.MINoutside)
			isoutside = False;
	LABELreturn_best:
		return bestfacet;
	}

	public static facetT? qh_findbestnew(pointT* point, facetT? startfacet, ref realT dist, ref boolT isoutside)
	{
		realT bestdist = -REALmax, bestdist2 = -REALmax;
		facetT? neighbor, bestfacet = null, newfacet, facet;
		int neighborp;
		facetT? bestfacet2 = null;
		int i;
		realT distoutside;

		if (startfacet == null)
		{
			qh_errexit(qh_ERRqhull);
		}
		if (Unsafe.IsNullRef(ref isoutside))
			distoutside = REALmax;
		else distoutside = qh_DISToutside;
		if (!Unsafe.IsNullRef(ref isoutside))
			isoutside = True;

		for (i = 0, facet = startfacet; i < 2; i++, facet = qh.newfacet_list)
		{
			if (facet != null) for (; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet == startfacet && i != 0)
					break;
				qh_distplane(point, facet, ref dist);
				if (facet.upperdelaunay != 0)
				{
					if (dist > bestdist2)
					{
						bestdist2 = dist;
						bestfacet2 = facet;
						if (dist >= distoutside)
						{
							bestfacet = facet;
							goto LABELreturn_bestnew;
						}
					}
				}
				else if (dist > bestdist)
				{
					bestdist = dist;
					bestfacet = facet;
					if (dist >= distoutside)
						goto LABELreturn_bestnew;
				}
			}
		}
		newfacet = bestfacet != null ? bestfacet : bestfacet2;
		neighbor = null; if (newfacet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)newfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.newfacet == 0)
			{
				qh_distplane(point, neighbor, ref dist);
				if (neighbor.upperdelaunay != 0)
				{
					if (dist > bestdist2)
					{
						bestdist2 = dist;
						bestfacet2 = neighbor;
					}
				}
				else if (dist > bestdist)
				{
					bestdist = dist;
					bestfacet = neighbor;
				}
			}
		}
		if (bestfacet == null
			|| (!Unsafe.IsNullRef(ref isoutside) && bestdist2 >= qh.MINoutside && bestdist2 > bestdist))
		{
			dist = bestdist2;
			bestfacet = bestfacet2;
		}
		else
			dist = bestdist;
		if (!Unsafe.IsNullRef(ref isoutside) && dist < qh.MINoutside)
			isoutside = False;
	LABELreturn_bestnew:
		return bestfacet;
	}
}
