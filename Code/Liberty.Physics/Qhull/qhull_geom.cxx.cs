namespace Liberty.Physics;

public static partial class qhull_geom
{

	public static void qh_backnormal(realT[][] rows, int numrow, int numcol, bool sign, coordT[] normal, ref bool nearzero)
	{
		int i, j;
		int normalp, normal_tail, ai, ak;
		realT diagonal;
		bool waszero;
		int zerocol = -1;

		normalp = numcol - 1;
		normal[normalp--] = (sign ? -1.0 : 1.0);
		for (i = numrow; i-- != 0;)
		{
			normal[normalp] = 0.0;
			ai = i + 1;
			ak = normalp + 1;
			for (j = i + 1; j < numcol; j++)
				normal[normalp] -= rows[i][ai++] * normal[ak++];
			diagonal = (rows[i])[i];
			if (fabs_(diagonal) > qh.MINdenom_2)
				normal[normalp--] /= diagonal;
			else
			{
				waszero = false;
				normal[normalp] = qh_divzero(normal[normalp], diagonal, qh.MINdenom_1_2, ref waszero);
				if (waszero)
				{
					zerocol = i;
					normal[normalp--] = (sign ? -1.0 : 1.0);
					for (normal_tail = normalp + 2; normal_tail < numcol; normal_tail++)
						normal[normal_tail] = 0.0;
				}
				else
					normalp--;
			}
		}
		if (zerocol != -1)
		{
			nearzero = true;
		}
	}

