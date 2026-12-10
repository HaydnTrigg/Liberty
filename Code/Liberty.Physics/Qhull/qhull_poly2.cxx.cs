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
		facetT? facet, bestfacet, neighbor;
		int neighborp;
		realT dist = 0, maxoutside, minvertex;
		pointT* point;
		int facet_i, facet_n;
		setT? facets, vertices;
		vertexT? vertex;

		maxoutside = minvertex = 0;
		if (qh.VERTEXneighbors != 0)
		{
			vertices = qh_pointvertex( );
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
			{
				neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
				{
					qh_distplane(vertex.point, neighbor, ref dist);
					if (minvertex > dist) minvertex = dist;
				}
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
				if (point == null)
					continue;
				bestfacet = qh_findbest(point, facet, qh_ALL, False, False ,
					ref dist, ref Unsafe.NullRef<boolT>());
				if (bestfacet != null && dist > maxoutside)
				{
					maxoutside = dist;
				}
			}
		}
		qh_settempfree(ref facets);
		qh.max_outside = maxoutside;
		qh_nearcoplanar( );
		qh.maxoutdone = True;
	}

	public static void qh_checkconvex(facetT? facetlist, int fault)
	{
		facetT? facet, neighbor;
		int neighborp;
		vertexT? vertex;
		realT dist = 0;
		pointT* centrum;
		boolT waserror = False, tempcentrum = False, allsimplicial;
		int neighbor_i;

		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.flipped != 0)
			{
				ivp_message($"qhull precision error: f{facet.id} is flipped (interior point is outside)\n");
				waserror = True;
				continue;
			}
			if ((facet.simplicial == 0))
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
							qh_errexit(qh_ERRsingular);
						}
						if (dist > qh.DISTround)
						{
							waserror = True;
						}
						else {
							if (dist > 0)
							{
								waserror = True;
							}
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
					if (facet.simplicial != 0 && neighbor.simplicial != 0)
						continue;
					qh_distplane(centrum, neighbor, ref dist);
					if (dist > qh.DISTround)
					{
						waserror = True;
					}
					else if (dist >= 0.0)
					{
						waserror = True;
					}
				}
				if (tempcentrum != 0)
					qh_memfree(centrum, qh.normal_size);
			}
		}
		if (waserror != 0)
			qh_errexit2(qh_ERRprec);
	}


	public static void qh_checkfacet(facetT? facet, boolT newmerge, ref boolT waserrorp)
	{
		facetT? neighbor;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		vertexT? vertex;
		int vertexp;
		uint previousid = int.MaxValue;
		int numneighbors, numvertices, numridges = 0, numRvertices = 0;
		boolT waserror = False;
		int skipA, skipB;
		setT? intersection;

		if (facet.visible != 0)
		{
			ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} is on the visible_list\n");
			qh_errexit(qh_ERRqhull);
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
			if (numvertices + numneighbors != 2 * qh_DIM
			&& facet.degenerate == 0 && facet.redundant == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for simplicial facet f{facet.id}, #vertices {numvertices} + #neighbors {numneighbors} != 2*qh hull_dim\n");
				waserror = True;
			}
		}
		else
		{
			if (newmerge == 0
			&& (numvertices < qh_DIM || numneighbors < qh_DIM)
			&& facet.degenerate == 0 && facet.redundant == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for facet f{facet.id}, #vertices {numvertices} or #neighbors {numneighbors} < qh hull_dim\n");
				waserror = True;
			}
			if (numridges < numneighbors
			|| (numvertices != numridges && qh.NEWfacets == 0))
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
				qh_errexit(qh_ERRqhull);
			}
			neighbor.seen = True;
		}
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (qh_setin(neighbor.neighbors, facet) == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} has neighbor f{neighbor.id}, but f{neighbor.id} does not have neighbor f{facet.id}\n");
				waserror = True;
			}
			if (neighbor.seen == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): facet f{facet.id} has a duplicate neighbor f{neighbor.id}\n");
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
				waserror = True;
			}
			ridge.seen = True;
			numRvertices = qh_setsize(ridge.vertices);
			if (numRvertices != qh_DIM - 1)
			{
				ivp_message($"qhull internal error (qh_checkfacet): ridge between f{ridge.top.id} and f{ridge.bottom.id} has {numRvertices} vertices\n");
				waserror = True;
			}
			neighbor = otherfacet_(ridge, facet);
			neighbor.seen = True;
			if (qh_setin(facet.neighbors, neighbor) == 0)
			{
				ivp_message($"qhull internal error (qh_checkfacet): for facet f{facet.id}, neighbor f{neighbor.id} of ridge r{ridge.id} not in facet\n");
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
					waserror = True;
				}
				intersection = qh_vertexintersect_new(facet.vertices, neighbor.vertices);
				qh_settemppush(intersection);
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					vertex.seen = False;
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
							qh_errexit(qh_ERRqhull);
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

	public static void qh_checkpolygon(facetT? facetlist)
	{
		facetT? facet;
		vertexT? vertex, vertexlist;
		int vertexp;
		int numfacets = 0, numvertices = 0, numridges = 0;
		int totvneighbors = 0, totvertices = 0;
		boolT waserror = False, nextseen = False, visibleseen = False;

		if (facetlist != qh.facet_list)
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
					else if (qh_setsize(facet.outsideset) != 0)
					{
						ivp_message($"qhull internal error (qh_checkpolygon): f{facet.id} has outside set before qh facet_next\n");
						qh_errexit(qh_ERRqhull);
					}
				}
				numfacets++;
				qh_checkfacet(facet, False, ref waserror);
			}
		}
		if (qh.visible_list != null && visibleseen == 0 && facetlist == qh.facet_list)
		{
			ivp_message($"qhull internal error (qh_checkpolygon): visible list f{qh.visible_list.id} no longer on facet list\n");
			qh_errexit(qh_ERRqhull);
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
				numridges += qh_DIM;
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
			if (numvertices + numfacets - numridges / 2 != 2)
			{
				ivp_message($"qhull internal error (qh_checkpolygon): #vertices {numvertices} + #facets {numfacets} - #edges {numridges / 2} != 2\n");
				waserror = True;
			}
		}
		if (waserror != 0)
			qh_errexit(qh_ERRqhull);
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
		setT? newfacets = qh_settemp(qh_DIM + 1);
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
			qh_settruncate(newfacet.neighbors, qh_DIM);
		}
		qh_settempfree(ref newfacets);
	}

	public static void qh_delridge(ridgeT? ridge)
	{
		qh_setdel(ridge.top.ridges, ridge);
		qh_setdel(ridge.bottom.ridges, ridge);
		qh_setfree(ref ridge.vertices);
	}


	public static void qh_delvertex(vertexT? vertex)
	{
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
				qh_errexit(qh_ERRqhull);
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
				qh_errexit(qh_ERRqhull);
			}
		}
		return vertices;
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


	public static void qh_infiniteloop()
	{

		ivp_message("qhull internal error (qh_infiniteloop): potential infinite loop detected\n");
		qh_errexit(qh_ERRqhull);
	}

	public static void qh_initbuild()
	{
		setT? maxpoints, vertices;

		qh.facet_id = qh.vertex_id = qh.ridge_id = 0;
		qh.visit_id = qh.vertex_visit = 0;
		qh.maxoutdone = False;

		maxpoints = qh_maxmin(qh.first_point, qh.num_points, qh_DIM);
		qh_detroundoff();
		vertices = qh_initialvertices(qh_DIM, qh.first_point, qh.num_points);
		qh_initialhull(vertices);
		qh_partitionall(vertices, qh.first_point, qh.num_points);
		qh_resetlists();
		qh.facet_next = qh.facet_list;
		qh_furthestnext( );
		qh.cos_max = REALmax;
		qh.centrum_radius = qh.premerge_centrum;
		qh_settempfree(ref vertices);
		qh_settempfree(ref maxpoints);
	}

	public static void qh_initialhull(setT? vertices)
	{
		facetT? facet, firstfacet, neighbor;
		int neighborp;
		realT dist = 0, angle, minangle = REALmax;

		qh_createsimplex(vertices);
		qh_resetlists();
		qh.facet_next = qh.facet_list;
		qh.interior_point = qh_getcenter(vertices);
		firstfacet = qh.facet_list;
		qh_setfacetplane(firstfacet);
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
				qh_errexit(qh_ERRsingular);
			}
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				angle = qh_getangle(facet.normal, neighbor.normal);
				if (minangle > angle) minangle = angle;
			}
		}
		if (minangle < qh_MAXnarrow)
		{
			qh.NARROWhull = True;
		}
		qh_checkpolygon(qh.facet_list);
		qh_checkconvex(qh.facet_list, qh_DATAfault);
	}

	public static setT? qh_initialvertices(int dim, pointT* points, int numpoints)
	{
		pointT* point;
		int pointp;
		setT? vertices, simplex;

		vertices = qh_settemp(dim + 1);
		simplex = qh_settemp(dim + 1);
		qh_maxsimplex(dim, null, points, numpoints, ref simplex);
		point = null; if (simplex != null) for (pointp = 0; (point = qh_elempoint(simplex.e[pointp++].p)) != null;)
			qh_setaddnth(ref vertices, 0, qh_newvertex(point));
		qh_settempfree(ref simplex);
		return vertices;
	}

	public static vertexT? qh_makenewfacets(pointT* point )
	{
		facetT? visible, newfacet = null, newfacet2 = null, neighbor;
		int neighborp;
		vertexT? apex;

		qh.newfacet_list = qh.facet_tail;
		qh.newvertex_list = qh.vertex_tail;
		apex = qh_newvertex(point);
		qh_appendvertex(apex);
		qh.visit_id++;
		qh.NEWfacets = True;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			neighbor = null; if (visible.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)visible.neighbors.e[neighborp++].p) != null;)
				neighbor.seen = False;
			if (visible.ridges != null)
			{
				visible.visitid = qh.visit_id;
				newfacet2 = qh_makenew_nonsimplicial(visible, apex);
			}
			if (visible.simplicial != 0)
				newfacet = qh_makenew_simplicial(visible, apex);
			if (newfacet2 != null)
				newfacet = newfacet2;
			if (newfacet != null)
				visible.f.replace = newfacet;
			visible.neighbors.e[0].p = null;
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

		hash = (int)qh_gethash(hashsize, atfacet.vertices, qh_DIM, 1,
						   SETelem_(atfacet.vertices, atskip));
		for (makematch = 0; makematch < 2; makematch++)
		{
			qh.visit_id++;
			for (newfacet = atfacet, newskip = atskip; newfacet != null; newfacet = nextfacet, newskip = nextskip)
			{
				nextfacet = null;
				newfacet.visitid = qh.visit_id;
				for (scan = hash; (facet = (facetT?)qh.hash_table.e[scan].p) != null;
					 scan = (++scan >= hashsize ? 0 : scan))
				{
					if (facet.dupridge == 0 || facet.visitid == qh.visit_id)
						continue;
					if (qh_matchvertices(1, newfacet.vertices, newskip, facet.vertices, ref skip, ref same) != 0)
					{
						ismatch = (boolT)ivp_int(same == (newfacet.toporient ^ facet.toporient));
						if ((facetT?)facet.neighbors.e[skip].p != qh_DUPLICATEridge)
						{
							if (makematch == 0)
							{
								ivp_message($"qhull internal error (qh_matchduplicates): missing dupridge at f{facet.id} skip {skip} for new f{newfacet.id} skip {newskip} hash {hash}\n");
								qh_errexit2(qh_ERRqhull);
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
							if (mindist > dist2) mindist = dist2;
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
						qh_errexit(qh_ERRqhull);
					}
				}
			}
			if (makematch == 0)
			{
				if (maxmatch == null)
				{
					ivp_message($"qhull internal error (qh_matchduplicates): no maximum match at duplicate f{atfacet.id} skip {atskip} at hash {hash}\n");
					qh_errexit(qh_ERRqhull);
				}
				maxmatch.neighbors.e[maxskip].p = maxmatch2;
				maxmatch2.neighbors.e[maxskip2].p = maxmatch;
				hashcount -= 2;
			}
		}
	}

	public static void qh_nearcoplanar( )
	{
		facetT? facet;

		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.coplanarset != null)
				qh_setfree(ref facet.coplanarset);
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

		vertex = new vertexT();
		if (qh.vertex_id == 0xFFFFFF)
		{
			ivp_message($"qhull input error: more than {0xFFFFFF} vertices.  Id field overflows and two vertices\nmay have the same identifier.  Vertices not sorted correctly.\n");
			qh_errexit(qh_ERRinput);
		}
		vertex.id = qh.vertex_id++;
		vertex.point = point;
		return vertex;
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
				qh_distplane(point, facet, ref dist);
				qh_partitioncoplanar(point, facet, ref dist);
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
			qh_errexit(qh_ERRqhull);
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

	public static void qh_resetlists( )
	{
		vertexT? vertex;
		facetT? newfacet, visible;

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

	public static setT? qh_vertexintersect_new(setT? vertexsetA, setT? vertexsetB)
	{
		setT? intersection = qh_setnew(qh_DIM - 1);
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
					vertex.neighbors = qh_setnew(qh_DIM);
				}
				qh_setappend(ref vertex.neighbors, facet);
			}
		}
		qh.VERTEXneighbors = True;
	}
}

public static unsafe partial class qhull
{

	public static pointT* qh_point(int id)
	{

		if (id < 0)
			return null;
		if (id < qh.num_points)
			return qh.first_point + id * qh_DIM;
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
