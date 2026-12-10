using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static unsafe partial class qhull_poly
{
	public static void qh_addhash(object? newelem, setT? hashtable, int hashsize, uint hash)
	{
		int scan;
		object? elem;

		for (scan = (int)hash; (elem = SETelem_(hashtable, scan)) != null;
			 scan = (++scan >= hashsize ? 0 : scan))
		{
			if (elem == newelem)
				break;
		}
		if (elem == null)
			hashtable.e[scan].p = newelem;
	}

	public static void qh_check_maxout()
	{
		facetT? facet, bestfacet, neighbor, facetlist = null;
		int neighborp;
		realT dist = 0, maxoutside, minvertex;
		pointT* point;
		int numpart = 0, facet_i, facet_n, notgood = 0;
		setT? facets, vertices;
		vertexT? vertex;

		maxoutside = minvertex = 0;
		if (qh.VERTEXneighbors != 0
		&& (qh.PRINTsummary != 0 || qh.KEEPinside != 0 || qh.KEEPcoplanar != 0
			|| qh.TRACElevel != 0 || qh.PRINTstatistics != 0
			|| qh.PRINTout[0] == qh_PRINTsummary || qh.PRINTout[0] == qh_PRINTnone))
		{
			vertices = qh_pointvertex( );
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
			{
				neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
				{
					zinc_(Zdistvertex);
					qh_distplane(vertex.point, neighbor, ref dist);
					if ((minvertex) > (dist)) (minvertex) = (dist);
					if (-dist > qh.TRACEdist || dist > qh.TRACEdist
					|| neighbor == qh.tracefacet || vertex == qh.tracevertex)
						ivp_message($"qh_check_maxout: p{qh_pointid(vertex.point)} (v{vertex.id}) is {qh_printf_g(dist, 0, 2)} from f{neighbor.id}\n");
				}
			}
			if (qh.MERGING != 0)
			{
				wmin_(Wminvertex, qh.min_vertex);
			}
			qh.min_vertex = minvertex;
			qh_settempfree(ref vertices);
		}
		facets = qh_pointfacet( );
		facet = null; if (facets != null) for (facet_i = 0, facet = (facetT?)facets.e[0].p,
			facet_n = qh_setsize(facets); facet_i < facet_n; facet = (facetT?)facets.e[++facet_i].p)
		{
			if (facet != null)
			{
				point = qh_point(facet_i);
				if (point == qh.GOODpointp)
					continue;
				zinc_(Ztotcheck);
				bestfacet = qh_findbest(point, facet, qh_ALL, False, False ,
					ref dist, ref Unsafe.NullRef<boolT>(), ref numpart);
				zadd_(Zcheckpart, numpart);
				if (bestfacet != null && dist > maxoutside)
				{
					if (qh.ONLYgood != 0 && bestfacet.good == 0
					&& !((bestfacet = qh_findgooddist(point, bestfacet, ref dist, ref facetlist)) != null
						 && dist > maxoutside))
						notgood++;
					else
						maxoutside = dist;
				}
				if (dist > qh.TRACEdist || (bestfacet != null && bestfacet == qh.tracefacet))
					ivp_message($"qh_check_maxout: p{qh_pointid(point)} is {qh_printf_g(dist, 0, 2)} above f{bestfacet.id}\n");
			}
		}
		qh_settempfree(ref facets);
		wval_(Wmaxout) = maxoutside - qh.max_outside;
		wmax_(Wmaxoutside, qh.max_outside);
		qh.max_outside = maxoutside;
		qh_nearcoplanar( );
		qh.maxoutdone = True;
	}

	public static void qh_checkconvex(facetT? facetlist, int fault)
	{
		facetT? facet, neighbor, errfacet1 = null, errfacet2 = null;
		int neighborp;
		vertexT? vertex;
		realT dist = 0;
		pointT* centrum;
		boolT waserror = False, tempcentrum = False, allsimplicial;
		int neighbor_i;

		if (qh.RERUN == 0)
		{
			zzval_(Zconcaveridges) = 0;
			zzval_(Zcoplanarridges) = 0;
		}
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.flipped != 0)
			{
				qh_precision("flipped facet");
				ivp_message($"qhull precision error: f{facet.id} is flipped (interior point is outside)\n");
				errfacet1 = facet;
				waserror = True;
				continue;
			}
			if (qh.MERGING != 0 && (qh.ZEROcentrum == 0 || facet.simplicial == 0))
				allsimplicial = False;
			else
			{
				allsimplicial = True;
				neighbor_i = 0;
				neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				{
					vertex = (vertexT?)facet.vertices.e[neighbor_i++].p;
					if (neighbor.simplicial == 0)
					{
						allsimplicial = False;
						continue;
					}
					qh_distplane(vertex.point, neighbor, ref dist);
					if (dist > -qh.DISTround)
					{
						if (fault == qh_DATAfault)
						{
							qh_precision("coplanar or concave ridge");
							qh_errexit(qh_ERRsingular, null, null);
						}
						if (dist > qh.DISTround)
						{
							zzinc_(Zconcaveridges);
							qh_precision("concave ridge");
							errfacet1 = facet;
							errfacet2 = neighbor;
							waserror = True;
						}
						else if (qh.ZEROcentrum != 0)
						{
							if (dist > 0)
							{
								zzinc_(Zcoplanarridges);
								qh_precision("coplanar ridge");
								errfacet1 = facet;
								errfacet2 = neighbor;
								waserror = True;
							}
						}
						else
						{
							zzinc_(Zcoplanarridges);
							qh_precision("coplanar ridge");
						}
					}
				}
			}
			if (allsimplicial == 0)
			{
				if (qh.CENTERtype == qh_AScentrum)
				{
					if (facet.center == null)
						facet.center = qh_getcentrum(facet);
					centrum = facet.center;
				}
				else
				{
					centrum = qh_getcentrum(facet);
					tempcentrum = True;
				}
				neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				{
					if (qh.ZEROcentrum != 0 && facet.simplicial != 0 && neighbor.simplicial != 0)
						continue;
					zzinc_(Zdistconvex);
					qh_distplane(centrum, neighbor, ref dist);
					if (dist > qh.DISTround)
					{
						zzinc_(Zconcaveridges);
						qh_precision("concave ridge");
						errfacet1 = facet;
						errfacet2 = neighbor;
						waserror = True;
					}
					else if (dist >= 0.0)
					{
						zzinc_(Zcoplanarridges);
						qh_precision("coplanar ridge");
						errfacet1 = facet;
						errfacet2 = neighbor;
						waserror = True;
					}
				}
				if (tempcentrum != 0)
					qh_memfree(centrum, qh.normal_size);
			}
		}
		if (waserror != 0 && qh.FORCEoutput == 0)
			qh_errexit2(qh_ERRprec, errfacet1, errfacet2);
	}


	public static void qh_checkfacet(facetT? facet, boolT newmerge, ref boolT waserrorp)
	{
		facetT? neighbor, errother = null;
		int neighborp;
		ridgeT? ridge, errridge = null, ridge2;
		int ridgep;
		vertexT? vertex;
		int vertexp;
		uint previousid = int.MaxValue;
		int numneighbors, numvertices, numridges = 0, numRvertices = 0;
		boolT waserror = False;
		int skipA, skipB, ridge_i, ridge_n, i;
		setT? intersection;

		if (facet.visible != 0)
		{
			ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} is on the visible_list\n");
			qh_errexit(qh_ERRqhull, facet, null);
		}
		if (facet.normal == null)
		{
			waserror = True;
		}
		qh_setcheck(facet.vertices, "vertices for f", (int)facet.id);
		qh_setcheck(facet.ridges, "ridges for f", (int)facet.id);
		qh_setcheck(facet.outsideset, "outsideset for f", (int)facet.id);
		qh_setcheck(facet.coplanarset, "coplanarset for f", (int)facet.id);
		qh_setcheck(facet.neighbors, "neighbors for f", (int)facet.id);
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			if (vertex.deleted != 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): deleted vertex v{vertex.id} in f{facet.id}\n");
				waserror = True;
			}
			if (vertex.id >= previousid)
			{
				ivp_message($"qhull internal error (qh_checkfacet): vertices of f{facet.id} are not in descending id order at v{vertex.id}\n");
				waserror = True;
				break;
			}
			previousid = vertex.id;
		}
		numneighbors = qh_setsize(facet.neighbors);
		numvertices = qh_setsize(facet.vertices);
		numridges = qh_setsize(facet.ridges);
		if (facet.simplicial != 0)
		{
			if (numvertices + numneighbors != 2 * qh.hull_dim
			&& facet.degenerate == 0 && facet.redundant == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for simplicial facet f{facet.id}, #vertices {numvertices} + #neighbors {numneighbors} != 2*qh hull_dim\n");
				waserror = True;
			}
		}
		else
		{
			if (newmerge == 0
			&& (numvertices < qh.hull_dim || numneighbors < qh.hull_dim)
			&& facet.degenerate == 0 && facet.redundant == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for facet f{facet.id}, #vertices {numvertices} or #neighbors {numneighbors} < qh hull_dim\n");
				waserror = True;
			}
			if (numridges < numneighbors
			|| (qh.hull_dim == 3 && numvertices != numridges && qh.NEWfacets == 0)
			|| (qh.hull_dim == 2 && numridges + numvertices + numneighbors != 6))
			{
				if (facet.degenerate == 0 && facet.redundant == 0)
				{
					ivp_message($"qhull internal error (qh_checkfacet): for facet f{facet.id}, #ridges {numridges} < #neighbors {numneighbors} or (3-d) != #vertices {numvertices} or (2-d) not all 2\n");
					waserror = True;
				}
			}
		}
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == qh_MERGEridge || neighbor == qh_DUPLICATEridge)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} still has a MERGE or DUP neighbor\n");
				qh_errexit(qh_ERRqhull, facet, null);
			}
			neighbor.seen = True;
		}
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (qh_setin(neighbor.neighbors, facet) == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} has neighbor f{neighbor.id}, but f{neighbor.id} does not have neighbor f{facet.id}\n");
				errother = neighbor;
				waserror = True;
			}
			if (neighbor.seen == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} has a duplicate neighbor f{neighbor.id}\n");
				errother = neighbor;
				waserror = True;
			}
			neighbor.seen = False;
		}
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			qh_setcheck(ridge.vertices, "vertices for r", (int)ridge.id);
			ridge.seen = False;
		}
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			if (ridge.seen != 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} has a duplicate ridge r{ridge.id}\n");
				errridge = ridge;
				waserror = True;
			}
			ridge.seen = True;
			numRvertices = qh_setsize(ridge.vertices);
			if (numRvertices != qh.hull_dim - 1)
			{
				ivp_message($"qhull internal error (qh_checkfacet): ridge between f{ridge.top.id} and f{ridge.bottom.id} has {numRvertices} vertices\n");
				errridge = ridge;
				waserror = True;
			}
			neighbor = otherfacet_(ridge, facet);
			neighbor.seen = True;
			if (qh_setin(facet.neighbors, neighbor) == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for facet f{facet.id}, neighbor f{neighbor.id} of ridge r{ridge.id} not in facet\n");
				errridge = ridge;
				waserror = True;
			}
		}
		if (facet.simplicial == 0)
		{
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.seen == 0)
				{
					ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} does not have a ridge for neighbor f{neighbor.id}\n");
					errother = neighbor;
					waserror = True;
				}
				intersection = qh_vertexintersect_new(facet.vertices, neighbor.vertices);
				qh_settemppush(intersection);
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					vertex.seen = False;
					vertex.seen2 = False;
				}
				vertex = null; if (intersection != null) for (vertexp = 0; (vertex = (vertexT?)intersection.e[vertexp++].p) != null;)
					vertex.seen = True;
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				{
					if (neighbor != otherfacet_(ridge, facet))
						continue;
					vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
					{
						if (vertex.seen == 0)
						{
							ivp_message($"qhull internal error (qh_checkfacet): vertex v{vertex.id} in r{ridge.id} not in f{facet.id} intersect f{neighbor.id}\n");
							qh_errexit(qh_ERRqhull, facet, ridge);
						}
						vertex.seen2 = True;
					}
				}
				if (newmerge == 0)
				{
					vertex = null; if (intersection != null) for (vertexp = 0; (vertex = (vertexT?)intersection.e[vertexp++].p) != null;)
					{
						if (vertex.seen2 == 0)
						{
							if (qh.IStracing >= 3 || qh.MERGING == 0)
							{
								ivp_message($"qhull precision error (qh_checkfacet): vertex v{vertex.id} in f{facet.id} intersect f{neighbor.id} but\n not in a ridge.  This is ok under merging.  Last point was p{qh.furthest_id}\n");
								if (qh.FORCEoutput == 0 && qh.MERGING == 0)
								{
									if (qh.MERGING == 0)
										qh_errexit(qh_ERRqhull, null, null);
								}
							}
						}
					}
				}
				qh_settempfree(ref intersection);
			}
		}
		else
		{
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.simplicial != 0)
				{
					skipA = (neighborp - 1);
					skipB = qh_setindex(neighbor.neighbors, facet);
					if (qh_setequal_skip(facet.vertices, skipA, neighbor.vertices, skipB) == 0)
					{
						ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} skip {skipA} and neighbor f{neighbor.id} skip {skipB} do not match \n");
						errother = neighbor;
						waserror = True;
					}
				}
			}
		}
		if (qh.hull_dim < 5 && (qh.IStracing > 2 || qh.CHECKfrequently != 0))
		{
			ridge = null; if (facet.ridges != null) for (ridge_i = 0, ridge = (ridgeT?)facet.ridges.e[0].p,
				ridge_n = qh_setsize(facet.ridges); ridge_i < ridge_n; ridge = (ridgeT?)facet.ridges.e[++ridge_i].p)
			{
				for (i = ridge_i + 1; i < ridge_n; i++)
				{
					ridge2 = (ridgeT?)SETelem_(facet.ridges, i);
					if (qh_setequal(ridge.vertices, ridge2.vertices) != 0)
					{
						ivp_message($"qh_checkfacet: ridges r{ridge.id} and r{ridge2.id} have the same vertices\n");
						errridge = ridge;
						waserror = True;
					}
				}
			}
		}
		if (waserror != 0)
		{
			waserrorp = True;
		}
	}


	public static void qh_checkflipped_all(facetT? facetlist)
	{
		facetT? facet;
		boolT waserror = False;
		realT dist = 0;

		if (facetlist == qh.facet_list)
			zzval_(Zflippedfacets) = 0;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.normal != null && qh_checkflipped(facet, ref dist, False ) == 0)
			{
				ivp_message($"qhull precision error: facet f{facet.id} is flipped, distance= {qh_printf_g(dist, 6, 12)}\n");
				if (qh.FORCEoutput == 0)
				{
					waserror = True;
				}
			}
		}
		if (waserror != 0)
		{
			ivp_message($"\nA flipped facet occurs when its distance to the interior point is\ngreater than {qh_printf_g(-qh.DISTround, 2, 2)}, the maximum roundoff error.\n");
			qh_errexit(qh_ERRprec, null, null);
		}
	}

	public static void qh_checkpolygon(facetT? facetlist)
	{
		facetT? facet;
		vertexT? vertex, vertexlist;
		int vertexp;
		int numfacets = 0, numvertices = 0, numridges = 0;
		int totvneighbors = 0, totvertices = 0;
		boolT waserror = False, nextseen = False, visibleseen = False;

		if (facetlist != qh.facet_list || qh.ONLYgood != 0)
			nextseen = True;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet == qh.visible_list)
				visibleseen = True;
			if (facet.visible == 0)
			{
				if (nextseen == 0)
				{
					if (facet == qh.facet_next)
						nextseen = True;
					else if (qh_setsize(facet.outsideset) != 0
					&& !(qh.NARROWhull != 0 && qh.CHECKfrequently != 0))
					{
						ivp_message($"qhull internal error (qh_checkpolygon): f{facet.id} has outside set before qh facet_next\n");
						qh_errexit(qh_ERRqhull, facet, null);
					}
				}
				numfacets++;
				qh_checkfacet(facet, False, ref waserror);
			}
		}
		if (qh.visible_list != null && visibleseen == 0 && facetlist == qh.facet_list)
		{
			ivp_message($"qhull internal error (qh_checkpolygon): visible list f{qh.visible_list.id} no longer on facet list\n");
			qh_errexit(qh_ERRqhull, qh.visible_list, null);
		}
		if (facetlist == qh.facet_list)
			vertexlist = qh.vertex_list;
		else if (facetlist == qh.newfacet_list)
			vertexlist = qh.newvertex_list;
		else
			vertexlist = null;
		for (vertex = vertexlist; vertex != null && vertex.next != null; vertex = vertex.next)
		{
			vertex.seen = False;
			vertex.visitid = 0;
		}
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.visible != 0)
				continue;
			if (facet.simplicial != 0)
				numridges += qh.hull_dim;
			else
				numridges += qh_setsize(facet.ridges);
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				vertex.visitid++;
				if (vertex.seen == 0)
				{
					vertex.seen = True;
					numvertices++;
					if (qh_pointid(vertex.point) == -1)
					{
						ivp_message($"qhull internal error (qh_checkpolygon): unknown point {(nint)vertex.point:X8} for vertex v{vertex.id} first_point {(nint)qh.first_point:X8}\n");
						waserror = True;
					}
				}
			}
		}
		qh.vertex_visit += (uint)numfacets;
		if (facetlist == qh.facet_list)
		{
			if (numfacets != qh.num_facets - qh.num_visible)
			{
				ivp_message($"qhull internal error (qh_checkpolygon): actual number of facets is {numfacets}, cumulative facet count is {qh.num_facets - qh.num_visible}\n");
				waserror = True;
			}
			qh.vertex_visit++;
			if (qh.VERTEXneighbors != 0)
			{
				for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				{
					qh_setcheck(vertex.neighbors, "neighbors for v", (int)vertex.id);
					if (vertex.deleted != 0)
						continue;
					totvneighbors += qh_setsize(vertex.neighbors);
				}
				if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
					totvertices += qh_setsize(facet.vertices);
				if (totvneighbors != totvertices)
				{
					ivp_message($"qhull internal error (qh_checkpolygon): vertex neighbors inconsistent.  Totvneighbors {totvneighbors}, totvertices {totvertices}\n");
					waserror = True;
				}
			}
			if (numvertices != qh.num_vertices - qh_setsize(qh.del_vertices))
			{
				ivp_message($"qhull internal error (qh_checkpolygon): actual number of vertices is {numvertices}, cumulative vertex count is {qh.num_vertices - qh_setsize(qh.del_vertices)}\n");
				waserror = True;
			}
			if (qh.hull_dim == 2 && numvertices != numfacets)
			{
				ivp_message($"qhull internal error (qh_checkpolygon): #vertices {numvertices} != #facets {numfacets}\n");
				waserror = True;
			}
			if (qh.hull_dim == 3 && numvertices + numfacets - numridges / 2 != 2)
			{
				ivp_message($"qhull internal error (qh_checkpolygon): #vertices {numvertices} + #facets {numfacets} - #edges {numridges / 2} != 2\n");
				waserror = True;
			}
		}
		if (waserror != 0)
			qh_errexit(qh_ERRqhull, null, null);
	}


	public static void qh_checkvertex(vertexT? vertex)
	{
		boolT waserror = False;
		facetT? neighbor, errfacet = null;
		int neighborp;

		if (qh_pointid(vertex.point) == -1)
		{
			ivp_message($"qhull internal error (qh_checkvertex): unknown point id {(nint)vertex.point:X8}\n");
			waserror = True;
		}
		if (vertex.id >= qh.vertex_id)
		{
			ivp_message($"qhull internal error (qh_checkvertex): unknown vertex id {vertex.id}\n");
			waserror = True;
		}
		if (waserror == 0 && vertex.deleted == 0)
		{
			if (qh_setsize(vertex.neighbors) != 0)
			{
				neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
				{
					if (qh_setin(neighbor.vertices, vertex) == 0)
					{
						ivp_message($"qhull internal error (qh_checkvertex): neighbor f{neighbor.id} does not contain v{vertex.id}\n");
						errfacet = neighbor;
						waserror = True;
					}
				}
			}
		}
		if (waserror != 0)
		{
			qh_errexit(qh_ERRqhull, errfacet, null);
		}
	}

	public static void qh_clearcenters(qh_CENTER type)
	{
		facetT? facet;

		if (qh.CENTERtype != type)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (qh.CENTERtype == qh_ASvoronoi)
				{
					if (facet.center != null)
					{
						qh_memfree(facet.center, qh.center_size);
						facet.center = null;
					}
				}
				else
				{
					if (facet.center != null)
					{
						qh_memfree(facet.center, qh.normal_size);
						facet.center = null;
					}
				}
			}
			qh.CENTERtype = type;
		}
	}

	public static void qh_createsimplex(setT? vertices)
	{
		facetT? facet = null, newfacet;
		boolT toporient = True;
		int vertex_i, vertex_n, nth;
		setT? newfacets = qh_settemp(qh.hull_dim + 1);
		vertexT? vertex;

		qh.facet_list = qh.newfacet_list = qh.facet_tail = qh_newfacet();
		qh.num_facets = qh.num_vertices = 0;
		qh.vertex_list = qh.newvertex_list = qh.vertex_tail = qh_newvertex(null);
		vertex = null; if (vertices != null) for (vertex_i = 0, vertex = (vertexT?)vertices.e[0].p,
			vertex_n = qh_setsize(vertices); vertex_i < vertex_n; vertex = (vertexT?)vertices.e[++vertex_i].p)
		{
			newfacet = qh_newfacet();
			newfacet.vertices = qh_setnew_delnthsorted(vertices, vertex_n,
								vertex_i, 0);
			newfacet.toporient = toporient;
			qh_appendfacet(newfacet);
			newfacet.newfacet = True;
			qh_appendvertex(vertex);
			qh_setappend(ref newfacets, newfacet);
			toporient ^= True;
		}
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			nth = 0;
			if (qh.newfacet_list != null) for (facet = qh.newfacet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet != newfacet)
					newfacet.neighbors.e[nth++].p = facet;
			}
			qh_settruncate(newfacet.neighbors, qh.hull_dim);
		}
		qh_settempfree(ref newfacets);
	}

	public static void qh_delridge(ridgeT? ridge)
	{
		qh_setdel(ridge.top.ridges, ridge);
		qh_setdel(ridge.bottom.ridges, ridge);
		qh_setfree(ref (ridge.vertices));
	}


	public static void qh_delvertex(vertexT? vertex)
	{

		if (vertex == qh.tracevertex)
			qh.tracevertex = null;
		qh_removevertex(vertex);
		qh_setfree(ref vertex.neighbors);
	}


	public static setT? qh_facet3vertex(facetT? facet)
	{
		ridgeT? ridge, firstridge;
		vertexT? vertex = null;
		int cntvertices, cntprojected = 0;
		setT? vertices;

		cntvertices = qh_setsize(facet.vertices);
		vertices = qh_settemp(cntvertices);
		if (facet.simplicial != 0)
		{
			if (cntvertices != 3)
			{
				ivp_message($"qhull internal error (qh_facet3vertex): only {cntvertices} vertices for simplicial facet f{facet.id}\n");
				qh_errexit(qh_ERRqhull, facet, null);
			}
			qh_setappend(ref vertices, SETfirst_(facet.vertices));
			if ((facet.toporient ^ qh_ORIENTclock) != 0)
				qh_setappend(ref vertices, SETsecond_(facet.vertices));
			else
				qh_setaddnth(ref vertices, 0, SETsecond_(facet.vertices));
			qh_setappend(ref vertices, SETelem_(facet.vertices, 2));
		}
		else
		{
			ridge = firstridge = (ridgeT?)SETfirst_(facet.ridges);
			while ((ridge = qh_nextridge3d(ridge, facet, ref vertex)) != null)
			{
				qh_setappend(ref vertices, vertex);
				if (++cntprojected > cntvertices || ridge == firstridge)
					break;
			}
			if (ridge == null || cntprojected != cntvertices)
			{
				ivp_message($"qhull internal error (qh_facet3vertex): ridges for facet {facet.id} don't match up.  got at least {cntprojected}\n");
				qh_errexit(qh_ERRqhull, facet, ridge);
			}
		}
		return vertices;
	}

	public static int qh_findgood(facetT? facetlist, int goodhorizon)
	{
		facetT? facet, bestfacet = null;
		realT angle = 0, bestangle = REALmax, dist = 0;
		int numgood = 0;

		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.good != 0)
				numgood++;
		}
		if (qh.GOODvertex > 0 && qh.MERGING == 0)
		{
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				if (qh_isvertex(qh.GOODvertexp, facet.vertices) == null)
				{
					facet.good = False;
					numgood--;
				}
			}
		}
		if (qh.GOODpoint != 0 && numgood != 0)
		{
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.good != 0 && facet.normal != null)
				{
					zinc_(Zdistgood);
					qh_distplane(qh.GOODpointp, facet, ref dist);
					if ((qh.GOODpoint > 0) ^ (dist > 0.0))
					{
						facet.good = False;
						numgood--;
					}
				}
			}
		}
		if (qh.GOODthreshold != 0 && (numgood != 0 || goodhorizon != 0 || qh.GOODclosest != null))
		{
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.good != 0 && facet.normal != null)
				{
					if (qh_inthresholds(facet.normal, ref angle) == 0)
					{
						facet.good = False;
						numgood--;
						if (angle < bestangle)
						{
							bestangle = angle;
							bestfacet = facet;
						}
					}
				}
			}
			if (numgood == 0 && (goodhorizon == 0 || qh.GOODclosest != null))
			{
				if (qh.GOODclosest != null)
				{
					if (qh.GOODclosest.visible != 0)
						qh.GOODclosest = null;
					else
					{
						qh_inthresholds(qh.GOODclosest.normal, ref angle);
						if (angle < bestangle)
							bestfacet = qh.GOODclosest;
					}
				}
				if (bestfacet != null && bestfacet != qh.GOODclosest)
				{
					if (qh.GOODclosest != null)
						qh.GOODclosest.good = False;
					qh.GOODclosest = bestfacet;
					bestfacet.good = True;
					numgood++;
					return numgood;
				}
			}
			else if (qh.GOODclosest != null)
			{
				qh.GOODclosest.good = False;
				qh.GOODclosest = null;
			}
		}
		zadd_(Zgoodfacet, numgood);
		if (numgood == 0 && qh.GOODvertex > 0 && qh.MERGING == 0)
			return goodhorizon;
		return numgood;
	}

	public static void qh_findgood_all(facetT? facetlist)
	{
		facetT? facet, bestfacet = null;
		realT angle = 0, bestangle = REALmax;
		int numgood = 0, startgood;

		if (qh.GOODvertex == 0 && qh.GOODthreshold == 0 && qh.GOODpoint == 0
		&& qh.SPLITthresholds == 0)
			return;
		if (qh.ONLYgood == 0)
			qh_findgood(qh.facet_list, 0);
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.good != 0)
				numgood++;
		}
		if (qh.GOODvertex < 0 || (qh.GOODvertex > 0 && qh.MERGING != 0))
		{
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.good != 0 && ((qh.GOODvertex > 0) ^ (qh_isvertex(qh.GOODvertexp, facet.vertices) != null)))
				{
					if (--numgood == 0)
					{
						ivp_message($"qhull warning: good vertex p{qh_pointid(qh.GOODvertexp)} does not match last good facet f{facet.id}.  Ignored.\n");
						return;
					}
					facet.good = False;
				}
			}
		}
		startgood = numgood;
		if (qh.SPLITthresholds != 0)
		{
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.good != 0)
				{
					if (qh_inthresholds(facet.normal, ref angle) == 0)
					{
						facet.good = False;
						numgood--;
						if (angle < bestangle)
						{
							bestangle = angle;
							bestfacet = facet;
						}
					}
				}
			}
			if (numgood == 0 && bestfacet != null)
			{
				bestfacet.good = True;
				numgood++;
				return;
			}
		}
		qh.num_good = numgood;
	}

	public static void qh_furthestnext( )
	{
		facetT? facet, bestfacet = null;
		realT dist, bestdist = -REALmax;

		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.outsideset != null)
			{
				dist = facet.furthestdist;
				if (dist > bestdist)
				{
					bestfacet = facet;
					bestdist = dist;
				}
			}
		}
		if (bestfacet != null)
		{
			qh_removefacet(bestfacet);
			qh_prependfacet(bestfacet, ref qh.facet_next);
		}
	}

	public static void qh_furthestout(facetT? facet)
	{
		pointT* point, bestpoint = null;
		int pointp;
		realT dist = 0, bestdist = -REALmax;

		point = null; if (facet.outsideset != null) for (pointp = 0; (point = qh_elempoint(facet.outsideset.e[pointp++].p)) != null;)
		{
			qh_distplane(point, facet, ref dist);
			zinc_(Zcomputefurthest);
			if (dist > bestdist)
			{
				bestpoint = point;
				bestdist = dist;
			}
		}
		if (bestpoint != null)
		{
			qh_setdel(facet.outsideset, qh_pointelem(bestpoint));
			qh_setappend(ref facet.outsideset, qh_pointelem(bestpoint));
			facet.furthestdist = bestdist;
		}
		facet.notfurthest = False;
	}


	public static void qh_infiniteloop(facetT? facet)
	{

		ivp_message("qhull internal error (qh_infiniteloop): potential infinite loop detected\n");
		qh_errexit(qh_ERRqhull, facet, null);
	}

	public static void qh_initbuild()
	{
		setT? maxpoints, vertices;
		facetT? facet;
		int i, numpart = 0;
		realT dist = 0;
		boolT isoutside = False;

		qh.furthest_id = -1;
		qh.lastreport = 0;
		qh.facet_id = qh.vertex_id = qh.ridge_id = 0;
		qh.visit_id = qh.vertex_visit = 0;
		qh.maxoutdone = False;

		if (qh.GOODpoint > 0)
			qh.GOODpointp = qh_point(qh.GOODpoint - 1);
		else if (qh.GOODpoint < 0)
			qh.GOODpointp = qh_point(-qh.GOODpoint - 1);
		if (qh.GOODvertex > 0)
			qh.GOODvertexp = qh_point(qh.GOODvertex - 1);
		else if (qh.GOODvertex < 0)
			qh.GOODvertexp = qh_point(-qh.GOODvertex - 1);
		if ((qh.GOODpoint != 0
			 && (qh.GOODpointp < qh.first_point
			 || qh.GOODpointp > qh_point(qh.num_points - 1)))
			|| (qh.GOODvertex != 0
			&& (qh.GOODvertexp < qh.first_point
				|| qh.GOODvertexp > qh_point(qh.num_points - 1))))
		{
			ivp_message($"qhull input error: either QGn or QVn point is > p{qh.num_points - 1}\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		maxpoints = qh_maxmin(qh.first_point, qh.num_points, qh.hull_dim);
		if (qh.SCALElast != 0)
			qh_scalelast(qh.first_point, qh.num_points, qh.hull_dim,
					   qh.MINlastcoord, qh.MAXlastcoord, qh.MAXwidth);
		qh_detroundoff();
		if (qh.DELAUNAY != 0 && qh.upper_threshold[qh.hull_dim - 1] > REALmax / 2
						&& qh.lower_threshold[qh.hull_dim - 1] < -REALmax / 2)
		{
			for (i = (int)qh_PRINTEND; i-- != 0;)
			{
				if (qh.PRINTout[i] == qh_PRINTgeom && qh.DROPdim < 0
				&& qh.GOODthreshold == 0 && qh.SPLITthresholds == 0)
					break;
			}
			if (i < 0)
			{
				if (qh.UPPERdelaunay != 0)
				{
					qh.lower_threshold[qh.hull_dim - 1] = qh.ANGLEround * qh_ZEROdelaunay;
					qh.GOODthreshold = True;
				}
				else
				{
					qh.upper_threshold[qh.hull_dim - 1] = -qh.ANGLEround * qh_ZEROdelaunay;
					if (qh.GOODthreshold == 0)
						qh.SPLITthresholds = True;
				}
			}
		}
		vertices = qh_initialvertices(qh.hull_dim, maxpoints, qh.first_point, qh.num_points);
		qh_initialhull(vertices);
		qh_partitionall(vertices, qh.first_point, qh.num_points);
		if (qh.PRINToptions1st != 0 || qh.TRACElevel != 0 || qh.IStracing != 0)
		{
			if (qh.TRACElevel != 0 || qh.IStracing != 0)
				ivp_message($"\nTrace level {(qh.IStracing != 0 ? qh.IStracing : qh.TRACElevel)} for {qh.rbox_command} | {qh.qhull_command}\n");
			ivp_message($"Options selected for qhull {qh_version}:\n{qh.qhull_options}\n");
		}
		qh_resetlists(False );
		qh.facet_next = qh.facet_list;
		qh_furthestnext( );
		if (qh.PREmerge != 0)
		{
			qh.cos_max = qh.premerge_cos;
			qh.centrum_radius = qh.premerge_centrum;
		}
		if (qh.ONLYgood != 0)
		{
			if (qh.GOODvertex > 0 && qh.MERGING != 0)
			{
				ivp_message("qhull input error: 'Qg QVn' (only good vertex) does not work with merging.\nUse 'QJ' to joggle the input or 'Q0' to turn off merging.\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			if (!(qh.GOODthreshold != 0 || qh.GOODpoint != 0
				 || (qh.MERGEexact == 0 && qh.PREmerge == 0 && qh.GOODvertexp != null)))
			{
				ivp_message("qhull input error: 'Qg' (ONLYgood) needs a good threshold ('Pd0D0'), a\ngood point (QGn or QG-n), or a good vertex with 'QJ' or 'Q0' (QVn).\n");
				qh_errexit(qh_ERRinput, null, null);
			}
			if (qh.GOODvertex > 0 && qh.MERGING == 0
			&& qh_isvertex(qh.GOODvertexp, vertices) == null)
			{
				facet = qh_findbestnew(qh.GOODvertexp, qh.facet_list,
								  ref dist, ref isoutside, ref numpart);
				zadd_(Zdistgood, numpart);
				if (isoutside == 0)
				{
					ivp_message($"qhull input error: point for QV{qh_pointid(qh.GOODvertexp)} is inside initial simplex.  It can not be made a vertex.\n");
					qh_errexit(qh_ERRinput, null, null);
				}
				if (qh_addpoint(qh.GOODvertexp, facet, False) == 0)
				{
					qh_settempfree(ref vertices);
					qh_settempfree(ref maxpoints);
					return;
				}
			}
			qh_findgood(qh.facet_list, 0);
		}
		qh_settempfree(ref vertices);
		qh_settempfree(ref maxpoints);
	}

	public static void qh_initialhull(setT? vertices)
	{
		facetT? facet, firstfacet, neighbor;
		int neighborp;
		realT dist = 0, angle, minangle = REALmax;
		int k;

		qh_createsimplex(vertices);
		qh_resetlists(False);
		qh.facet_next = qh.facet_list;
		qh.interior_point = qh_getcenter(vertices);
		firstfacet = qh.facet_list;
		qh_setfacetplane(firstfacet);
		zinc_(Znumvisibility);
		qh_distplane(qh.interior_point, firstfacet, ref dist);
		if (dist > 0)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
				facet.toporient ^= True;
		}
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			qh_setfacetplane(facet);
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (qh_checkflipped(facet, ref Unsafe.NullRef<realT>(), qh_ALL) == 0)
			{
				facet.flipped = False;
				for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
				{
					facet.toporient ^= True;
					qh_orientoutside(facet);
				}
				break;
			}
		}
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (qh_checkflipped(facet, ref Unsafe.NullRef<realT>(), False ) == 0)
			{
				qh_precision("initial facet is coplanar with interior point");
				qh_errexit(qh_ERRsingular, facet, null);
			}
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				angle = qh_getangle(facet.normal, neighbor.normal);
				if ((minangle) > (angle)) (minangle) = (angle);
			}
		}
		if (minangle < qh_MAXnarrow)
		{
			realT diff = 1.0 + minangle;

			qh.NARROWhull = True;
			qh_option("_narrow-hull", null, diff);
			if (minangle < qh_WARNnarrow && qh.RERUN == 0 && qh.PRINTprecision != 0)
				ivp_message($"qhull precision warning: \nThe initial hull is narrow (the cosine of the minimum angle is {qh_printf_g(minangle, 0, 9)}).\nA coplanar point may lead to a wide facet.  Options 'Qs' (search for best\ninitial hull), 'QbB' (scale to unit box), or 'Qbb' (scale last coordinate)\nmay remove this warning.  Use 'Pp' to ignore this warning.\nSee 'Limitations' in qh-impre.htm.\n");
		}
		zzval_(Zprocessed) = qh.hull_dim + 1;
		qh_checkpolygon(qh.facet_list);
		qh_checkconvex(qh.facet_list, qh_DATAfault);
		if (qh.IStracing >= 1)
		{
			ivp_message("qh_initialhull: simplex constructed, interior point:");
			for (k = 0; k < qh.hull_dim; k++)
				ivp_message($" {qh_printf_g(qh.interior_point[k], 6, 4)}");
			ivp_message("\n");
		}
	}

	public static setT? qh_initialvertices(int dim, setT? maxpoints, pointT* points, int numpoints)
	{
		pointT* point;
		int pointp;
		setT? vertices, simplex, tested;
		realT randr;
		int index, point_i, point_n, k;
		boolT nearzero = False;

		vertices = qh_settemp(dim + 1);
		simplex = qh_settemp(dim + 1);
		if (qh.ALLpoints != 0)
			qh_maxsimplex(dim, null, points, numpoints, ref simplex);
		else if (qh.RANDOMoutside != 0)
		{
			while (qh_setsize(simplex) != dim + 1)
			{
				randr = qh_RANDOMint;
				randr = randr / (qh_RANDOMmax + 1);
				index = ToInt(floor(qh.num_points * randr));
				while (qh_setin(simplex, qh_pointelem(qh_point(index))) != 0)
				{
					index++;
					index = index < qh.num_points ? index : 0;
				}
				qh_setappend(ref simplex, qh_pointelem(qh_point(index)));
			}
		}
		else if (qh.hull_dim >= qh_INITIALmax)
		{
			tested = qh_settemp(dim + 1);
			qh_setappend(ref simplex, SETfirst_(maxpoints));
			qh_setappend(ref simplex, SETsecond_(maxpoints));
			qh_maxsimplex(fmin_(qh_INITIALsearch, dim), maxpoints, points, numpoints, ref simplex);
			k = qh_setsize(simplex);
			point = null; if (maxpoints != null) for (point_i = 0, point = qh_elempoint(maxpoints.e[0].p),
				point_n = qh_setsize(maxpoints); point_i < point_n; point = qh_elempoint(maxpoints.e[++point_i].p))
			{
				if ((point_i & 0x1) != 0)
				{
					if (qh_setin(simplex, qh_pointelem(point)) == 0 && qh_setin(tested, qh_pointelem(point)) == 0)
					{
						qh_detsimplex(point, simplex, k, ref nearzero);
						if (nearzero != 0)
							qh_setappend(ref tested, qh_pointelem(point));
						else
						{
							qh_setappend(ref simplex, qh_pointelem(point));
							if (++k == dim)
								break;
						}
					}
				}
			}
			while (k != dim && (point = qh_elempoint(qh_setdellast(maxpoints))) != null)
			{
				if (qh_setin(simplex, qh_pointelem(point)) == 0 && qh_setin(tested, qh_pointelem(point)) == 0)
				{
					qh_detsimplex(point, simplex, k, ref nearzero);
					if (nearzero != 0)
						qh_setappend(ref tested, qh_pointelem(point));
					else
					{
						qh_setappend(ref simplex, qh_pointelem(point));
						k++;
					}
				}
			}
			index = 0;
			while (k != dim && (point = qh_point(index++)) != null)
			{
				if (qh_setin(simplex, qh_pointelem(point)) == 0 && qh_setin(tested, qh_pointelem(point)) == 0)
				{
					qh_detsimplex(point, simplex, k, ref nearzero);
					if (nearzero == 0)
					{
						qh_setappend(ref simplex, qh_pointelem(point));
						k++;
					}
				}
			}
			qh_settempfree(ref tested);
			qh_maxsimplex(dim, maxpoints, points, numpoints, ref simplex);
		}
		else
			qh_maxsimplex(dim, maxpoints, points, numpoints, ref simplex);
		point = null; if (simplex != null) for (pointp = 0; (point = qh_elempoint(simplex.e[pointp++].p)) != null;)
			qh_setaddnth(ref vertices, 0, qh_newvertex(point));
		qh_settempfree(ref simplex);
		return vertices;
	}


	public static vertexT? qh_isvertex(pointT* point, setT? vertices)
	{
		vertexT? vertex;
		int vertexp;

		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if (vertex.point == point)
				return vertex;
		}
		return null;
	}

	public static vertexT? qh_makenewfacets(pointT* point )
	{
		facetT? visible, newfacet = null, newfacet2 = null, neighbor;
		int neighborp;
		vertexT? apex;
		int numnew = 0;

		qh.newfacet_list = qh.facet_tail;
		qh.newvertex_list = qh.vertex_tail;
		apex = qh_newvertex(point);
		qh_appendvertex(apex);
		qh.visit_id++;
		if (qh.ONLYgood == 0)
			qh.NEWfacets = True;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			neighbor = null; if (visible.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)visible.neighbors.e[neighborp++].p) != null;)
				neighbor.seen = False;
			if (visible.ridges != null)
			{
				visible.visitid = qh.visit_id;
				newfacet2 = qh_makenew_nonsimplicial(visible, apex, ref numnew);
			}
			if (visible.simplicial != 0)
				newfacet = qh_makenew_simplicial(visible, apex, ref numnew);
			if (qh.ONLYgood == 0)
			{
				if (newfacet2 != null)
					newfacet = newfacet2;
				if (newfacet != null)
					visible.f.replace = newfacet;
				else
					zinc_(Zinsidevisible);
				visible.neighbors.e[0].p = null;
			}
		}
		return apex;
	}

	public static void qh_matchduplicates(facetT? atfacet, int atskip, int hashsize, ref int hashcount)
	{
		boolT same = False, ismatch;
		int hash, scan;
		facetT? facet, newfacet, maxmatch = null, maxmatch2 = null, nextfacet;
		int skip = 0, newskip, nextskip = 0, maxskip = 0, maxskip2 = 0, makematch;
		realT maxdist = -REALmax, mindist, dist2, low = 0, high = 0;

		hash = (int)qh_gethash(hashsize, atfacet.vertices, qh.hull_dim, 1,
						   SETelem_(atfacet.vertices, atskip));
		for (makematch = 0; makematch < 2; makematch++)
		{
			qh.visit_id++;
			for (newfacet = atfacet, newskip = atskip; newfacet != null; newfacet = nextfacet, newskip = nextskip)
			{
				zinc_(Zhashlookup);
				nextfacet = null;
				newfacet.visitid = qh.visit_id;
				for (scan = hash; (facet = (facetT?)qh.hash_table.e[scan].p) != null;
					 scan = (++scan >= hashsize ? 0 : scan))
				{
					if (facet.dupridge == 0 || facet.visitid == qh.visit_id)
						continue;
					zinc_(Zhashtests);
					if (qh_matchvertices(1, newfacet.vertices, newskip, facet.vertices, ref skip, ref same) != 0)
					{
						ismatch = (boolT)ivp_int(same == (newfacet.toporient ^ facet.toporient));
						if ((facetT?)facet.neighbors.e[skip].p != qh_DUPLICATEridge)
						{
							if (makematch == 0)
							{
								ivp_message($"qhull internal error (qh_matchduplicates): missing dupridge at f{facet.id} skip {skip} for new f{newfacet.id} skip {newskip} hash {hash}\n");
								qh_errexit2(qh_ERRqhull, facet, newfacet);
							}
						}
						else if (ismatch != 0 && makematch != 0)
						{
							if ((facetT?)newfacet.neighbors.e[newskip].p == qh_DUPLICATEridge)
							{
								facet.neighbors.e[skip].p = newfacet;
								newfacet.neighbors.e[newskip].p = qh_MERGEridge;
								hashcount -= 2;
							}
						}
						else if (ismatch != 0)
						{
							mindist = qh_getdistance(facet, newfacet, ref low, ref high);
							dist2 = qh_getdistance(newfacet, facet, ref low, ref high);
							if ((mindist) > (dist2)) (mindist) = (dist2);
							if (mindist > maxdist)
							{
								maxdist = mindist;
								maxmatch = facet;
								maxskip = skip;
								maxmatch2 = newfacet;
								maxskip2 = newskip;
							}
						}
						else
						{
							nextfacet = facet;
							nextskip = skip;
						}
					}
					if (makematch != 0 && facet == null
					&& (facetT?)facet.neighbors.e[skip].p == qh_DUPLICATEridge)
					{
						ivp_message($"qhull internal error (qh_matchduplicates): no MERGEridge match for duplicate f{newfacet.id} skip {newskip} at hash {hash}\n");
						qh_errexit(qh_ERRqhull, newfacet, null);
					}
				}
			}
			if (makematch == 0)
			{
				if (maxmatch == null)
				{
					ivp_message($"qhull internal error (qh_matchduplicates): no maximum match at duplicate f{atfacet.id} skip {atskip} at hash {hash}\n");
					qh_errexit(qh_ERRqhull, atfacet, null);
				}
				maxmatch.neighbors.e[maxskip].p = maxmatch2;
				maxmatch2.neighbors.e[maxskip2].p = maxmatch;
				hashcount -= 2;
				zzinc_(Zmultiridge);
				qh_precision("ridge with multiple neighbors");
			}
		}
	}

	public static void qh_nearcoplanar( )
	{
		facetT? facet;
		pointT* point;
		int pointp;
		int numpart;
		realT dist = 0, innerplane = 0;

		if (qh.KEEPcoplanar == 0 && qh.KEEPinside == 0)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.coplanarset != null)
					qh_setfree(ref facet.coplanarset);
			}
		}
		else if (qh.KEEPcoplanar == 0 || qh.KEEPinside == 0)
		{
			qh_outerinner(null, ref Unsafe.NullRef<realT>(), ref innerplane);
			if (qh.JOGGLEmax < REALmax / 2)
				innerplane -= qh.JOGGLEmax * sqrt((double)qh.hull_dim);
			numpart = 0;
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.coplanarset != null)
				{
					point = null; if (facet.coplanarset != null) for (pointp = 0; (point = qh_elempoint(facet.coplanarset.e[pointp++].p)) != null;)
					{
						numpart++;
						qh_distplane(point, facet, ref dist);
						if (dist < innerplane)
						{
							if (qh.KEEPinside == 0)
								facet.coplanarset.e[pointp - 1].p = null;
						}
						else if (qh.KEEPcoplanar == 0)
							facet.coplanarset.e[pointp - 1].p = null;
					}
					qh_setcompact(facet.coplanarset);
				}
			}
			zadd_(Zcheckpart, numpart);
		}
	}

	public static int qh_newhashtable(int newsize)
	{
		int size;

		size = ((newsize + 1) * qh_HASHfactor) | 0x1;
		while (true)
		{
			if ((size % 3) != 0 && (size % 5) != 0)
				break;
			size += 2;
		}
		qh.hash_table = qh_setnew(size);
		qh_setzero(qh.hash_table, 0, size);
		return size;
	}

	public static vertexT? qh_newvertex(pointT* point)
	{
		vertexT? vertex;

		zinc_(Ztotvertices);
		vertex = new vertexT();
		if (qh.vertex_id == 0xFFFFFF)
		{
			ivp_message($"qhull input error: more than {0xFFFFFF} vertices.  Id field overflows and two vertices\nmay have the same identifier.  Vertices not sorted correctly.\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.vertex_id == qh.tracevertex_id)
			qh.tracevertex = vertex;
		vertex.id = qh.vertex_id++;
		vertex.point = point;
		return (vertex);
	}

	public static ridgeT? qh_nextridge3d(ridgeT? atridge, facetT? facet, ref vertexT? vertexp)
	{
		vertexT? atvertex, vertex, othervertex;
		ridgeT? ridge;
		int ridgep;

		if ((ivp_int(atridge.top == facet) ^ qh_ORIENTclock) != 0)
			atvertex = (vertexT?)SETsecond_(atridge.vertices);
		else
			atvertex = (vertexT?)SETfirst_(atridge.vertices);
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			if (ridge == atridge)
				continue;
			if ((ivp_int(ridge.top == facet) ^ qh_ORIENTclock) != 0)
			{
				othervertex = (vertexT?)SETsecond_(ridge.vertices);
				vertex = (vertexT?)SETfirst_(ridge.vertices);
			}
			else
			{
				vertex = (vertexT?)SETsecond_(ridge.vertices);
				othervertex = (vertexT?)SETfirst_(ridge.vertices);
			}
			if (vertex == atvertex)
			{
				if (!Unsafe.IsNullRef(ref vertexp))
					vertexp = othervertex;
				return ridge;
			}
		}
		return null;
	}

	public static void qh_outcoplanar( )
	{
		pointT* point;
		int pointp;
		facetT? facet;
		realT dist = 0;

		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			point = null; if (facet.outsideset != null) for (pointp = 0; (point = qh_elempoint(facet.outsideset.e[pointp++].p)) != null;)
			{
				qh.num_outside--;
				if (qh.KEEPcoplanar != 0 || qh.KEEPnearinside != 0)
				{
					qh_distplane(point, facet, ref dist);
					zinc_(Zpartition);
					qh_partitioncoplanar(point, facet, ref dist);
				}
			}
			qh_setfree(ref facet.outsideset);
		}
	}

	public static void qh_point_add(setT? set, pointT* point, object? elem)
	{
		int id, size;

		size = SETreturnsize_(set);
		if ((id = qh_pointid(point)) < 0)
			ivp_message($"qhull internal warning (point_add): unknown point {(nint)point:X8} id {id}\n");
		else if (id >= size)
		{
			ivp_message($"qhull internal errror (point_add): point p{id} is out of bounds ({size})\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		else
			set.e[id].p = elem;
	}

	public static void qh_prependfacet(facetT? facet, ref facetT? facetlist)
	{
		facetT? prevfacet, list = facetlist;


		prevfacet = list.previous;
		facet.previous = prevfacet;
		if (prevfacet != null)
			prevfacet.next = facet;
		list.previous = facet;
		facet.next = facetlist;
		if (qh.facet_list == list)
			qh.facet_list = facet;
		if (qh.facet_next == list)
			qh.facet_next = facet;
		facetlist = facet;
		qh.num_facets++;
	}

	public static void qh_resetlists(boolT stats )
	{
		vertexT? vertex;
		facetT? newfacet, visible;
		int totnew = 0, totver = 0;

		if (stats != 0)
		{
			for (vertex = qh.newvertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				totver++;
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
				totnew++;
			zadd_(Zvisvertextot, totver);
			zmax_(Zvisvertexmax, totver);
			zadd_(Znewfacettot, totnew);
			zmax_(Znewfacetmax, totnew);
		}
		for (vertex = qh.newvertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
			vertex.newlist = False;
		qh.newvertex_list = null;
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			newfacet.newfacet = False;
		qh.newfacet_list = null;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			visible.f.replace = null;
			visible.visible = False;
		}
		qh.visible_list = null;
		qh.num_visible = 0;
		qh.NEWfacets = False;
	}

	public static void qh_vertexintersect(ref setT? vertexsetA, setT? vertexsetB)
	{
		setT? intersection;

		intersection = qh_vertexintersect_new(vertexsetA, vertexsetB);
		qh_settempfree(ref vertexsetA);
		vertexsetA = intersection;
		qh_settemppush(intersection);
	}

	public static setT? qh_vertexintersect_new(setT? vertexsetA, setT? vertexsetB)
	{
		setT? intersection = qh_setnew(qh.hull_dim - 1);
		int vertexA = 0;
		int vertexB = 0;

		while (vertexsetA.e[vertexA].p != null && vertexsetB.e[vertexB].p != null)
		{
			if (vertexsetA.e[vertexA].p == vertexsetB.e[vertexB].p)
			{
				qh_setappend(ref intersection, vertexsetA.e[vertexA].p);
				vertexA++; vertexB++;
			}
			else
			{
				if (((vertexT)vertexsetA.e[vertexA].p!).id > ((vertexT)vertexsetB.e[vertexB].p!).id)
					vertexA++;
				else
					vertexB++;
			}
		}
		return intersection;
	}

	public static void qh_vertexneighbors( )
	{
		facetT? facet;
		vertexT? vertex;
		int vertexp;

		if (qh.VERTEXneighbors != 0)
			return;
		qh.vertex_visit++;
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.visible != 0)
				continue;
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
				{
					vertex.visitid = qh.vertex_visit;
					vertex.neighbors = qh_setnew(qh.hull_dim);
				}
				qh_setappend(ref vertex.neighbors, facet);
			}
		}
		qh.VERTEXneighbors = True;
	}
}

