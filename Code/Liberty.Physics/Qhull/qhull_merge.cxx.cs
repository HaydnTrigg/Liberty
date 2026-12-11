using System;
using static Liberty.Physics.qhull_merge_cxx;

namespace Liberty.Physics;

internal static class qhull_merge_cxx
{

	internal static int qh_compareangle(object? p1, object? p2)
	{
		mergeT a = (mergeT)p1!, b = (mergeT)p2!;

		return ((a.angle > b.angle) ? 1 : -1);
	}

	internal static int qh_comparevisit(object? p1, object? p2)
	{
		vertexT a = (vertexT)p1!, b = (vertexT)p2!;

		return unchecked((int)(a.visitid - b.visitid));
	}
}

public static partial class qhull_merge
{

	public static void qh_premerge(realT maxcentrum, realT maxangle)
	{
		bool othermerge = false;
		facetT? newfacet;

		if (qh_checkzero(false ))
			return;
		qh.centrum_radius = maxcentrum;
		qh.cos_max = maxangle;
		qh.degen_mergeset = qh_settemp(qh.TEMPsize);
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		qh_mark_dupridges(qh.newfacet_list);
		qh_mergecycle_all(qh.newfacet_list, ref othermerge);
		qh_forcedmerges(ref othermerge );
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (!newfacet.simplicial && !newfacet.mergeridge)
				qh_degen_redundant_neighbors(newfacet, null);
		}
		if (qh_merge_degenredundant() != 0)
			othermerge = true;
		qh_flippedmerges(qh.newfacet_list, ref othermerge);
		qh_getmergeset_initial(qh.newfacet_list);
		qh_all_merges(othermerge);
		qh_settempfree(ref qh.facet_mergeset);
		qh_settempfree(ref qh.degen_mergeset);
	}

	public static void qh_all_merges(bool othermerge)
	{
		facetT? facet1, facet2;
		mergeT? merge;
		bool wasmerge = true;
		mergeType mergetype;

		while (true)
		{
			wasmerge = false;
			while (qh_setsize(qh.facet_mergeset) != 0)
			{
				while ((merge = (mergeT?)qh_setdellast(qh.facet_mergeset)) != null)
				{
					facet1 = merge.facet1!;
					facet2 = merge.facet2!;
					mergetype = merge.type;
					if (facet1.visible || facet2.visible)
						continue;
					if ((facet1.newfacet && !facet1.tested)
						|| (facet2.newfacet && !facet2.tested))
					{
						if (mergetype <= MRGanglecoplanar)
							continue;
					}
					qh_merge_nonconvex(facet1, facet2);
					qh_merge_degenredundant();
					wasmerge = true;
				}
				qh_getmergeset(qh.newfacet_list);
			}
			if (qh.VERTEXneighbors && (wasmerge || othermerge))
			{
				othermerge = false;
				if (qh_reducevertices())
				{
					qh_getmergeset(qh.newfacet_list);
					continue;
				}
			}
			break;
		}
	}


	public static void qh_appendmergeset(facetT? facet, facetT? neighbor, mergeType mergetype, realT? angle)
	{
		mergeT merge;
		mergeT? lastmerge;

		if (facet!.redundant)
			return;
		if (facet.degenerate && mergetype == MRGdegen)
			return;
		merge = new mergeT();
		merge.facet1 = facet;
		merge.facet2 = neighbor;
		merge.type = mergetype;
		merge.angle = 0.0;
		if (angle != null)
			merge.angle = angle.Value;
		if (mergetype < MRGdegen)
			qh_setappend(ref qh.facet_mergeset, merge);
		else if (mergetype == MRGdegen)
		{
			facet.degenerate = true;
			if ((lastmerge = (mergeT?)qh_setlast(qh.degen_mergeset)) == null
			|| lastmerge.type == MRGdegen)
				qh_setappend(ref qh.degen_mergeset, merge);
			else
				qh_setaddnth(ref qh.degen_mergeset, 0, merge);
		}
		else
		{
			facet.redundant = true;
			qh_setappend(ref qh.degen_mergeset, merge);
		}
	}


	public static setT? qh_basevertices(facetT? samecycle)
	{
		facetT? same;
		vertexT? apex, vertex;
		int vertexp;
		setT? vertices = qh_settemp(qh.TEMPsize);

		apex = (vertexT?)SETfirst_(samecycle!.vertices!);
		apex!.visitid = ++qh.vertex_visit;
		for (same = samecycle.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
		{
			if (same.mergeridge)
				continue;
			vertex = null; if (same.vertices != null) for (vertexp = 0; (vertex = (vertexT?)same.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
				{
					qh_setappend(ref vertices, vertex);
					vertex.visitid = qh.vertex_visit;
					vertex.seen = false;
				}
			}
		}
		return vertices;
	}

	public static bool qh_checkzero(bool testall)
	{
		facetT? facet, neighbor;
		int neighborp;
		facetT? horizon, facetlist;
		int neighbor_i;
		vertexT? vertex;
		int vertexp;
		realT dist = 0;

		if (testall)
			facetlist = qh.facet_list;
		else
		{
			facetlist = qh.newfacet_list;
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				horizon = (facetT?)SETfirst_(facet.neighbors!);
				if (!horizon!.simplicial
					|| facet.flipped || facet.dupridge || facet.normal == null)
				{
					qh.ZEROall_ok = false;
					return false;
				}
			}
		}
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			qh.vertex_visit++;
			neighbor_i = 0;
			horizon = null;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor_i == 0 && !testall)
				{
					horizon = neighbor;
					neighbor_i++;
					continue;
				}
				vertex = (vertexT?)SETelem_(facet.vertices!, neighbor_i++);
				vertex!.visitid = qh.vertex_visit;
				qh_distplane(vertex.point, neighbor, ref dist);
				if (dist >= -qh.DISTround)
				{
					qh.ZEROall_ok = false;
					return false;
				}
			}
			if (!testall)
			{
				vertex = null; if (horizon!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)horizon.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.visitid != qh.vertex_visit)
					{
						qh_distplane(vertex.point, facet, ref dist);
						if (dist >= -qh.DISTround)
						{
							qh.ZEROall_ok = false;
							return false;
						}
						break;
					}
				}
			}
		}
		return true;
	}

	public static void qh_copynonconvex(ridgeT? atridge)
	{
		facetT? facet, otherfacet;
		ridgeT? ridge;
		int ridgep;

		facet = atridge!.top;
		otherfacet = atridge.bottom;
		ridge = null; if (facet!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			if (otherfacet == otherfacet_(ridge, facet) && ridge != atridge)
			{
				ridge.nonconvex = true;
				break;
			}
		}
	}

	public static void qh_degen_redundant_facet(facetT? facet)
	{
		vertexT? vertex;
		int vertexp;
		facetT? neighbor;
		int neighborp;

		neighbor = null; if (facet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			qh.vertex_visit++;
			vertex = null; if (neighbor.vertices != null) for (vertexp = 0; (vertex = (vertexT?)neighbor.vertices.e[vertexp++].p) != null;)
				vertex.visitid = qh.vertex_visit;
			vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
					break;
			}
			if (vertex == null)
			{
				qh_appendmergeset(facet, neighbor, MRGredundant, null);
				return;
			}
		}
		if (qh_setsize(facet.neighbors) < qh_DIM)
		{
			qh_appendmergeset(facet, facet, MRGdegen, null);
		}
	}


	public static void qh_degen_redundant_neighbors(facetT? facet, facetT? delfacet)
	{
		vertexT? vertex;
		int vertexp;
		facetT? neighbor;
		int neighborp;

		if (qh_setsize(facet!.neighbors) < qh_DIM)
		{
			qh_appendmergeset(facet, facet, MRGdegen, null);
		}
		if (delfacet == null)
			delfacet = facet;
		qh.vertex_visit++;
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			vertex.visitid = qh.vertex_visit;
		neighbor = null; if (delfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)delfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == facet)
				continue;
			vertex = null; if (neighbor.vertices != null) for (vertexp = 0; (vertex = (vertexT?)neighbor.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
					break;
			}
			if (vertex == null)
			{
				qh_appendmergeset(neighbor, facet, MRGredundant, null);
			}
		}
		neighbor = null; if (delfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)delfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == facet)
				continue;
			if (qh_setsize(neighbor.neighbors) < qh_DIM)
			{
				qh_appendmergeset(neighbor, neighbor, MRGdegen, null);
			}
		}
	}


	public static vertexT? qh_find_newvertex(vertexT? oldvertex, setT? vertices, setT? ridges)
	{
		vertexT? vertex;
		int vertexp;
		setT? newridges;
		ridgeT? ridge;
		int ridgep;
		int hashsize;
		int hash = 0;

		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
			vertex.visitid = 0;
		ridge = null; if (ridges != null) for (ridgep = 0; (ridge = (ridgeT?)ridges.e[ridgep++].p) != null;)
		{
			vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
				vertex.visitid++;
		}
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if (vertex.visitid == 0)
			{
				qh_setdelnth(vertices, (vertexp - 1) );
				vertexp--;
			}
		}
		qh.vertex_visit += (uint)qh_setsize(ridges);
		if (qh_setsize(vertices) == 0)
		{
			return null;
		}
		qsort(vertices!, qh_setsize(vertices), qh_comparevisit);
		hashsize = qh_newhashtable(qh_setsize(ridges));
		ridge = null; if (ridges != null) for (ridgep = 0; (ridge = (ridgeT?)ridges.e[ridgep++].p) != null;)
			qh_hashridge(qh.hash_table, hashsize, ridge, oldvertex);
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			newridges = qh_vertexridges(vertex);
			ridge = null; if (newridges != null) for (ridgep = 0; (ridge = (ridgeT?)newridges.e[ridgep++].p) != null;)
			{
				if (qh_hashridge_find(qh.hash_table, hashsize, ridge, vertex, oldvertex, ref hash) != null)
				{
					break;
				}
			}
			qh_settempfree(ref newridges);
			if (ridge == null)
				break;
		}
		else
		{
		}
		qh_setfree(ref qh.hash_table);
		return vertex;
	}

	public static void qh_findbest_test(bool testcentrum, facetT? facet, facetT? neighbor, ref facetT? bestfacet, ref realT distp, ref realT mindistp, ref realT maxdistp)
	{
		realT dist = 0, mindist = 0, maxdist = 0;

		if (testcentrum)
		{
			qh_distplane(facet!.center, neighbor, ref dist);
			dist *= qh_DIM;
			if (dist < 0)
			{
				maxdist = 0;
				mindist = dist;
				dist = -dist;
			}
			else
				maxdist = dist;
		}
		else
			dist = qh_getdistance(facet, neighbor, ref mindist, ref maxdist);
		if (dist < distp)
		{
			bestfacet = neighbor;
			mindistp = mindist;
			maxdistp = maxdist;
			distp = dist;
		}
	}

	public static facetT? qh_findbestneighbor(facetT? facet, ref realT distp, ref realT mindistp, ref realT maxdistp)
	{
		facetT? neighbor, bestfacet = null;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		bool nonconvex = true, testcentrum = false;
		int size = qh_setsize(facet!.vertices);

		distp = REALmax;
		if (size > qh_BESTcentrum2 * qh_DIM + qh_BESTcentrum)
		{
			testcentrum = true;
			if (facet.center == null)
				facet.center = qh_getcentrum(facet);
		}
		if (size > qh_DIM + qh_BESTnonconvex)
		{
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			{
				if (ridge.nonconvex)
				{
					neighbor = otherfacet_(ridge, facet);
					qh_findbest_test(testcentrum, facet, neighbor,
							  ref bestfacet, ref distp, ref mindistp, ref maxdistp);
				}
			}
		}
		if (bestfacet == null)
		{
			nonconvex = false;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				qh_findbest_test(testcentrum, facet, neighbor,
						ref bestfacet, ref distp, ref mindistp, ref maxdistp);
		}
		if (bestfacet == null)
		{
			ivp_message($"qhull internal error (qh_findbestneighbor): no neighbors for f{facet.id}\n");

			qh_errexit(qh_ERRqhull);
		}
		if (testcentrum)
			qh_getdistance(facet, bestfacet, ref mindistp, ref maxdistp);
		_ = nonconvex;
		return bestfacet;
	}


	public static void qh_flippedmerges(facetT? facetlist, ref bool wasmerge)
	{
		facetT? facet, neighbor, facet1;
		realT dist = 0, mindist = 0, maxdist = 0;
		mergeT? merge;
		int mergep;
		setT? othermerges;
		int nummerge = 0;

		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.flipped && !facet.visible)
				qh_appendmergeset(facet, facet, MRGflip, null);
		}
		othermerges = qh_settemppop();
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		qh_settemppush(othermerges);
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			facet1 = merge.facet1;
			if (merge.type != MRGflip || facet1!.visible)
				continue;
			neighbor = qh_findbestneighbor(facet1, ref dist, ref mindist, ref maxdist);
			qh_mergefacet(facet1, neighbor, mindist, maxdist, false );
			nummerge++;
			qh_merge_degenredundant();
		}
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (!merge.facet1!.visible && !merge.facet2!.visible)
				qh_setappend(ref qh.facet_mergeset, merge);
		}
		qh_settempfree(ref othermerges);
		if (nummerge != 0)
			wasmerge = true;
	}


	public static void qh_forcedmerges(ref bool wasmerge)
	{
		facetT? facet1, facet2;
		mergeT? merge;
		int mergep;
		realT dist1, dist2, mindist1 = 0, mindist2 = 0, maxdist1 = 0, maxdist2 = 0;
		setT? othermerges;
		int nummerge = 0;

		othermerges = qh_settemppop();
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		qh_settemppush(othermerges);
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (merge.type != MRGridge)
				continue;
			facet1 = merge.facet1;
			facet2 = merge.facet2;
			while (facet1!.visible)
				facet1 = facet1.f.replace;
			while (facet2!.visible)
				facet2 = facet2.f.replace;
			if (facet1 == facet2)
				continue;
			if (!qh_setin(facet2.neighbors, facet1))
			{
				ivp_message($"qhull internal error (qh_forcedmerges): f{merge.facet1!.id} and f{merge.facet2!.id} had a duplicate ridge but as f{facet1.id} and f{facet2.id} they are no longer neighbors\n");
				qh_errexit2(qh_ERRqhull);
			}
			dist1 = qh_getdistance(facet1, facet2, ref mindist1, ref maxdist1);
			dist2 = qh_getdistance(facet2, facet1, ref mindist2, ref maxdist2);
			if (dist1 < dist2)
				qh_mergefacet(facet1, facet2, mindist1, maxdist1, false );
			else
			{
				qh_mergefacet(facet2, facet1, mindist2, maxdist2, false );
				dist1 = dist2;
				facet1 = facet2;
			}
			if (!facet1.flipped)
				nummerge++;
		}
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (merge.type != MRGridge)
				qh_setappend(ref qh.facet_mergeset, merge);
		}
		qh_settempfree(ref othermerges);
		if (nummerge != 0)
			wasmerge = true;
	}


	public static void qh_getmergeset(facetT? facetlist)
	{
		facetT? facet, neighbor;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		int nummerges;

		nummerges = qh_setsize(qh.facet_mergeset);
		qh.visit_id++;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.tested)
				continue;
			facet.visitid = qh.visit_id;
			facet.tested = true;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				neighbor.seen = false;
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			{
				if (ridge.tested && !ridge.nonconvex)
					continue;
				neighbor = otherfacet_(ridge, facet);
				if (neighbor!.seen)
				{
					ridge.tested = true;
					ridge.nonconvex = false;
				}
				else if (neighbor.visitid != qh.visit_id)
				{
					ridge.tested = true;
					ridge.nonconvex = false;
					neighbor.seen = true;
					if (qh_test_appendmerge(facet, neighbor))
						ridge.nonconvex = true;
				}
			}
		}
		nummerges = qh_setsize(qh.facet_mergeset);
		qsort(qh.facet_mergeset!, nummerges, qh_compareangle);
	}


	public static void qh_getmergeset_initial(facetT? facetlist)
	{
		facetT? facet, neighbor;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		int nummerges;

		qh.visit_id++;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			facet.visitid = qh.visit_id;
			facet.tested = true;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid != qh.visit_id)
				{
					if (qh_test_appendmerge(facet, neighbor))
					{
						ridge = null; if (neighbor.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)neighbor.ridges.e[ridgep++].p) != null;)
						{
							if (facet == otherfacet_(ridge, neighbor))
							{
								ridge.nonconvex = true;
								break;
							}
						}
					}
				}
			}
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				ridge.tested = true;
		}
		nummerges = qh_setsize(qh.facet_mergeset);
		qsort(qh.facet_mergeset!, nummerges, qh_compareangle);
	}


	public static void qh_hashridge(setT? hashtable, int hashsize, ridgeT? ridge, vertexT? oldvertex)
	{
		int hash;
		ridgeT? ridgeA;

		hash = (int)qh_gethash(hashsize, ridge!.vertices, qh_DIM - 1, 0, oldvertex);
		while (true)
		{
			if ((ridgeA = (ridgeT?)SETelem_(hashtable!, hash)) == null)
			{
				hashtable.e[hash].p = ridge;
				break;
			}
			else if (ridgeA == ridge)
				break;
			if (++hash == hashsize)
				hash = 0;
		}
	}


	public static ridgeT? qh_hashridge_find(setT? hashtable, int hashsize, ridgeT? ridge, vertexT? vertex, vertexT? oldvertex, ref int hashslot)
	{
		int hash;
		ridgeT? ridgeA;

		hashslot = 0;
		hash = (int)qh_gethash(hashsize, ridge!.vertices, qh_DIM - 1, 0, vertex);
		while ((ridgeA = (ridgeT?)SETelem_(hashtable!, hash)) != null)
		{
			if (ridgeA == ridge)
				hashslot = -1;
			else
			{
				if (qh_setequal_except(ridge.vertices!, vertex, ridgeA.vertices!, oldvertex))
					return ridgeA;
			}
			if (++hash == hashsize)
				hash = 0;
		}
		if (hashslot == 0)
			hashslot = hash;
		return null;
	}


	public static void qh_makeridges(facetT? facet)
	{
		facetT? neighbor;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		int neighbor_i, neighbor_n;
		bool toporient, mergeridge = false;

		if (!facet!.simplicial)
			return;
		facet.simplicial = false;
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == qh_MERGEridge)
				mergeridge = true;
			else
				neighbor.seen = false;
		}
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			otherfacet_(ridge, facet)!.seen = true;
		neighbor = null; if (facet.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)facet.neighbors.e[0].p,
			neighbor_n = qh_setsize(facet.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)facet.neighbors.e[++neighbor_i].p)
		{
			if (neighbor == qh_MERGEridge)
				continue;
			else if (!neighbor!.seen)
			{
				ridge = qh_newridge();
				ridge!.vertices = qh_setnew_delnthsorted(facet.vertices!, qh_DIM,
										  neighbor_i, 0);
				toporient = facet.toporient ^ ((neighbor_i & 0x1) != 0);
				if (toporient)
				{
					ridge.top = facet;
					ridge.bottom = neighbor;
				}
				else
				{
					ridge.top = neighbor;
					ridge.bottom = facet;
				}
				qh_setappend(ref facet.ridges, ridge);
				qh_setappend(ref neighbor.ridges, ridge);
			}
		}
		if (mergeridge)
		{
			while (qh_setdel(facet.neighbors, qh_MERGEridge) != null)
				;
		}
	}


	public static void qh_mark_dupridges(facetT? facetlist)
	{
		facetT? facet, neighbor;
		int neighborp;
		int nummerge = 0;
		mergeT? merge;
		int mergep;


		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.dupridge)
			{
				neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor == qh_MERGEridge)
					{
						facet.mergeridge = true;
						continue;
					}
					if (neighbor.dupridge
					&& !qh_setin(neighbor.neighbors, facet))
					{
						qh_appendmergeset(facet, neighbor, MRGridge, null);
						facet.mergeridge2 = true;
						facet.mergeridge = true;
						nummerge++;
					}
				}
			}
		}
		if (nummerge == 0)
			return;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.mergeridge && !facet.mergeridge2)
				qh_makeridges(facet);
		}
		merge = null; if (qh.facet_mergeset != null) for (mergep = 0; (merge = (mergeT?)qh.facet_mergeset.e[mergep++].p) != null;)
		{
			if (merge.type == MRGridge)
			{
				qh_setappend(ref merge.facet2!.neighbors, merge.facet1);
				qh_makeridges(merge.facet1);
			}
		}
	}

	public static void qh_maydropneighbor(facetT? facet)
	{
		ridgeT? ridge;
		int ridgep;
		realT angledegen = qh_ANGLEdegen;
		facetT? neighbor;
		int neighborp;

		qh.visit_id++;
		ridge = null; if (facet!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			ridge.top!.visitid = qh.visit_id;
			ridge.bottom!.visitid = qh.visit_id;
		}
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.visitid != qh.visit_id)
			{
				qh_setdel(facet.neighbors, neighbor);
				neighborp--;
				qh_setdel(neighbor.neighbors, facet);
				if (qh_setsize(neighbor.neighbors) < qh_DIM)
				{
					qh_appendmergeset(neighbor, neighbor, MRGdegen, angledegen);
				}
			}
		}
		if (qh_setsize(facet.neighbors) < qh_DIM)
		{
			qh_appendmergeset(facet, facet, MRGdegen, angledegen);
		}
	}


	public static int qh_merge_degenredundant()
	{
		int size;
		mergeT? merge;
		facetT? bestneighbor, facet1, facet2;
		realT dist = 0, mindist = 0, maxdist = 0;
		vertexT? vertex;
		int vertexp;
		int nummerges = 0;
		mergeType mergetype;

		while ((merge = (mergeT?)qh_setdellast(qh.degen_mergeset)) != null)
		{
			facet1 = merge.facet1!;
			facet2 = merge.facet2!;
			mergetype = merge.type;
			if (facet1.visible)
				continue;
			facet1.degenerate = false;
			facet1.redundant = false;
			if (mergetype == MRGredundant)
			{
				while (facet2.visible)
				{
					if (facet2.f.replace == null)
					{
						ivp_message($"qhull internal error (qh_merge_degenredunant): f{facet1.id} redundant but f{facet2.id} has no replacement\n");
						qh_errexit2(qh_ERRqhull);
					}
					facet2 = facet2.f.replace!;
				}
				if (facet1 == facet2)
				{
					qh_degen_redundant_facet(facet1);
					continue;
				}
				qh_mergefacet(facet1, facet2, null, null, false );
				nummerges++;
			}
			else
			{
				if ((size = qh_setsize(facet1.neighbors)) == 0)
				{
					qh_willdelete(facet1, null);
					vertex = null; if (facet1.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
					{
						qh_setdel(vertex.neighbors, facet1);
						if (SETfirst_(vertex.neighbors!) == null)
						{
							vertex.deleted = true;
							qh_setappend(ref qh.del_vertices, vertex);
						}
					}
					nummerges++;
				}
				else if (size < qh_DIM)
				{
					bestneighbor = qh_findbestneighbor(facet1, ref dist, ref mindist, ref maxdist);
					qh_mergefacet(facet1, bestneighbor, mindist, maxdist, false );
					nummerges++;
				}
			}
		}
		return nummerges;
	}

	public static void qh_merge_nonconvex(facetT? facet1, facetT? facet2)
	{
		facetT? bestfacet, bestneighbor, neighbor;
		realT dist = 0, dist2 = 0, mindist = 0, mindist2 = 0, maxdist = 0, maxdist2 = 0;

		if (!facet1!.newfacet)
		{
			bestfacet = facet2;
			facet2 = facet1;
			facet1 = bestfacet;
		}
		else
			bestfacet = facet1;
		bestneighbor = qh_findbestneighbor(bestfacet, ref dist, ref mindist, ref maxdist);
		neighbor = qh_findbestneighbor(facet2, ref dist2, ref mindist2, ref maxdist2);
		if (dist < dist2)
		{
			qh_mergefacet(bestfacet, bestneighbor, mindist, maxdist, false );
		}
		else {
			qh_mergefacet(facet2, neighbor, mindist2, maxdist2, false );
			dist = dist2;
		}
	}

	public static void qh_mergecycle(facetT? samecycle, facetT? newfacet)
	{
		vertexT? apex;

		if (!qh.VERTEXneighbors)
			qh_vertexneighbors();
		qh.totmerge++;
		apex = (vertexT?)SETfirst_(samecycle!.vertices!);
		qh_makeridges(newfacet);
		qh_mergecycle_neighbors(samecycle, newfacet);
		qh_mergecycle_ridges(samecycle, newfacet);
		qh_mergecycle_vneighbors(samecycle, newfacet);
		if ((vertexT?)SETfirst_(newfacet!.vertices!) != apex)
			qh_setaddnth(ref newfacet.vertices, 0, apex);
		if (!newfacet.newfacet)
			qh_newvertices(newfacet.vertices);
		qh_mergecycle_facets(samecycle, newfacet);
	}

	public static void qh_mergecycle_all(facetT? facetlist, ref bool wasmerge)
	{
		facetT? facet, same, prev, horizon;
		facetT? samecycle = null, nextfacet, nextsame;
		vertexT? apex, vertex;
		int vertexp;
		int cycles = 0, facets, nummerge;

		for (facet = facetlist; facet != null && (nextfacet = facet.next) != null; facet = nextfacet)
		{
			if (facet.normal != null)
				continue;
			if (!facet.mergehorizon)
			{
				ivp_message($"qh_mergecycle_all: f{facet.id} without normal\n");
				qh_errexit(qh_ERRqhull);
			}
			horizon = (facetT?)SETfirst_(facet.neighbors!);
			if (facet.f.samecycle == facet)
			{
				apex = (vertexT?)SETfirst_(facet.vertices!);
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					if (vertex != apex)
						vertex.delridge = true;
				}
				horizon!.f.newcycle = null;
				qh_mergefacet(facet, horizon, null, null, qh_MERGEapex);
			}
			else
			{
				samecycle = facet;
				facets = 0;
				prev = facet;
				for (same = facet.f.samecycle; same != null;
					 same = (same == facet ? null : nextsame))
				{
					nextsame = same.f.samecycle;
					if (same.cycledone || same.visible)
						qh_infiniteloop();
					same.cycledone = true;
					if (same.normal != null)
					{
						prev.f.samecycle = same.f.samecycle;
						same.f.samecycle = null;
					}
					else
					{
						prev = same;
						facets++;
					}
				}
				while (nextfacet != null && nextfacet.cycledone)
					nextfacet = nextfacet.next;
				horizon!.f.newcycle = null;
				qh_mergecycle(samecycle, horizon);
				nummerge = (int)horizon.nummerge + facets;
				if (nummerge > qh_MAXnummerge)
					horizon.nummerge = qh_MAXnummerge;
				else
					horizon.nummerge = (uint)nummerge;
			}
			cycles++;
		}
		if (cycles != 0)
			wasmerge = true;
	}

	public static void qh_mergecycle_facets(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, next;

		qh_removefacet(newfacet);
		qh_appendfacet(newfacet);
		newfacet!.newfacet = true;
		newfacet.simplicial = false;
		newfacet.newmerge = true;

		for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : next))
		{
			next = same.f.samecycle;
			qh_willdelete(same, newfacet);
		}
		if (newfacet.center != null
			&& qh_setsize(newfacet.vertices) <= qh_DIM + qh_MAXnewcentrum)
		{
			newfacet.center = null;
		}
	}

	public static void qh_mergecycle_neighbors(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, neighbor;
		int neighborp;
		uint samevisitid;
		ridgeT? ridge;
		int ridgep;

		samevisitid = ++qh.visit_id;
		for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
		{
			if (same.visitid == samevisitid || same.visible)
				qh_infiniteloop();
			same.visitid = samevisitid;
		}
		newfacet!.visitid = ++qh.visit_id;
		neighbor = null; if (newfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)newfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.visitid == samevisitid)
			{
				newfacet.neighbors.e[neighborp - 1].p = null;
			}
			else
				neighbor.visitid = qh.visit_id;
		}
		qh_setcompact(newfacet.neighbors);

		for (same = samecycle.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
		{
			neighbor = null; if (same.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)same.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == samevisitid)
					continue;
				if (neighbor.simplicial)
				{
					if (neighbor.visitid != qh.visit_id)
					{
						qh_setappend(ref newfacet.neighbors, neighbor);
						qh_setreplace(neighbor.neighbors!, same, newfacet);
						neighbor.visitid = qh.visit_id;
						ridge = null; if (neighbor.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)neighbor.ridges.e[ridgep++].p) != null;)
						{
							if (ridge.top == same)
							{
								ridge.top = newfacet;
								break;
							}
							else if (ridge.bottom == same)
							{
								ridge.bottom = newfacet;
								break;
							}
						}
					}
					else
					{
						qh_makeridges(neighbor);
						qh_setdel(neighbor.neighbors, same);
					}
				}
				else
				{
					qh_setdel(neighbor.neighbors, same);
					if (neighbor.visitid != qh.visit_id)
					{
						qh_setappend(ref neighbor.neighbors, newfacet);
						qh_setappend(ref newfacet.neighbors, neighbor);
						neighbor.visitid = qh.visit_id;
					}
				}
			}
		}
	}

	public static void qh_mergecycle_ridges(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, neighbor = null;
		int neighbor_i, neighbor_n;
		uint samevisitid;
		ridgeT? ridge;
		int ridgep;
		bool toporient;

		samevisitid = qh.visit_id - 1;
		ridge = null; if (newfacet!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)newfacet.ridges.e[ridgep++].p) != null;)
		{
			neighbor = otherfacet_(ridge, newfacet);
			if (neighbor!.visitid == samevisitid)
				newfacet.ridges.e[ridgep - 1].p = null;
		}
		qh_setcompact(newfacet.ridges);

		for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
		{
			ridge = null; if (same.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)same.ridges.e[ridgep++].p) != null;)
			{
				if (ridge.top == same)
				{
					ridge.top = newfacet;
					neighbor = ridge.bottom;
				}
				else if (ridge.bottom == same)
				{
					ridge.bottom = newfacet;
					neighbor = ridge.top;
				}
				else if (ridge.top == newfacet || ridge.bottom == newfacet)
				{
					qh_setappend(ref newfacet.ridges, ridge);
					continue;
				}
				else
				{
					ivp_message($"qhull internal error (qh_mergecycle_ridges): bad ridge r{ridge.id}\n");
					qh_errexit(qh_ERRqhull);
				}
				if (neighbor == newfacet)
				{
					qh_setfree(ref ridge.vertices);
				}
				else if (neighbor!.visitid == samevisitid)
				{
					qh_setdel(neighbor.ridges, ridge);
					qh_setfree(ref ridge.vertices);
				}
				else
				{
					qh_setappend(ref newfacet.ridges, ridge);
				}
			}
			if (same.ridges != null)
				qh_settruncate(same.ridges, 0);
			if (!same.simplicial)
				continue;
			neighbor = null; if (same.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)same.neighbors.e[0].p,
				neighbor_n = qh_setsize(same.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)same.neighbors.e[++neighbor_i].p)
			{
				if (neighbor!.visitid != samevisitid && neighbor.simplicial)
				{
					ridge = qh_newridge();
					ridge!.vertices = qh_setnew_delnthsorted(same.vertices!, qh_DIM,
											  neighbor_i, 0);
					toporient = same.toporient ^ ((neighbor_i & 0x1) != 0);
					if (toporient)
					{
						ridge.top = newfacet;
						ridge.bottom = neighbor;
					}
					else
					{
						ridge.top = neighbor;
						ridge.bottom = newfacet;
					}
					qh_setappend(ref newfacet.ridges, ridge);
					qh_setappend(ref neighbor.ridges, ridge);
				}
			}
		}
	}

	public static void qh_mergecycle_vneighbors(facetT? samecycle, facetT? newfacet)
	{
		facetT? neighbor;
		int neighborp;
		uint mergeid;
		vertexT? vertex, apex;
		int vertexp;
		setT? vertices;

		mergeid = qh.visit_id - 1;
		newfacet!.visitid = mergeid;
		vertices = qh_basevertices(samecycle);
		apex = (vertexT?)SETfirst_(samecycle!.vertices!);
		qh_setappend(ref vertices, apex);
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			vertex.delridge = true;
			neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == mergeid)
					vertex.neighbors.e[neighborp - 1].p = null;
			}
			qh_setcompact(vertex.neighbors);
			qh_setappend(ref vertex.neighbors, newfacet);
			if (SETsecond_(vertex.neighbors!) == null)
			{
				qh_setdelsorted(newfacet.vertices, vertex);
				vertex.deleted = true;
				qh_setappend(ref qh.del_vertices, vertex);
			}
		}
		qh_settempfree(ref vertices);
	}

	public static void qh_mergefacet(facetT? facet1, facetT? facet2, realT? opt_mindist, realT? opt_maxdist, bool mergeapex)
	{
		vertexT? vertex;
		int vertexp;
		int nummerge;

		qh.totmerge++;
		if (facet1 == facet2 || facet1!.visible || facet2!.visible)
		{
			ivp_message($"qhull internal error (qh_mergefacet): either f{facet1!.id} and f{facet2!.id} are the same or one is a visible facet\n");
			qh_errexit2(qh_ERRqhull);
		}
		if (qh.num_facets - qh.num_visible <= qh_DIM + 1)
		{
			ivp_message($"\nqhull precision error: Only {qh_DIM + 1} facets remain.  Can not merge another\npair.  The convexity constraints may be too strong.  Reduce the\nmagnitude of 'Cn' or increase the magnitude of 'An'.  For example,\ntry 'C-0.001' instead of 'C-0.1' or 'A-0.999' instead of 'A-0.9'.\n");
			qh_errexit(qh_ERRinput);
		}
		if (!qh.VERTEXneighbors)
			qh_vertexneighbors();
		qh_makeridges(facet1);
		qh_makeridges(facet2);
		if (opt_mindist is realT mindist && opt_maxdist is realT maxdist)
		{
			if (qh.max_outside < maxdist) qh.max_outside = maxdist;
			if (qh.max_vertex < maxdist) qh.max_vertex = maxdist;
			if (facet2!.maxoutside < maxdist) facet2.maxoutside = maxdist;
			if (qh.min_vertex > mindist) qh.min_vertex = mindist;
			if (!facet2.keepcentrum
			&& (maxdist > qh.WIDEfacet || mindist < -qh.WIDEfacet))
			{
				facet2.keepcentrum = true;
			}
		}
		nummerge = (int)facet1!.nummerge + (int)facet2!.nummerge + 1;
		if (nummerge >= qh_MAXnummerge)
			facet2.nummerge = qh_MAXnummerge;
		else
			facet2.nummerge = (uint)nummerge;
		facet2.newmerge = true;
		facet2.dupridge = false;
		qh_updatetested(facet1, facet2);
		if (qh_setsize(facet1.vertices) == qh_DIM)
			qh_mergesimplex(facet1, facet2, mergeapex);
		else
		{
			qh.vertex_visit++;
			vertex = null; if (facet2.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet2.vertices.e[vertexp++].p) != null;)
				vertex.visitid = qh.vertex_visit;
			qh_mergeneighbors(facet1, facet2);
			qh_mergevertices(facet1.vertices, ref facet2.vertices);
			qh_mergeridges(facet1, facet2);
			qh_mergevertex_neighbors(facet1, facet2);
			if (!facet2.newfacet)
				qh_newvertices(facet2.vertices);
		}
		if (!mergeapex)
			qh_degen_redundant_neighbors(facet2, facet1);
		qh_willdelete(facet1, facet2);
		qh_removefacet(facet2);
		qh_appendfacet(facet2);
		facet2.newfacet = true;
		facet2.tested = false;
	}


	public static void qh_mergeneighbors(facetT? facet1, facetT? facet2)
	{
		facetT? neighbor;
		int neighborp;

		qh.visit_id++;
		neighbor = null; if (facet2!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet2.neighbors.e[neighborp++].p) != null;)
		{
			neighbor.visitid = qh.visit_id;
		}
		neighbor = null; if (facet1!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet1.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.visitid == qh.visit_id)
			{
				if (neighbor.simplicial)
					qh_makeridges(neighbor);
				if ((facetT?)SETfirst_(neighbor.neighbors!) != facet1)
					qh_setdel(neighbor.neighbors, facet1);
				else
				{
					qh_setdel(neighbor.neighbors, facet2);
					qh_setreplace(neighbor.neighbors!, facet1, facet2);
				}
			}
			else if (neighbor != facet2)
			{
				qh_setappend(ref facet2.neighbors, neighbor);
				qh_setreplace(neighbor.neighbors!, facet1, facet2);
			}
		}
		qh_setdel(facet1.neighbors, facet2);
		qh_setdel(facet2.neighbors, facet1);
	}


	public static void qh_mergeridges(facetT? facet1, facetT? facet2)
	{
		ridgeT? ridge;
		int ridgep;
		vertexT? vertex;
		int vertexp;

		ridge = null; if (facet2!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet2.ridges.e[ridgep++].p) != null;)
		{
			if ((ridge.top == facet1) || (ridge.bottom == facet1))
			{
				vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
					vertex.delridge = true;
				qh_delridge(ridge);
				ridgep--;
			}
		}
		ridge = null; if (facet1!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
		{
			if (ridge.top == facet1)
				ridge.top = facet2;
			else
				ridge.bottom = facet2;
			qh_setappend(ref facet2.ridges, ridge);
		}
	}


	public static void qh_mergesimplex(facetT? facet1, facetT? facet2, bool mergeapex)
	{
		vertexT? vertex, apex;
		int vertexp;
		ridgeT? ridge;
		int ridgep;
		bool issubset = false;
		int vertex_i = -1, vertex_n;
		facetT? neighbor, otherfacet;
		int neighborp;

		if (mergeapex)
		{
			if (!facet2!.newfacet)
				qh_newvertices(facet2.vertices);
			apex = (vertexT?)SETfirst_(facet1!.vertices!);
			if ((vertexT?)SETfirst_(facet2.vertices!) != apex)
				qh_setaddnth(ref facet2.vertices, 0, apex);
			else
				issubset = true;
		}
		else
		{
			vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
				vertex.seen = false;
			ridge = null; if (facet1.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
			{
				if (otherfacet_(ridge, facet1) == facet2)
				{
					vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
					{
						vertex.seen = true;
						vertex.delridge = true;
					}
					break;
				}
			}
			vertex = null; if (facet1.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
			{
				if (!vertex.seen)
					break;
			}
			apex = vertex;
			vertex = null; if (facet2!.vertices != null) for (vertex_i = 0, vertex = (vertexT?)facet2.vertices.e[0].p,
				vertex_n = qh_setsize(facet2.vertices); vertex_i < vertex_n; vertex = (vertexT?)facet2.vertices.e[++vertex_i].p)
			{
				if (vertex!.id < apex!.id)
				{
					break;
				}
				else if (vertex.id == apex.id)
				{
					issubset = true;
					break;
				}
			}
			if (!issubset)
				qh_setaddnth(ref facet2.vertices, vertex_i, apex);
			if (!facet2.newfacet)
				qh_newvertices(facet2.vertices);
			else if (!apex!.newlist)
			{
				qh_removevertex(apex);
				qh_appendvertex(apex);
			}
		}
		vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
		{
			if (vertex == apex && !issubset)
				qh_setreplace(vertex.neighbors!, facet1, facet2);
			else
			{
				qh_setdel(vertex.neighbors, facet1);
				if (SETsecond_(vertex.neighbors!) == null)
					qh_mergevertex_del(vertex, facet2);
			}
		}
		qh.visit_id++;
		neighbor = null; if (facet2!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet2.neighbors.e[neighborp++].p) != null;)
			neighbor.visitid = qh.visit_id;
		ridge = null; if (facet1.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
		{
			otherfacet = otherfacet_(ridge, facet1);
			if (otherfacet == facet2)
			{
				qh_setdel(facet2.ridges, ridge);
				qh_setfree(ref ridge.vertices);
				qh_setdel(facet2.neighbors, facet1);
			}
			else
			{
				qh_setappend(ref facet2.ridges, ridge);
				if (otherfacet!.visitid != qh.visit_id)
				{
					qh_setappend(ref facet2.neighbors, otherfacet);
					qh_setreplace(otherfacet.neighbors!, facet1, facet2);
					otherfacet.visitid = qh.visit_id;
				}
				else
				{
					if (otherfacet.simplicial)
						qh_makeridges(otherfacet);
					if ((facetT?)SETfirst_(otherfacet.neighbors!) != facet1)
						qh_setdel(otherfacet.neighbors, facet1);
					else
					{
						qh_setdel(otherfacet.neighbors, facet2);
						qh_setreplace(otherfacet.neighbors!, facet1, facet2);
					}
				}
				if (ridge.top == facet1)
					ridge.top = facet2;
				else
					ridge.bottom = facet2;
			}
		}
		facet1.ridges!.e[0].p = null;
	}

	public static void qh_mergevertex_del(vertexT? vertex, facetT? facet2)
	{

		qh_setdelsorted(facet2!.vertices, vertex);
		vertex!.deleted = true;
		qh_setappend(ref qh.del_vertices, vertex);
	}

	public static void qh_mergevertex_neighbors(facetT? facet1, facetT? facet2)
	{
		vertexT? vertex;
		int vertexp;

		vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
		{
			if (vertex.visitid != qh.vertex_visit)
				qh_setreplace(vertex.neighbors!, facet1, facet2);
			else
			{
				qh_setdel(vertex.neighbors, facet1);
				if (SETsecond_(vertex.neighbors!) == null)
					qh_mergevertex_del(vertex, facet2);
			}
		}
	}


	public static void qh_mergevertices(setT? vertices1, ref setT? vertices2)
	{
		int newsize = qh_setsize(vertices1) + qh_setsize(vertices2) - qh_DIM + 1;
		setT? mergedvertices;
		vertexT? vertex;
		int vertexp;
		setT set2 = vertices2!; int vertex2 = 0;

		mergedvertices = qh_settemp(newsize);
		vertex = null; if (vertices1 != null) for (vertexp = 0; (vertex = (vertexT?)vertices1.e[vertexp++].p) != null;)
		{
			if (set2.e[vertex2].p == null || vertex.id > ((vertexT)set2.e[vertex2].p!).id)
				qh_setappend(ref mergedvertices, vertex);
			else
			{
				while (set2.e[vertex2].p != null && ((vertexT)set2.e[vertex2].p!).id > vertex.id)
					qh_setappend(ref mergedvertices, set2.e[vertex2++].p);
				if (set2.e[vertex2].p == null || ((vertexT)set2.e[vertex2].p!).id < vertex.id)
					qh_setappend(ref mergedvertices, vertex);
				else
					qh_setappend(ref mergedvertices, set2.e[vertex2++].p);
			}
		}
		while (set2.e[vertex2].p != null)
			qh_setappend(ref mergedvertices, set2.e[vertex2++].p);
		if (newsize < qh_setsize(mergedvertices))
		{
			ivp_message("qhull internal error (qh_mergevertices): facets did not share a ridge\n");
			qh_errexit(qh_ERRqhull);
		}
		qh_setfree(ref vertices2);
		vertices2 = mergedvertices;
		qh_settemppop();
	}

	public static void qh_newvertices(setT? vertices)
	{
		vertexT? vertex;
		int vertexp;

		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if (!vertex.newlist)
			{
				qh_removevertex(vertex);
				qh_appendvertex(vertex);
			}
		}
	}

	public static bool qh_reducevertices()
	{
		bool degenredun = false;
		facetT? newfacet;
		vertexT? vertex;
		int vertexp;

		if (qh_merge_degenredundant() != 0)
			degenredun = true;
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (newfacet.newmerge)
			{
				qh_remove_extravertices(newfacet);
			}
		}
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (newfacet.newmerge)
			{
				newfacet.newmerge = false;
				vertex = null; if (newfacet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)newfacet.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.delridge)
					{
						if (qh_rename_sharedvertex(vertex, newfacet) != null)
						{
							vertexp--;
						}
					}
				}
			}
		}
		for (vertex = qh.newvertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
		{
			if (vertex.delridge && !vertex.deleted)
			{
				vertex.delridge = false;
			}
		}
		return degenredun;
	}

	public static bool qh_remove_extravertices(facetT? facet)
	{
		ridgeT? ridge;
		int ridgep;
		vertexT? vertex;
		int vertexp;
		bool foundrem = false;

		vertex = null; if (facet!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			vertex.seen = false;
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
				vertex.seen = true;
		}
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			if (!vertex.seen)
			{
				foundrem = true;
				qh_setdelsorted(facet.vertices, vertex);
				qh_setdel(vertex.neighbors, facet);
				if (qh_setsize(vertex.neighbors) == 0)
				{
					vertex.deleted = true;
					qh_setappend(ref qh.del_vertices, vertex);
				}
				vertexp--;
			}
		}
		return foundrem;
	}

	public static vertexT? qh_rename_sharedvertex(vertexT? vertex, facetT? facet)
	{
		facetT? neighborA = null;
		setT? vertices, ridges;
		vertexT? newvertex;

		if (qh_setsize(vertex!.neighbors) == 2)
		{
			neighborA = (facetT?)SETfirst_(vertex.neighbors!);
			if (neighborA == facet)
				neighborA = (facetT?)SETsecond_(vertex.neighbors!);
		}
		else return null;
		ridges = qh_settemp(qh.TEMPsize);
		neighborA!.visitid = ++qh.visit_id;
		qh_vertexridges_facet(vertex, facet, ref ridges);
		vertices = qh_vertexintersect_new(facet!.vertices, neighborA.vertices);
		qh_setdel(vertices, vertex);
		qh_settemppush(vertices);
		if ((newvertex = qh_find_newvertex(vertex, vertices, ridges)) != null)
			qh_renamevertex(vertex, newvertex, ridges, facet, neighborA);
		qh_settempfree(ref vertices);
		qh_settempfree(ref ridges);
		return newvertex;
	}

	public static void qh_renameridgevertex(ridgeT? ridge, vertexT? oldvertex, vertexT? newvertex)
	{
		int nth = 0, oldnth;
		facetT? temp;
		vertexT? vertex;
		int vertexp;

		oldnth = qh_setindex(ridge!.vertices, oldvertex);
		qh_setdelnthsorted(ridge.vertices!, oldnth);
		vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
		{
			if (vertex == newvertex)
			{
				if (ridge.nonconvex)
					qh_copynonconvex(ridge);
				qh_delridge(ridge);
				return;
			}
			if (vertex.id < newvertex!.id)
				break;
			nth++;
		}
		qh_setaddnth(ref ridge.vertices, nth, newvertex);
		if ((Math.Abs(oldnth - nth) % 2) != 0)
		{
			temp = ridge.top;
			ridge.top = ridge.bottom;
			ridge.bottom = temp;
		}
	}


	public static void qh_renamevertex(vertexT? oldvertex, vertexT? newvertex, setT? ridges, facetT? oldfacet, facetT? neighborA)
	{
		facetT? neighbor;
		int neighborp;
		ridgeT? ridge;
		int ridgep;
		ridge = null; if (ridges != null) for (ridgep = 0; (ridge = (ridgeT?)ridges.e[ridgep++].p) != null;)
			qh_renameridgevertex(ridge, oldvertex, newvertex);
		if (oldfacet == null)
		{
			neighbor = null; if (oldvertex!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)oldvertex.neighbors.e[neighborp++].p) != null;)
			{
				qh_maydropneighbor(neighbor);
				qh_setdelsorted(neighbor.vertices, oldvertex);
				if (qh_remove_extravertices(neighbor))
					neighborp--;
			}
			if (!oldvertex.deleted)
			{
				oldvertex.deleted = true;
				qh_setappend(ref qh.del_vertices, oldvertex);
			}
		}
		else if (qh_setsize(oldvertex!.neighbors) == 2)
		{
			neighbor = null; if (oldvertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)oldvertex.neighbors.e[neighborp++].p) != null;)
				qh_setdelsorted(neighbor.vertices, oldvertex);
			oldvertex.deleted = true;
			qh_setappend(ref qh.del_vertices, oldvertex);
		}
		else
		{
			qh_setdelsorted(oldfacet.vertices, oldvertex);
			qh_setdel(oldvertex.neighbors, oldfacet);
			qh_remove_extravertices(neighborA);
		}
	}


	public static bool qh_test_appendmerge(facetT? facet, facetT? neighbor)
	{
		realT dist = 0, dist2 = -REALmax, angle = -REALmax;
		bool isconcave = false, iscoplanar = false, okangle = false;

		if (qh.cos_max < REALmax / 2)
		{
			angle = qh_getangle(facet!.normal, neighbor!.normal);
			if (angle > qh.cos_max)
			{
				qh_appendmergeset(facet, neighbor, MRGanglecoplanar, angle);
				return true;
			}
			else
				okangle = true;
		}
		if (facet!.center == null)
			facet.center = qh_getcentrum(facet);
		qh_distplane(facet.center, neighbor, ref dist);
		if (dist > qh.centrum_radius)
			isconcave = true;
		else
		{
			if (dist > -qh.centrum_radius)
				iscoplanar = true;
			if (neighbor!.center == null)
				neighbor.center = qh_getcentrum(neighbor);
			qh_distplane(neighbor.center, facet, ref dist2);
			if (dist2 > qh.centrum_radius)
				isconcave = true;
			else if (!iscoplanar && dist2 > -qh.centrum_radius)
				iscoplanar = true;
		}
		if (!isconcave && (!iscoplanar))
			return false;
		if (!okangle)
		{
			angle = qh_getangle(facet.normal, neighbor!.normal);
		}
		if (isconcave)
		{
			angle += qh_ANGLEconcave + 0.5;
			qh_appendmergeset(facet, neighbor, MRGconcave, angle);
		}
		else
		{
			qh_appendmergeset(facet, neighbor, MRGcoplanar, angle);
		}
		return true;
	}

	public static void qh_updatetested(facetT? facet1, facetT? facet2)
	{
		ridgeT? ridge;
		int ridgep;
		int size;

		facet2!.tested = false;
		ridge = null; if (facet1!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
			ridge.tested = false;
		if (facet2.center == null)
			return;
		size = qh_setsize(facet2.vertices);
		if (!facet2.keepcentrum)
		{
			if (size > qh_DIM + qh_MAXnewcentrum)
			{
				facet2.keepcentrum = true;
			}
		}
		else if (size <= qh_DIM + qh_MAXnewcentrum)
		{
			if (size == qh_DIM)
				facet2.keepcentrum = false;
		}
		if (!facet2.keepcentrum)
		{
			facet2.center = null;
			ridge = null; if (facet2.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet2.ridges.e[ridgep++].p) != null;)
				ridge.tested = false;
		}
	}

	public static setT? qh_vertexridges(vertexT? vertex)
	{
		facetT? neighbor;
		int neighborp;
		setT? ridges = qh_settemp(qh.TEMPsize);

		qh.visit_id++;
		neighbor = null; if (vertex!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
			neighbor.visitid = qh.visit_id;
		neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
		{
			if (vertex.neighbors.e[neighborp].p != null)
				qh_vertexridges_facet(vertex, neighbor, ref ridges);
		}
		return ridges;
	}

	public static void qh_vertexridges_facet(vertexT? vertex, facetT? facet, ref setT? ridges)
	{
		ridgeT? ridge;
		int ridgep;
		facetT? neighbor;

		ridge = null; if (facet!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			neighbor = otherfacet_(ridge, facet);
			if (neighbor!.visitid == qh.visit_id
			&& qh_setin(ridge.vertices, vertex))
				qh_setappend(ref ridges, ridge);
		}
		facet.visitid = qh.visit_id - 1;
	}

	public static void qh_willdelete(facetT? facet, facetT? replace)
	{

		qh_removefacet(facet);
		qh_prependfacet(facet, ref qh.visible_list);
		qh.num_visible++;
		facet!.visible = true;
		facet.f.replace = replace;
	}
}