	public static void qh_distplane(pointT[] point, facetT? facet, ref realT dist)
	{
		coordT[] normal = facet!.normal;

		dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2];
	}

	public static void qh_gausselim(realT[][] rows, int numrow, int numcol, ref bool sign, ref bool nearzero)
	{
		realT[] rowp;
		int ai, ak, pivotrow;
		realT n, pivot, pivot_abs = 0.0, temp;
		int i, j, k, pivoti;

		nearzero = false;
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
				sign = !sign;
			}
			if (pivot_abs <= qh.NEARzero[k])
			{
				nearzero = true;
				if (pivot_abs == 0.0)
				{
					continue;
				}
			}
			pivotrow = k;
			pivot = rows[k][pivotrow++];
			for (i = k + 1; i < numrow; i++)
			{
				ai = k;
				ak = pivotrow;
				n = (rows[i][ai++]) / pivot;
				for (j = numcol - (k + 1); j-- != 0;)
					rows[i][ai++] -= n * rows[k][ak++];
			}
		}
	}

	public static realT qh_getangle(pointT[] vect1, pointT[] vect2)
	{
		realT angle = 0;
		int k;

		for (k = 0; k < qh_DIM; k++)
			angle += vect1[k] * vect2[k];
		return angle;
	}

	public static pointT[] qh_getcenter(setT? vertices)
	{
		int k;
		pointT[] center;
		vertexT? vertex;
		int vertexp;
		int count = qh_setsize(vertices);

		if (count < 2)
		{
			ivp_message($"qhull internal error (qh_getcenter): not defined for {count} points\n");
			qh_errexit(qh_ERRqhull);
		}
		center = new pointT[qh_DIM];
		for (k = 0; k < qh_DIM; k++)
		{
			center[k] = 0.0;
			vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
				center[k] += vertex.point[k];
			center[k] /= count;
		}
		return center;
	}

	public static pointT[] qh_getcentrum(facetT? facet)
	{
		realT dist = 0;
		pointT[] centrum, point;

		point = qh_getcenter(facet!.vertices);
		qh_distplane(point, facet, ref dist);
		centrum = qh_projectpoint(point, facet, dist);
		return centrum;
	}

	public static realT qh_getdistance(facetT? facet, facetT? neighbor, ref realT mindist, ref realT maxdist)
	{
		vertexT? vertex;
		int vertexp;
		realT dist = 0, maxd, mind;

		vertex = null; if (facet!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			vertex.seen = false;
		vertex = null; if (neighbor!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)neighbor.vertices.e[vertexp++].p) != null;)
			vertex.seen = true;
		mind = 0.0;
		maxd = 0.0;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			if (!vertex.seen)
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

	public static void qh_normalize2(coordT[] normal, bool toporient)
	{
		int k;
		int colp, maxp;
		realT norm, temp;
		bool zerodiv = false;

		norm = sqrt(normal[0] * normal[0] + normal[1] * normal[1] + normal[2] * normal[2]);
		if (norm > qh.MINdenom)
		{
			if (!toporient)
				norm = -norm;
			normal[0] /= norm;
			normal[1] /= norm;
			normal[2] /= norm;
		}
		else if (norm == 0.0)
		{
			temp = sqrt(1.0 / qh_DIM);
			for (k = qh_DIM, colp = 0; k-- != 0;)
				normal[colp++] = temp;
		}
		else
		{
			if (!toporient)
				norm = -norm;
			for (k = qh_DIM, colp = 0; k-- != 0; colp++)
			{
				temp = qh_divzero(normal[colp], norm, qh.MINdenom_1, ref zerodiv);
				if (!zerodiv)
					normal[colp] = temp;
				else
				{
					maxp = qh_maxabsval(normal, qh_DIM);
					temp = ((normal[maxp] * norm >= 0.0) ? 1.0 : -1.0);
					for (k = qh_DIM, colp = 0; k-- != 0; colp++)
						normal[colp] = 0.0;
					normal[maxp] = temp;
					return;
				}
			}
		}
	}

	public static pointT[] qh_projectpoint(pointT[] point, facetT? facet, realT dist)
	{
		pointT[] newpoint, normal;
		int k;

		newpoint = new pointT[qh_DIM];
		normal = facet!.normal;
		for (k = 0; k < qh_DIM; k++)
			newpoint[k] = point[k] - dist * normal[k];
		return newpoint;
	}

	public static void qh_setfacetplane(facetT? facet)
	{
		vertexT? vertex;
		int vertexp;
		int k, i;
		realT dist = 0;
		pointT[] point0 = ((vertexT?)SETfirst_(facet!.vertices!))!.point;
		bool nearzero = false;

		qh.setplanes++;
		if (facet.normal == null)
			facet.normal = new coordT[qh_DIM];
		i = 0;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			qh.gm_row[i++] = vertex.point;
		qh_sethyperplane_det(qh.gm_row, point0, facet.toporient,
			facet.normal, ref facet.offset, ref nearzero);
		if (nearzero)
		{
			i = 0;
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.point != point0)
				{
					coordT[] gmcoord = qh.gm_row[i] = qh.gm_matrix[i];
					i++;
					for (k = 0; k < qh_DIM; k++)
						gmcoord[k] = vertex.point[k] - point0[k];
				}
			}
			qh.gm_row[i] = qh.gm_matrix[i];
			qh_sethyperplane_gauss(qh.gm_row, point0, facet.toporient,
				facet.normal, ref facet.offset, ref nearzero);
			if (nearzero)
			{
				if (qh_orientoutside(facet))
				{
				}
			}
		}
		facet.upperdelaunay = false;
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

	public static void qh_sethyperplane_det(coordT[][] rows, coordT[] point0, bool toporient, coordT[] normal, ref realT offset, ref bool nearzero)
	{
		realT maxround, dist;
		int i;
		pointT[] point;

		normal[0] = det2_((rows[2][1] - rows[0][1]), (rows[2][2] - rows[0][2]),
			(rows[1][1] - rows[0][1]), (rows[1][2] - rows[0][2]));
		normal[1] = det2_((rows[1][0] - rows[0][0]), (rows[1][2] - rows[0][2]),
			(rows[2][0] - rows[0][0]), (rows[2][2] - rows[0][2]));
		normal[2] = det2_((rows[2][0] - rows[0][0]), (rows[2][1] - rows[0][1]),
			(rows[1][0] - rows[0][0]), (rows[1][1] - rows[0][1]));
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
					nearzero = true;
					break;
				}
			}
		}
		if (nearzero)
		{
		}
	}

	public static void qh_sethyperplane_gauss(coordT[][] rows, pointT[] point0, bool toporient, coordT[] normal, ref coordT offset, ref bool nearzero)
	{
		int k;
		bool sign = toporient, nearzero2 = false;

		qh_gausselim(rows, qh_DIM - 1, qh_DIM, ref sign, ref nearzero);
		for (k = qh_DIM - 1; k-- != 0;)
		{
			if ((rows[k])[k] < 0)
				sign = !sign;
		}
		qh_backnormal(rows, qh_DIM - 1, qh_DIM, sign, normal, ref nearzero2);
		if (nearzero2)
			nearzero = true;
		qh_normalize2(normal, true);
		offset = -(point0[0] * normal[0]);
		for (k = 1; k < qh_DIM; k++)
			offset -= point0[k] * normal[k];
	}
}

public static partial class qhull
{