public static unsafe partial class qhull
{

	public static vertexT? qh_nearvertex(facetT? facet, pointT* point, ref realT bestdistp)
	{
		realT bestdist = REALmax, dist;
		vertexT? bestvertex = null, vertex;
		int vertexp;
		int dim = qh.hull_dim;

		if (qh.DELAUNAY != 0)
			dim--;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			dist = qh_pointdist(vertex.point, point, -dim);
			if (dist < bestdist)
			{
				bestdist = dist;
				bestvertex = vertex;
			}
		}
		bestdistp = sqrt(bestdist);
		return bestvertex;
	}

	public static pointT* qh_point(int id)
	{

		if (id < 0)
			return null;
		if (id < qh.num_points)
			return qh.first_point + id * qh.hull_dim;
		id -= qh.num_points;
		if (id < qh_setsize(qh.other_points))
			return qh_elempoint(SETelem_(qh.other_points, id));
		return null;
	}

	public static setT? qh_pointfacet( )
	{
		int numpoints = qh.num_points + qh_setsize(qh.other_points);
		setT? facets;
		facetT? facet;
		vertexT? vertex;
		int vertexp;
		pointT* point;
		int pointp;

		facets = qh_settemp(numpoints);
		qh_setzero(facets, 0, numpoints);
		qh.vertex_visit++;
		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
				{
					vertex.visitid = qh.vertex_visit;
					qh_point_add(facets, vertex.point, facet);
				}
			}
			point = null; if (facet.coplanarset != null) for (pointp = 0; (point = qh_elempoint(facet.coplanarset.e[pointp++].p)) != null;)
				qh_point_add(facets, point, facet);
			point = null; if (facet.outsideset != null) for (pointp = 0; (point = qh_elempoint(facet.outsideset.e[pointp++].p)) != null;)
				qh_point_add(facets, point, facet);
		}
		return facets;
	}

	public static setT? qh_pointvertex( )
	{
		int numpoints = qh.num_points + qh_setsize(qh.other_points);
		setT? vertices;
		vertexT? vertex;

		vertices = qh_settemp(numpoints);
		qh_setzero(vertices, 0, numpoints);
		for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
			qh_point_add(vertices, vertex.point, vertex);
		return vertices;
	}
}
