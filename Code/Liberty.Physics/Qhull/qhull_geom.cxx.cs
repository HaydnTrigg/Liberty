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
			zzinc_(Zback0);
			nearzero = True;
			qh_precision("zero diagonal on back substitution");
		}
	}

	public static void qh_distplane(pointT* point, facetT? facet, ref realT dist)
	{
		coordT* normal = facet!.normal, coordp;
		coordT randr;
		int k;

		switch (qh.hull_dim)
		{
			case 2:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1];
				break;
			case 3:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2];
				break;
			case 4:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2] + point[3] * normal[3];
				break;
			case 5:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2] + point[3] * normal[3] + point[4] * normal[4];
				break;
			case 6:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2] + point[3] * normal[3] + point[4] * normal[4] + point[5] * normal[5];
				break;
			case 7:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2] + point[3] * normal[3] + point[4] * normal[4] + point[5] * normal[5] + point[6] * normal[6];
				break;
			case 8:
				dist = facet.offset + point[0] * normal[0] + point[1] * normal[1] + point[2] * normal[2] + point[3] * normal[3] + point[4] * normal[4] + point[5] * normal[5] + point[6] * normal[6] + point[7] * normal[7];
				break;
			default:
				dist = facet.offset;
				coordp = point;
				for (k = qh.hull_dim; k-- != 0;)
					dist += *coordp++ * *normal++;
				break;
		}
		zinc_(Zdistplane);
		if (qh.RANDOMdist == 0 && qh.IStracing < 4)
			return;
		if (qh.RANDOMdist != 0)
		{
			randr = qh_RANDOMint;
			dist += (2.0 * randr / qh_RANDOMmax - 1.0) *
				qh.RANDOMfactor * qh.MAXabs_coord;
		}
		if (qh.IStracing >= 4)
		{
			ivp_message("qh_distplane: ");
			ivp_message(qh_printf_g(dist, 6, 16) + " ");
			ivp_message($"from p{qh_pointid(point)} to f{facet!.id}\n");
		}
		return;
	}

	public static void qh_gausselim(realT** rows, int numrow, int numcol, ref boolT sign, ref boolT nearzero)
	{
		realT* ai, ak, rowp, pivotrow;
		realT n, pivot, pivot_abs = 0.0, temp;
		int i, j, k, pivoti, flip = 0;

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
				flip ^= 1;
			}
			if (pivot_abs <= qh.NEARzero[k])
			{
				nearzero = True;
				if (pivot_abs == 0.0)
				{
					if (qh.IStracing >= 4)
					{
						ivp_message($"qh_gausselim: 0 pivot at column {k}. ({qh_printf_g(pivot_abs, 2, 2)} < {qh_printf_g(qh.DISTround, 2, 2)})\n");
					}
					zzinc_(Zgauss0);
					qh_precision("zero pivot for Gaussian elimination");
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
		wmin_(Wmindenom, pivot_abs);
	}

	public static realT qh_getangle(pointT* vect1, pointT* vect2)
	{
		realT angle = 0, randr;
		int k;

		for (k = qh.hull_dim; k-- != 0;)
			angle += *vect1++ * *vect2++;
		if (qh.RANDOMdist != 0)
		{
			randr = qh_RANDOMint;
			angle += (2.0 * randr / qh_RANDOMmax - 1.0) *
				qh.RANDOMfactor;
		}
		return (angle);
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
			qh_errexit(qh_ERRqhull, null, null);
		}
		center = (pointT*)qh_memalloc(qh.normal_size);
		for (k = 0; k < qh.hull_dim; k++)
		{
			coord = center + k;
			*coord = 0.0;
			vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
				*coord += vertex.point[k];
			*coord /= count;
		}
		return (center);
	}

	public static pointT* qh_getcentrum(facetT? facet)
	{
		realT dist = 0;
		pointT* centrum, point;

		point = qh_getcenter(facet!.vertices);
		zzinc_(Zcentrumtests);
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
				zzinc_(Zbestdist);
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

	public static void qh_normalize(coordT* normal, int dim, boolT toporient)
	{
		qh_normalize2(normal, dim, toporient, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<boolT>());
	}

	public static void qh_normalize2(coordT* normal, int dim, boolT toporient, ref realT minnorm, ref boolT ismin)
	{
		int k;
		realT* colp, maxp, norm1, norm2, norm3;
		realT norm = 0, temp;
		boolT zerodiv = False;

		norm1 = normal + 1;
		norm2 = normal + 2;
		norm3 = normal + 3;
		if (dim == 2)
			norm = sqrt((*normal) * (*normal) + (*norm1) * (*norm1));
		else if (dim == 3)
			norm = sqrt((*normal) * (*normal) + (*norm1) * (*norm1) + (*norm2) * (*norm2));
		else if (dim == 4)
		{
			norm = sqrt((*normal) * (*normal) + (*norm1) * (*norm1) + (*norm2) * (*norm2)
				+ (*norm3) * (*norm3));
		}
		else if (dim > 4)
		{
			norm = (*normal) * (*normal) + (*norm1) * (*norm1) + (*norm2) * (*norm2)
				+ (*norm3) * (*norm3);
			for (k = dim - 4, colp = normal + 4; k-- != 0; colp++)
				norm += (*colp) * (*colp);
			norm = sqrt(norm);
		}
		if (!Unsafe.IsNullRef(ref minnorm))
		{
			if (norm < minnorm)
				ismin = True;
			else
				ismin = False;
		}
		wmin_(Wmindenom, norm);
		if (norm > qh.MINdenom)
		{
			if (toporient == 0)
				norm = -norm;
			*normal /= norm;
			*norm1 /= norm;
			if (dim == 2)
			{
			}
			else if (dim == 3)
				*norm2 /= norm;
			else if (dim == 4)
			{
				*norm2 /= norm;
				*norm3 /= norm;
			}
			else if (dim > 4)
			{
				*norm2 /= norm;
				*norm3 /= norm;
				for (k = dim - 4, colp = normal + 4; k-- != 0;)
					*colp++ /= norm;
			}
		}
		else if (norm == 0.0)
		{
			temp = sqrt(1.0 / dim);
			for (k = dim, colp = normal; k-- != 0;)
				*colp++ = temp;
		}
		else
		{
			if (toporient == 0)
				norm = -norm;
			for (k = dim, colp = normal; k-- != 0; colp++)
			{
				temp = qh_divzero(*colp, norm, qh.MINdenom_1, ref zerodiv);
				if (zerodiv == 0)
					*colp = temp;
				else
				{
					maxp = qh_maxabsval(normal, dim);
					temp = ((*maxp * norm >= 0.0) ? 1.0 : -1.0);
					for (k = dim, colp = normal; k-- != 0; colp++)
						*colp = 0.0;
					*maxp = temp;
					zzinc_(Znearlysingular);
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
		for (k = qh.hull_dim; k-- != 0;)
			*(np++) = *point++ - dist * *normal++;
		return (newpoint);
	}

	public static void qh_setfacetplane(facetT? facet)
	{
		pointT* point;
		vertexT? vertex;
		int vertexp;
		int k, i, normsize = qh.normal_size, oldtrace = 0;
		realT dist = 0;
		coordT* coord, gmcoord;
		pointT* point0 = ((vertexT?)SETfirst_(facet!.vertices!))!.point;
		boolT nearzero = False;

		zzinc_(Zsetplane);
		if (facet.normal == null)
			facet.normal = (coordT*)qh_memalloc(normsize);
		if (facet == qh.tracefacet)
		{
			oldtrace = qh.IStracing;
			qh.IStracing = 5;
			ivp_message($"qh_setfacetplane: facet f{facet.id} created.\n");
			ivp_message($"  Last point added to hull was p{qh.furthest_id}.");
			ivp_message("\n\nCurrent summary is:\n");
		}
		if (qh.hull_dim <= 4)
		{
			i = 0;
			if (qh.RANDOMdist != 0)
			{
				gmcoord = qh.gm_matrix;
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					qh.gm_row[i++] = gmcoord;
					coord = vertex.point;
					for (k = qh.hull_dim; k-- != 0;)
						*(gmcoord++) = *coord++ * qh_randomfactor();
				}
			}
			else
			{
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
					qh.gm_row[i++] = vertex.point;
			}
			qh_sethyperplane_det(qh.hull_dim, qh.gm_row, point0, facet.toporient,
				facet.normal, ref facet.offset, ref nearzero);
		}
		if (qh.hull_dim > 4 || nearzero != 0)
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
					for (k = qh.hull_dim; k-- != 0;)
						*(gmcoord++) = *coord++ - *point++;
				}
			}
			qh.gm_row[i] = gmcoord;
			if (qh.RANDOMdist != 0)
			{
				gmcoord = qh.gm_matrix;
				for (i = qh.hull_dim - 1; i-- != 0;)
				{
					for (k = qh.hull_dim; k-- != 0;)
						*(gmcoord++) *= qh_randomfactor();
				}
			}
			qh_sethyperplane_gauss(qh.hull_dim, qh.gm_row, point0, facet.toporient,
				facet.normal, ref facet.offset, ref nearzero);
			if (nearzero != 0)
			{
				if (qh_orientoutside(facet) != 0)
				{
				}
			}
		}
		facet.upperdelaunay = False;
		if (qh.DELAUNAY != 0)
		{
			if (qh.UPPERdelaunay != 0)
			{
				if (facet.normal[qh.hull_dim - 1] >= qh.ANGLEround * qh_ZEROdelaunay)
					facet.upperdelaunay = True;
			}
			else
			{
				if (facet.normal[qh.hull_dim - 1] > -qh.ANGLEround * qh_ZEROdelaunay)
					facet.upperdelaunay = True;
			}
		}
		if (qh.PRINTstatistics != 0 || qh.IStracing != 0 || qh.TRACElevel != 0 || qh.JOGGLEmax < REALmax)
		{
			qh.old_randomdist = qh.RANDOMdist;
			qh.RANDOMdist = False;
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.point != point0)
				{
					boolT istrace = False;
					zinc_(Zdiststat);
					qh_distplane(vertex.point, facet, ref dist);
					dist = fabs_(dist);
					zinc_(Znewvertex);
					wadd_(Wnewvertex, dist);
					if (dist > wwval_(Wnewvertexmax))
					{
						wwval_(Wnewvertexmax) = dist;
						if (dist > qh.max_outside)
						{
							qh.max_outside = dist;
							if (dist > qh.TRACEdist)
								istrace = True;
						}
					}
					else if (-dist > qh.TRACEdist)
						istrace = True;
					if (istrace != 0)
					{
						ivp_message($"qh_setfacetplane: ====== vertex p{qh_pointid(vertex.point)} (v{vertex.id}) increases max_outside to {qh_printf_g(dist, 2, 2)} for new facet f{facet.id} last p{qh.furthest_id}\n");
					}
				}
			}
			qh.RANDOMdist = qh.old_randomdist;
		}
		if (qh.IStracing >= 3)
		{
			ivp_message($"qh_setfacetplane: f{facet.id} offset {qh_printf_g(facet.offset, 2, 2)} normal: ");
			for (k = 0; k < qh.hull_dim; k++)
				ivp_message($"{qh_printf_g(facet.normal[k], 2, 2)} ");
			ivp_message("\n");
		}
		if (facet == qh.tracefacet)
			qh.IStracing = oldtrace;
	}

	public static void qh_sethyperplane_det(int dim, coordT** rows, coordT* point0, boolT toporient, coordT* normal, ref realT offset, ref boolT nearzero)
	{
		realT maxround, dist;
		int i;
		pointT* point;

		if (dim == 2)
		{
			normal[0] = (*(rows[1] + 1) - *(rows[0] + 1));
			normal[1] = (*(rows[0]) - *(rows[1]));
			qh_normalize2(normal, dim, toporient, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<boolT>());
			offset = -(point0[0] * normal[0] + point0[1] * normal[1]);
			nearzero = False;
		}
		else if (dim == 3)
		{
			normal[0] = det2_((*(rows[2] + 1) - *(rows[0] + 1)), (*(rows[2] + 2) - *(rows[0] + 2)),
				(*(rows[1] + 1) - *(rows[0] + 1)), (*(rows[1] + 2) - *(rows[0] + 2)));
			normal[1] = det2_((*(rows[1]) - *(rows[0])), (*(rows[1] + 2) - *(rows[0] + 2)),
				(*(rows[2]) - *(rows[0])), (*(rows[2] + 2) - *(rows[0] + 2)));
			normal[2] = det2_((*(rows[2]) - *(rows[0])), (*(rows[2] + 1) - *(rows[0] + 1)),
				(*(rows[1]) - *(rows[0])), (*(rows[1] + 1) - *(rows[0] + 1)));
			qh_normalize2(normal, dim, toporient, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<boolT>());
			offset = -(point0[0] * normal[0] + point0[1] * normal[1]
				+ point0[2] * normal[2]);
			maxround = qh.DISTround;
			for (i = dim; i-- != 0;)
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
		}
		else if (dim == 4)
		{
			normal[0] = -det3_((*(rows[2] + 1) - *(rows[0] + 1)), (*(rows[2] + 2) - *(rows[0] + 2)), (*(rows[2] + 3) - *(rows[0] + 3)),
				(*(rows[1] + 1) - *(rows[0] + 1)), (*(rows[1] + 2) - *(rows[0] + 2)), (*(rows[1] + 3) - *(rows[0] + 3)),
				(*(rows[3] + 1) - *(rows[0] + 1)), (*(rows[3] + 2) - *(rows[0] + 2)), (*(rows[3] + 3) - *(rows[0] + 3)));
			normal[1] = det3_((*(rows[2]) - *(rows[0])), (*(rows[2] + 2) - *(rows[0] + 2)), (*(rows[2] + 3) - *(rows[0] + 3)),
				(*(rows[1]) - *(rows[0])), (*(rows[1] + 2) - *(rows[0] + 2)), (*(rows[1] + 3) - *(rows[0] + 3)),
				(*(rows[3]) - *(rows[0])), (*(rows[3] + 2) - *(rows[0] + 2)), (*(rows[3] + 3) - *(rows[0] + 3)));
			normal[2] = -det3_((*(rows[2]) - *(rows[0])), (*(rows[2] + 1) - *(rows[0] + 1)), (*(rows[2] + 3) - *(rows[0] + 3)),
				(*(rows[1]) - *(rows[0])), (*(rows[1] + 1) - *(rows[0] + 1)), (*(rows[1] + 3) - *(rows[0] + 3)),
				(*(rows[3]) - *(rows[0])), (*(rows[3] + 1) - *(rows[0] + 1)), (*(rows[3] + 3) - *(rows[0] + 3)));
			normal[3] = det3_((*(rows[2]) - *(rows[0])), (*(rows[2] + 1) - *(rows[0] + 1)), (*(rows[2] + 2) - *(rows[0] + 2)),
				(*(rows[1]) - *(rows[0])), (*(rows[1] + 1) - *(rows[0] + 1)), (*(rows[1] + 2) - *(rows[0] + 2)),
				(*(rows[3]) - *(rows[0])), (*(rows[3] + 1) - *(rows[0] + 1)), (*(rows[3] + 2) - *(rows[0] + 2)));
			qh_normalize2(normal, dim, toporient, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<boolT>());
			offset = -(point0[0] * normal[0] + point0[1] * normal[1]
				+ point0[2] * normal[2] + point0[3] * normal[3]);
			maxround = qh.DISTround;
			for (i = dim; i-- != 0;)
			{
				point = rows[i];
				if (point != point0)
				{
					dist = offset + (point[0] * normal[0] + point[1] * normal[1]
						+ point[2] * normal[2] + point[3] * normal[3]);
					if (dist > maxround || dist < -maxround)
					{
						nearzero = True;
						break;
					}
				}
			}
		}
		if (nearzero != 0)
		{
			zzinc_(Zminnorm);
			zzinc_(Znearlysingular);
		}
	}

	public static void qh_sethyperplane_gauss(int dim, coordT** rows, pointT* point0, boolT toporient, coordT* normal, ref coordT offset, ref boolT nearzero)
	{
		coordT* pointcoord, normalcoef;
		int k;
		boolT sign = toporient, nearzero2 = False;

		qh_gausselim(rows, dim - 1, dim, ref sign, ref nearzero);
		for (k = dim - 1; k-- != 0;)
		{
			if ((rows[k])[k] < 0)
				sign ^= 1;
		}
		if (nearzero != 0)
		{
			zzinc_(Znearlysingular);
			qh_backnormal(rows, dim - 1, dim, sign, normal, ref nearzero2);
		}
		else
		{
			qh_backnormal(rows, dim - 1, dim, sign, normal, ref nearzero2);
			if (nearzero2 != 0)
			{
				zzinc_(Znearlysingular);
			}
		}
		if (nearzero2 != 0)
			nearzero = True;
		qh_normalize2(normal, dim, True, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<boolT>());
		pointcoord = point0;
		normalcoef = normal;
		offset = -(*pointcoord++ * *normalcoef++);
		for (k = dim - 1; k-- != 0;)
			offset -= *pointcoord++ * *normalcoef++;
	}
}

