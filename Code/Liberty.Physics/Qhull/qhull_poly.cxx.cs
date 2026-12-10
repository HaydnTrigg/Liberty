using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static unsafe partial class qhull_poly
{

	public static void qh_appendfacet(facetT? facet)
	{
		facetT? tail = qh.facet_tail;

		if (tail == qh.newfacet_list)
			qh.newfacet_list = facet;
		if (tail == qh.facet_next)
			qh.facet_next = facet;
		facet.previous = tail.previous;
		facet.next = tail;
		if (tail.previous != null)
			tail.previous.next = facet;
		else
			qh.facet_list = facet;
		tail.previous = facet;
		qh.num_facets++;
	}


	public static void qh_appendvertex(vertexT? vertex)
	{
		vertexT? tail = qh.vertex_tail;

		if (tail == qh.newvertex_list)
			qh.newvertex_list = vertex;
		vertex.newlist = True;
		vertex.previous = tail.previous;
		vertex.next = tail;
		if (tail.previous != null)
			tail.previous.next = vertex;
		else
			qh.vertex_list = vertex;
		tail.previous = vertex;
		qh.num_vertices++;
	}


	public static void qh_attachnewfacets()
	{
		facetT? newfacet = null, neighbor, horizon, visible;
		int neighborp;
		ridgeT? ridge;
		int ridgep;

		qh.NEWfacets = True;
		qh.visit_id++;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			visible.visitid = qh.visit_id;
			if (visible.ridges != null)
			{
				ridge = null; if (visible.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)visible.ridges.e[ridgep++].p) != null;)
				{
					neighbor = otherfacet_(ridge, visible);
					if (neighbor.visitid == qh.visit_id
						|| (neighbor.visible == 0 && neighbor.simplicial != 0))
					{
						if (neighbor.visible == 0)
							qh_setdel(neighbor.ridges, ridge);
						qh_setfree(ref (ridge.vertices));
					}
				}
				visible.ridges.e[0].p = null;
			}
			visible.neighbors.e[0].p = null;
		}
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			horizon = (facetT?)SETfirst_(newfacet.neighbors);
			if (horizon.simplicial != 0)
			{
				visible = null;
				neighbor = null; if (horizon.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)horizon.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor.visible != 0)
					{
						if (visible != null)
						{
							if (qh_setequal_skip(newfacet.vertices, 0, horizon.vertices,
										  (neighborp - 1)) != 0)
							{
								visible = neighbor;
								break;
							}
						}
						else
							visible = neighbor;
					}
				}
				if (visible != null)
				{
					visible.f.replace = newfacet;
					qh_setreplace(horizon.neighbors, visible, newfacet);
				}
				else
				{
					ivp_message($"qhull internal error (qh_attachnewfacets): couldn't find visible facet for horizon f{horizon.id} of newfacet f{newfacet.id}\n");
					qh_errexit2(qh_ERRqhull, horizon, newfacet);
				}
			}
			else
			{
				neighbor = null; if (horizon.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)horizon.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor.visible != 0)
					{
						neighbor.f.replace = newfacet;
						qh_setdelnth(horizon.neighbors,
							(neighborp - 1));
						neighborp--;
					}
				}
				qh_setappend(ref horizon.neighbors, newfacet);
				ridge = (ridgeT?)SETfirst_(newfacet.ridges);
				if (ridge.top == horizon)
					ridge.bottom = newfacet;
				else
					ridge.top = newfacet;
			}
		}
		if (qh.PRINTstatistics != 0)
		{
			for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
			{
				if (visible.f.replace == null)
					zinc_(Zinsidevisible);
			}
		}
	}

	public static boolT qh_checkflipped(facetT? facet, ref realT distp, boolT allerror)
	{
		realT dist = 0;

		if (facet.flipped != 0 && Unsafe.IsNullRef(ref distp))
			return False;
		zzinc_(Zdistcheck);
		qh_distplane(qh.interior_point, facet, ref dist);
		if (!Unsafe.IsNullRef(ref distp))
			distp = dist;
		if ((allerror != 0 && dist > -qh.DISTround) || (allerror == 0 && dist >= 0.0))
		{
			facet.flipped = True;
			zzinc_(Zflippedfacets);
			qh_precision("flipped facet");
			return False;
		}
		return True;
	}

	public static void qh_delfacet(facetT? facet)
	{
		if (facet == qh.tracefacet)
			qh.tracefacet = null;
		if (facet == qh.GOODclosest)
			qh.GOODclosest = null;
		qh_removefacet(facet);
		qh_memfree(facet.normal, qh.normal_size);
		if (qh.CENTERtype == qh_ASvoronoi)
		{
			qh_memfree(facet.center, qh.center_size);
		}
		else
		{
			qh_memfree(facet.center, qh.normal_size);
		}
		qh_setfree(ref (facet.neighbors));
		if (facet.ridges != null)
			qh_setfree(ref (facet.ridges));
		qh_setfree(ref (facet.vertices));
		if (facet.outsideset != null)
			qh_setfree(ref (facet.outsideset));
		if (facet.coplanarset != null)
			qh_setfree(ref (facet.coplanarset));
	}


	public static void qh_deletevisible( )
	{
		facetT? visible, nextfacet;
		vertexT? vertex;
		int vertexp;
		int numvisible = 0, numdel = qh_setsize(qh.del_vertices);

		for (visible = qh.visible_list; visible != null && visible.visible != 0;
					visible = nextfacet)
		{
			nextfacet = visible.next;
			numvisible++;
			qh_delfacet(visible);
		}
		if (numvisible != qh.num_visible)
		{
			ivp_message($"qhull internal error (qh_deletevisible): qh num_visible {qh.num_visible} is not number of visible facets {numvisible}\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		qh.num_visible = 0;
		zadd_(Zvisfacettot, numvisible);
		zmax_(Zvisfacetmax, numvisible);
		zadd_(Zdelvertextot, numdel);
		zmax_(Zdelvertexmax, numdel);
		vertex = null; if (qh.del_vertices != null) for (vertexp = 0; (vertex = (vertexT?)qh.del_vertices.e[vertexp++].p) != null;)
			qh_delvertex(vertex);
		qh_settruncate(qh.del_vertices, 0);
	}

	public static setT? qh_facetintersect(facetT? facetA, facetT? facetB, ref int skipA, ref int skipB, int prepend)
	{
		setT? intersect;
		int dim = qh.hull_dim, i, j;
		int neighborsA, neighborsB;

		neighborsA = 0;
		neighborsB = 0;
		i = j = 0;
		if (facetB == (facetT?)facetA.neighbors.e[neighborsA++].p)
			skipA = 0;
		else if (facetB == (facetT?)facetA.neighbors.e[neighborsA++].p)
			skipA = 1;
		else if (facetB == (facetT?)facetA.neighbors.e[neighborsA++].p)
			skipA = 2;
		else
		{
			for (i = 3; i < dim; i++)
			{
				if (facetB == (facetT?)facetA.neighbors.e[neighborsA++].p)
				{
					skipA = i;
					break;
				}
			}
		}
		if (facetA == (facetT?)facetB.neighbors.e[neighborsB++].p)
			skipB = 0;
		else if (facetA == (facetT?)facetB.neighbors.e[neighborsB++].p)
			skipB = 1;
		else if (facetA == (facetT?)facetB.neighbors.e[neighborsB++].p)
			skipB = 2;
		else
		{
			for (j = 3; j < dim; j++)
			{
				if (facetA == (facetT?)facetB.neighbors.e[neighborsB++].p)
				{
					skipB = j;
					break;
				}
			}
		}
		if (i >= dim || j >= dim)
		{
			ivp_message($"qhull internal error (qh_facetintersect): f{facetA.id} or f{facetB.id} not in others neighbors\n");
			qh_errexit2(qh_ERRqhull, facetA, facetB);
		}
		intersect = qh_setnew_delnthsorted(facetA.vertices, qh.hull_dim, skipA, prepend);
		return (intersect);
	}

	public static uint qh_gethash(int hashsize, setT? set, int size, int firstindex, object? skipelem)
	{
		int elemp = firstindex;
		ptr_intT hash = 0, elem;
		int i;

		switch (size - firstindex)
		{
			case 1:
				hash = qh_ptr_intT(set.e[elemp].p) - qh_ptr_intT(skipelem);
				break;
			case 2:
				hash = qh_ptr_intT(set.e[elemp].p) + qh_ptr_intT(set.e[elemp + 1].p) - qh_ptr_intT(skipelem);
				break;
			case 3:
				hash = qh_ptr_intT(set.e[elemp].p) + qh_ptr_intT(set.e[elemp + 1].p) + qh_ptr_intT(set.e[elemp + 2].p)
					- qh_ptr_intT(skipelem);
				break;
			case 4:
				hash = qh_ptr_intT(set.e[elemp].p) + qh_ptr_intT(set.e[elemp + 1].p) + qh_ptr_intT(set.e[elemp + 2].p)
					+ qh_ptr_intT(set.e[elemp + 3].p) - qh_ptr_intT(skipelem);
				break;
			case 5:
				hash = qh_ptr_intT(set.e[elemp].p) + qh_ptr_intT(set.e[elemp + 1].p) + qh_ptr_intT(set.e[elemp + 2].p)
					+ qh_ptr_intT(set.e[elemp + 3].p) + qh_ptr_intT(set.e[elemp + 4].p) - qh_ptr_intT(skipelem);
				break;
			case 6:
				hash = qh_ptr_intT(set.e[elemp].p) + qh_ptr_intT(set.e[elemp + 1].p) + qh_ptr_intT(set.e[elemp + 2].p)
					+ qh_ptr_intT(set.e[elemp + 3].p) + qh_ptr_intT(set.e[elemp + 4].p) + qh_ptr_intT(set.e[elemp + 5].p)
					- qh_ptr_intT(skipelem);
				break;
			default:
				hash = 0;
				i = 3;
				do
				{
					if ((elem = qh_ptr_intT(set.e[elemp++].p)) != qh_ptr_intT(skipelem))
					{
						hash ^= (elem << i) + (elem >> (32 - i));
						i += 3;
						if (i >= 32)
							i -= 32;
					}
				} while (set.e[elemp].p != null);
				break;
		}
		hash %= (ptr_intT)hashsize;
		return (uint)hash;
	}

	private static ptr_intT qh_ptr_intT(object? elem) => elem == null ? 0 : (ptr_intT)((vertexT)elem).id;

	public static facetT? qh_makenewfacet(setT? vertices, boolT toporient, facetT? horizon)
	{
		facetT? newfacet;
		vertexT? vertex;
		int vertexp;

		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if (vertex.newlist == 0)
			{
				qh_removevertex(vertex);
				qh_appendvertex(vertex);
			}
		}
		newfacet = qh_newfacet();
		newfacet.vertices = vertices;
		newfacet.toporient = toporient;
		qh_setappend(ref (newfacet.neighbors), horizon);
		qh_appendfacet(newfacet);
		return (newfacet);
	}


	public static void qh_makenewplanes( )
	{
		facetT? newfacet;

		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (newfacet.mergehorizon == 0)
				qh_setfacetplane(newfacet);
		}
		if (qh.JOGGLEmax < REALmax / 2)
			if ((qh.min_vertex) > (-wwval_(Wnewvertexmax))) (qh.min_vertex) = (-wwval_(Wnewvertexmax));
	}

	public static facetT? qh_makenew_nonsimplicial(facetT? visible, vertexT? apex, ref int numnew)
	{
		ridgeT? ridge;
		int ridgep;
		facetT? neighbor, newfacet = null, samecycle;
		setT? vertices;
		boolT toporient;
		int ridgeid;

		ridge = null; if (visible.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)visible.ridges.e[ridgep++].p) != null;)
		{
			ridgeid = (int)ridge.id;
			neighbor = otherfacet_(ridge, visible);
			if (neighbor.visible != 0)
			{
				if (qh.ONLYgood == 0)
				{
					if (neighbor.visitid == qh.visit_id)
					{
						qh_setfree(ref (ridge.vertices));
					}
				}
			}
			else
			{
				toporient = (boolT)ivp_int(ridge.top == visible);
				vertices = qh_setnew(qh.hull_dim);
				qh_setappend(ref vertices, apex);
				qh_setappend_set(ref vertices, ridge.vertices);
				newfacet = qh_makenewfacet(vertices, toporient, neighbor);
				(numnew)++;
				if (neighbor.coplanar != 0)
				{
					newfacet.mergehorizon = True;
					if (neighbor.seen == 0)
					{
						newfacet.f.samecycle = newfacet;
						neighbor.f.newcycle = newfacet;
					}
					else
					{
						samecycle = neighbor.f.newcycle;
						newfacet.f.samecycle = samecycle.f.samecycle;
						samecycle.f.samecycle = newfacet;
					}
				}
				if (qh.ONLYgood != 0)
				{
					if (neighbor.simplicial == 0)
						qh_setappend(ref (newfacet.ridges), ridge);
				}
				else
				{
					if (neighbor.seen != 0)
					{
						if (neighbor.simplicial != 0)
						{
							ivp_message($"qhull internal error (qh_makenew_nonsimplicial): simplicial f{neighbor.id} sharing two ridges with f{visible.id}\n");
							qh_errexit2(qh_ERRqhull, neighbor, visible);
						}
						qh_setappend(ref (neighbor.neighbors), newfacet);
					}
					else
						qh_setreplace(neighbor.neighbors, visible, newfacet);
					if (neighbor.simplicial != 0)
					{
						qh_setdel(neighbor.ridges, ridge);
						qh_setfree(ref (ridge.vertices));
					}
					else
					{
						qh_setappend(ref (newfacet.ridges), ridge);
						if (toporient != 0)
							ridge.top = newfacet;
						else
							ridge.bottom = newfacet;
					}
				}
			}
			neighbor.seen = True;
		}
		if (qh.ONLYgood == 0)
			visible.ridges.e[0].p = null;
		return newfacet;
	}

	public static facetT? qh_makenew_simplicial(facetT? visible, vertexT? apex, ref int numnew)
	{
		facetT? neighbor, newfacet = null;
		int neighborp;
		setT? vertices;
		boolT flip, toporient;
		int horizonskip = 0, visibleskip = 0;

		neighbor = null; if (visible.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)visible.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.seen == 0 && neighbor.visible == 0)
			{
				vertices = qh_facetintersect(neighbor, visible, ref horizonskip, ref visibleskip, 1);
				vertices.e[0].p = apex;
				flip = (boolT)((horizonskip & 0x1) ^ (visibleskip & 0x1));
				if (neighbor.toporient != 0)
					toporient = (boolT)(horizonskip & 0x1);
				else
					toporient = (boolT)((horizonskip & 0x1) ^ 0x1);
				newfacet = qh_makenewfacet(vertices, toporient, neighbor);
				(numnew)++;
				if (neighbor.coplanar != 0 && (qh.PREmerge != 0 || qh.MERGEexact != 0))
				{
					newfacet.f.samecycle = newfacet;
					newfacet.mergehorizon = True;
				}
				if (qh.ONLYgood == 0)
					neighbor.neighbors.e[horizonskip].p = newfacet;
			}
		}
		return newfacet;
	}

	public static void qh_matchneighbor(facetT? newfacet, int newskip, int hashsize, ref int hashcount)
	{
		boolT newfound = False;
		boolT same = False, ismatch;
		int hash, scan;
		facetT? facet, matchfacet;
		int skip = 0, matchskip;

		hash = (int)qh_gethash(hashsize, newfacet.vertices, qh.hull_dim, 1,
						   SETelem_(newfacet.vertices, newskip));
		zinc_(Zhashlookup);
		for (scan = hash; (facet = (facetT?)qh.hash_table.e[scan].p) != null;
			 scan = (++scan >= hashsize ? 0 : scan))
		{
			if (facet == newfacet)
			{
				newfound = True;
				continue;
			}
			zinc_(Zhashtests);
			if (qh_matchvertices(1, newfacet.vertices, newskip, facet.vertices, ref skip, ref same) != 0)
			{
				if (SETelem_(newfacet.vertices, newskip) ==
					SETelem_(facet.vertices, skip))
				{
					qh_precision("two facets with the same vertices");
					ivp_message($"qhull precision error: Vertex sets are the same for f{facet.id} and f{newfacet.id}.  Can not force output.\n");
					qh_errexit2(qh_ERRprec, facet, newfacet);
				}
				ismatch = (boolT)ivp_int(same == (newfacet.toporient ^ facet.toporient));
				matchfacet = (facetT?)facet.neighbors.e[skip].p;
				if (ismatch != 0 && matchfacet == null)
				{
					facet.neighbors.e[skip].p = newfacet;
					newfacet.neighbors.e[newskip].p = facet;
					(hashcount)--;
					return;
				}
				if (qh.PREmerge == 0 && qh.MERGEexact == 0)
				{
					qh_precision("a ridge with more than two neighbors");
					ivp_message($"qhull precision error: facets f{facet.id}, f{newfacet.id} and f{getid_(matchfacet)} meet at a ridge with more than 2 neighbors.  Can not continue.\n");
					qh_errexit2(qh_ERRprec, facet, newfacet);
				}
				newfacet.neighbors.e[newskip].p = qh_DUPLICATEridge;
				newfacet.dupridge = True;
				if (newfacet.normal == null)
					qh_setfacetplane(newfacet);
				qh_addhash(newfacet, qh.hash_table, hashsize, (uint)hash);
				(hashcount)++;
				if (facet.normal == null)
					qh_setfacetplane(facet);
				if (matchfacet != qh_DUPLICATEridge)
				{
					facet.neighbors.e[skip].p = qh_DUPLICATEridge;
					facet.dupridge = True;
					if (facet.normal == null)
						qh_setfacetplane(facet);
					if (matchfacet != null)
					{
						matchskip = qh_setindex(matchfacet.neighbors, facet);
						matchfacet.neighbors.e[matchskip].p = qh_DUPLICATEridge;
						matchfacet.dupridge = True;
						if (matchfacet.normal == null)
							qh_setfacetplane(matchfacet);
						qh_addhash(matchfacet, qh.hash_table, hashsize, (uint)hash);
						hashcount += 2;
					}
				}
				return;
			}
		}
		if (newfound == 0)
			qh.hash_table.e[scan].p = newfacet;
		(hashcount)++;
	}


	public static void qh_matchnewfacets()
	{
		int numnew = 0, hashcount = 0, newskip;
		facetT? newfacet, neighbor;
		int dim = qh.hull_dim, hashsize, neighbor_i, neighbor_n;
		setT? neighbors;
		int facet_i, facet_n, numfree = 0;
		facetT? facet;

		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			numnew++;
			{
				neighbors = newfacet.neighbors;
				neighbors.e[neighbors.maxsize].i = dim + 1;
				System.Array.Clear(neighbors.e, 1, dim);
			}
		}
		qh_newhashtable(numnew * (qh.hull_dim - 1));
		hashsize = qh_setsize(qh.hash_table);
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			for (newskip = 1; newskip < qh.hull_dim; newskip++)
				qh_matchneighbor(newfacet, newskip, hashsize, ref hashcount);
		}
		if (hashcount != 0)
		{
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				if (newfacet.dupridge != 0)
				{
					neighbor = null; if (newfacet.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)newfacet.neighbors.e[0].p,
						neighbor_n = qh_setsize(newfacet.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)newfacet.neighbors.e[++neighbor_i].p)
					{
						if (neighbor == qh_DUPLICATEridge)
						{
							qh_matchduplicates(newfacet, neighbor_i, hashsize, ref hashcount);
						}
					}
				}
			}
		}
		if (hashcount != 0)
		{
			ivp_message($"qhull internal error (qh_matchnewfacets): {hashcount} neighbors did not match up\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		if (qh.IStracing >= 2)
		{
			facet = null; if (qh.hash_table != null) for (facet_i = 0, facet = (facetT?)qh.hash_table.e[0].p,
				facet_n = qh_setsize(qh.hash_table); facet_i < facet_n; facet = (facetT?)qh.hash_table.e[++facet_i].p)
			{
				if (facet == null)
					numfree++;
			}
			ivp_message($"qh_matchnewfacets: {numnew} new facets, {numfree} unused hash entries .  hashsize {qh_setsize(qh.hash_table)}\n");
		}
		qh_setfree(ref qh.hash_table);
		if (qh.PREmerge != 0 || qh.MERGEexact != 0)
		{
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				if (newfacet.normal != null)
					qh_checkflipped(newfacet, ref Unsafe.NullRef<realT>(), qh_ALL);
			}
		}
		else if (qh.FORCEoutput != 0)
			qh_checkflipped_all(qh.newfacet_list);
	}


	public static boolT qh_matchvertices(int firstindex, setT? verticesA, int skipA, setT? verticesB, ref int skipB, ref boolT same)
	{
		int elemAp, elemBp, skipBp = -1 , skipAp;

		elemAp = firstindex;
		elemBp = firstindex;
		skipAp = skipA;
		do if (elemAp != skipAp)
		{
			while (verticesA.e[elemAp].p != verticesB.e[elemBp++].p)
			{
				if (skipBp != -1)
					return False;
				skipBp = elemBp;
			}
		} while (verticesA.e[++elemAp].p != null);
		if (skipBp == -1)
			skipBp = ++elemBp;
		skipB = (skipBp - 1);
		same = (boolT)ivp_int((((ptr_intT)skipA & 0x1) ^ ((ptr_intT)skipB & 0x1)) == 0);
		return (True);
	}

	public static facetT? qh_newfacet()
	{
		facetT? facet;

		facet = new facetT();
		if (qh.facet_id == qh.tracefacet_id)
			qh.tracefacet = facet;
		facet.id = qh.facet_id++;
		facet.neighbors = qh_setnew(qh.hull_dim);
		facet.furthestdist = 0.0;
		if (qh.FORCEoutput != 0 && qh.APPROXhull != 0)
			facet.maxoutside = qh.MINoutside;
		else
			facet.maxoutside = qh.DISTround;
		facet.simplicial = True;
		facet.good = True;
		facet.newfacet = True;
		return (facet);
	}


	public static ridgeT? qh_newridge()
	{
		ridgeT? ridge;

		ridge = new ridgeT();
		zinc_(Ztotridges);
		if (qh.ridge_id == 0xFFFFFF)
		{
			ivp_message($"qhull warning: more than {0xFFFFFF} ridges.  Id field overflows and two ridges\nmay have the same identifier.  Otherwise output ok.\n");
		}
		ridge.id = qh.ridge_id++;
		return (ridge);
	}

	public static void qh_removefacet(facetT? facet)
	{
		facetT? next = facet.next, previous = facet.previous;

		if (facet == qh.newfacet_list)
			qh.newfacet_list = next;
		if (facet == qh.facet_next)
			qh.facet_next = next;
		if (facet == qh.visible_list)
			qh.visible_list = next;
		if (previous != null)
		{
			previous.next = next;
			next.previous = previous;
		}
		else
		{
			qh.facet_list = next;
			qh.facet_list.previous = null;
		}
		qh.num_facets--;
	}


	public static void qh_removevertex(vertexT? vertex)
	{
		vertexT? next = vertex.next, previous = vertex.previous;

		if (vertex == qh.newvertex_list)
			qh.newvertex_list = next;
		if (previous != null)
		{
			previous.next = next;
			next.previous = previous;
		}
		else
		{
			qh.vertex_list = vertex.next;
			qh.vertex_list.previous = null;
		}
		qh.num_vertices--;
	}


	public static void qh_updatevertices()
	{
		facetT? newfacet = null, neighbor, visible;
		int neighborp;
		vertexT? vertex;
		int vertexp;

		if (qh.VERTEXneighbors != 0)
		{
			for (vertex = qh.newvertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
			{
				neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor.visible != 0)
						vertex.neighbors.e[neighborp - 1].p = null;
				}
				qh_setcompact(vertex.neighbors);
			}
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				vertex = null; if (newfacet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)newfacet.vertices.e[vertexp++].p) != null;)
					qh_setappend(ref vertex.neighbors, newfacet);
			}
			for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
			{
				vertex = null; if (visible.vertices != null) for (vertexp = 0; (vertex = (vertexT?)visible.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.newlist == 0 && vertex.deleted == 0)
					{
						neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
						{
							if (neighbor.visible == 0)
								break;
						}
						if (neighbor != null)
							qh_setdel(vertex.neighbors, visible);
						else
						{
							vertex.deleted = True;
							qh_setappend(ref qh.del_vertices, vertex);
						}
					}
				}
			}
		}
		else
		{
			for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
			{
				vertex = null; if (visible.vertices != null) for (vertexp = 0; (vertex = (vertexT?)visible.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.newlist == 0 && vertex.deleted == 0)
					{
						vertex.deleted = True;
						qh_setappend(ref qh.del_vertices, vertex);
					}
				}
			}
		}
	}
}

public static unsafe partial class qhull
{

	public static int qh_pointid(pointT* point)
	{
		int offset, id;

		if (point == null)
			id = -3;
		else if (point == qh.interior_point)
			id = -2;
		else if (point >= qh.first_point
		&& point < qh.first_point + qh.num_points * qh.hull_dim)
		{
			offset = (int)(point - qh.first_point);
			id = offset / qh.hull_dim;
		}
		else if ((id = qh_setindex(qh.other_points, qh_pointelem(point))) != -1)
			id += qh.num_points;
		else
			id = -1;
		return (int)id;
	}
}