	public static facetT? qh_findbest(pointT[] point, facetT? startfacet, bool bestoutside, bool newfacets, bool noupper, ref realT dist, bool want_isoutside, ref bool isoutside)
	{
		realT bestdist = -REALmax / 2 , searchdist;
		realT cutoff, mincutoff;
		facetT? facet, neighbor, bestfacet = null;
		int neighborp;
		int searchsize = 0;
		bool newbest;
		bool ischeckmax = bestoutside && !newfacets && !want_isoutside;
		bool ispartition = newfacets && want_isoutside;
		bool isfindfacet = !newfacets && want_isoutside;
		bool testhorizon = ispartition;

		if (!ischeckmax && !ispartition && !isfindfacet)
		{
			ivp_message("qhull internal error (qh_findbest): unknown combination of arguments\n");
			qh_errexit(qh_ERRqhull);
		}
		if (want_isoutside)
			isoutside = true;

		if (!startfacet!.flipped)
		{
			qh_distplane(point, startfacet, ref dist);
			if (!startfacet.upperdelaunay || (!noupper && dist >= qh.MINoutside))
			{
				bestdist = dist;
				bestfacet = startfacet;
				if (!bestoutside && dist >= qh.MINoutside)
					return bestfacet;
			}
			if (ischeckmax && dist > startfacet.maxoutside)
				startfacet.maxoutside = dist;
		}
		if (ispartition)
			searchdist = 2 * qh.DISTround;
		else
			searchdist = qh.max_outside + 2 * qh.DISTround
				+ fmax_(qh.MINvisible, qh.MAXcoplanar);
		cutoff = bestdist - searchdist;
		mincutoff = 0;
		if (ischeckmax)
		{
			mincutoff = -(qh.DISTround - fmax_(qh.MINvisible, qh.MAXcoplanar));
			if (cutoff > mincutoff) cutoff = mincutoff;
		}
		startfacet.visitid = ++qh.visit_id;
		facet = startfacet;
		do
		{
			bool restart;
			do
			{
				restart = false;
				newbest = false;
				neighbor = null; if (facet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				{
					if (ispartition && !neighbor.newfacet)
						continue;
					if (!neighbor.flipped)
					{
						if (neighbor.visitid == qh.visit_id)
							continue;
						neighbor.visitid = qh.visit_id;
						qh_distplane(point, neighbor, ref dist);
						if (!bestoutside && dist >= qh.MINoutside
							&& (!noupper || !neighbor.upperdelaunay))
						{
							bestfacet = neighbor;
							return bestfacet;
						}
						if (ischeckmax)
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
							if (!neighbor.upperdelaunay
								|| (bestoutside && !noupper && dist >= qh.MINoutside))
							{
								if (ischeckmax)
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
									if (newbest)
										facet.visitid = ++qh.visit_id;
									restart = true;
									break;
								}
								else
								{
									bestdist = dist;
									bestfacet = neighbor;
									cutoff = bestdist - searchdist;
								}
								newbest = true;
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
			} while (restart);
		} while
			(searchsize != 0 && (facet = (facetT?)qh_setdellast(qh.searchset)) != null);
		if (!ischeckmax)
		{
			if (bestfacet == null)
			{
				ivp_message($"qh_findbest: point p-1 starting at f{startfacet.id} bestoutside? {bestoutside} newfacets {newfacets}\n");
				qh_errexit(qh_ERRqhull);
			}
			if (ispartition && !qh.findbest_notsharp && bestdist < -qh.DISTround)
			{
				if (qh_findbestsharp(point, ref bestfacet, ref bestdist))
					qh.findbestnew = true;
				else
					qh.findbest_notsharp = true;
			}
			if (testhorizon)
			{
				facet = (facetT?)SETfirst_(bestfacet!.neighbors!);
				qh_distplane(point, facet, ref dist);
				if (dist > bestdist
					&& (!facet!.upperdelaunay || (!noupper && dist >= qh.MINoutside)))
				{
					bestdist = dist;
					bestfacet = facet;
				}
			}
		}
		dist = bestdist;
		if (want_isoutside && bestdist < qh.MINoutside)
			isoutside = false;
		return bestfacet;
	}

	public static facetT? qh_findbestnew(pointT[] point, facetT? startfacet, ref realT dist, bool want_isoutside, ref bool isoutside)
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
		if (!want_isoutside)
			distoutside = REALmax;
		else distoutside = qh_DISToutside;
		if (want_isoutside)
			isoutside = true;

		for (i = 0, facet = startfacet; i < 2; i++, facet = qh.newfacet_list)
		{
			if (facet != null) for (; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet == startfacet && i != 0)
					break;
				qh_distplane(point, facet, ref dist);
				if (facet.upperdelaunay)
				{
					if (dist > bestdist2)
					{
						bestdist2 = dist;
						bestfacet2 = facet;
						if (dist >= distoutside)
						{
							bestfacet = facet;
							return bestfacet;
						}
					}
				}
				else if (dist > bestdist)
				{
					bestdist = dist;
					bestfacet = facet;
					if (dist >= distoutside)
						return bestfacet;
				}
			}
		}
		newfacet = bestfacet != null ? bestfacet : bestfacet2;
		neighbor = null; if (newfacet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)newfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (!neighbor.newfacet)
			{
				qh_distplane(point, neighbor, ref dist);
				if (neighbor.upperdelaunay)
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
			|| (want_isoutside && bestdist2 >= qh.MINoutside && bestdist2 > bestdist))
		{
			dist = bestdist2;
			bestfacet = bestfacet2;
		}
		else
			dist = bestdist;
		if (want_isoutside && dist < qh.MINoutside)
			isoutside = false;
		return bestfacet;
	}
}