public static unsafe partial class qhull
{

	public static facetT? qh_findbest(pointT* point, facetT? startfacet, boolT bestoutside, boolT newfacets, boolT noupper, ref realT dist, ref boolT isoutside, ref int numpart)
	{
		realT bestdist = -REALmax / 2 , searchdist;
		realT cutoff, mincutoff;
		facetT? facet, neighbor, bestfacet = null;
		int neighborp;
		int oldtrace = qh.IStracing;
		int searchsize = 0;
		boolT newbest;
		boolT ischeckmax = (bestoutside != 0 && newfacets == 0 && Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT ispartition = (newfacets != 0 && !Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT isfindfacet = (newfacets == 0 && !Unsafe.IsNullRef(ref isoutside)) ? True : False;
		boolT testhorizon = (ispartition != 0 && (bestoutside != 0 || qh.APPROXhull != 0 || qh.MERGING != 0)) ? True : False;

		if (ischeckmax == 0 && ispartition == 0 && isfindfacet == 0)
		{
			ivp_message("qhull internal error (qh_findbest): unknown combination of arguments\n");
			qh_errexit(qh_ERRqhull, startfacet, null);
		}
		if (qh.TRACElevel != 0 && qh.TRACEpoint >= 0 && qh.TRACEpoint == qh_pointid(point))
		{
			qh.IStracing = qh.TRACElevel;
			ivp_message($"qh_findbest: point p{qh.TRACEpoint} starting at f{startfacet!.id} bestoutside? {bestoutside} newfacets {newfacets}\n");
			ivp_message($"  Last point added to hull was p{qh.furthest_id}.");
		}
		if (!Unsafe.IsNullRef(ref isoutside))
			isoutside = True;

		if (startfacet!.flipped == 0)
		{
			numpart = 1;
			qh_distplane(point, startfacet, ref dist);
			if (startfacet.upperdelaunay == 0 || (noupper == 0 && dist >= qh.MINoutside))
			{
				bestdist = dist;
				bestfacet = startfacet;
				if (bestoutside == 0 && dist >= qh.MINoutside)
					goto LABELreturn_best;
			}
			if (ischeckmax != 0 && (qh.ONLYgood == 0 || startfacet.good != 0) && dist > startfacet.maxoutside)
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
			if ((cutoff) > (mincutoff)) (cutoff) = (mincutoff);
		}
		startfacet.visitid = ++qh.visit_id;
		facet = startfacet;
		do
		{
			if (True != 0)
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
						(numpart)++;
						qh_distplane(point, neighbor, ref dist);
						if (bestoutside == 0 && dist >= qh.MINoutside
							&& (noupper == 0 || neighbor.upperdelaunay == 0))
						{
							bestfacet = neighbor;
							goto LABELreturn_best;
						}
						if (ischeckmax != 0)
						{
							if ((qh.ONLYgood == 0 || neighbor.good != 0)
								&& dist > neighbor.maxoutside)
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
									if ((cutoff) > (mincutoff)) (cutoff) = (mincutoff);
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
			}
		} while
			(searchsize != 0 && (facet = (facetT?)qh_setdellast(qh.searchset)) != null);
		if (ischeckmax == 0)
		{
			if (bestfacet == null)
			{
				ivp_message($"qh_findbest: point p{qh.TRACEpoint} starting at f{startfacet.id} bestoutside? {bestoutside} newfacets {newfacets}\n");
				qh.FORCEoutput = True;
				qh_errexit(qh_ERRqhull, startfacet, null);
			}
			if (ispartition != 0 && qh.findbest_notsharp == 0 && bestdist < -qh.DISTround)
			{
				if (qh_findbestsharp(point, ref bestfacet, ref bestdist, ref numpart) != 0)
					qh.findbestnew = True;
				else
					qh.findbest_notsharp = True;
			}
			if (testhorizon != 0)
			{
				facet = (facetT?)SETfirst_(bestfacet!.neighbors!);
				(numpart)++;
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
		qh.IStracing = oldtrace;
		return bestfacet;
	}

	public static facetT? qh_findbestnew(pointT* point, facetT? startfacet, ref realT dist, ref boolT isoutside, ref int numpart)
	{
		realT bestdist = -REALmax, bestdist2 = -REALmax;
		facetT? neighbor, bestfacet = null, newfacet, facet;
		int neighborp;
		facetT? bestfacet2 = null;
		int oldtrace = qh.IStracing, i;
		realT distoutside;

		if (startfacet == null)
		{
			qh_errexit(qh_ERRqhull, null, null);
		}
		if (qh.BESToutside != 0 || Unsafe.IsNullRef(ref isoutside))
			distoutside = REALmax;
		else if (qh.MERGING != 0)
			distoutside = qh_DISToutside;
		else
			distoutside = qh.MINoutside;
		if (qh.TRACElevel != 0 && qh.TRACEpoint >= 0 && qh.TRACEpoint == qh_pointid(point))
		{
			qh.IStracing = qh.TRACElevel;
		}
		if (!Unsafe.IsNullRef(ref isoutside))
			isoutside = True;
		numpart = 0;

		for (i = 0, facet = startfacet; i < 2; i++, facet = qh.newfacet_list)
		{
			if (facet != null) for (; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet == startfacet && i != 0)
					break;
				qh_distplane(point, facet, ref dist);
				(numpart)++;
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
				(numpart)++;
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
		qh.IStracing = oldtrace;
		return bestfacet;
	}
}
