using System;
using System.Runtime.CompilerServices;
using static Liberty.Physics.qhull_merge_cxx;

namespace Liberty.Physics;

internal static unsafe class qhull_merge_cxx
{

	internal static int qh_compareangle(object? p1, object? p2)
	{
		mergeT a = (mergeT)p1!, b = (mergeT)p2!;

		return ((a.angle > b.angle) ? 1 : -1);
	}

	internal static int qh_comparemerge(object? p1, object? p2)
	{
		mergeT a = (mergeT)p1!, b = (mergeT)p2!;

		return (a.type - b.type);
	}

	internal static int qh_comparevisit(object? p1, object? p2)
	{
		vertexT a = (vertexT)p1!, b = (vertexT)p2!;

		return unchecked((int)(a.visitid - b.visitid));
	}
}

public static unsafe partial class qhull_merge
{

	public static void qh_premerge(vertexT? apex, realT maxcentrum, realT maxangle)
	{
		boolT othermerge = False;
		facetT? newfacet;

		if (qh.ZEROcentrum != 0 && qh_checkzero(False ) != 0)
			return;
		qh.centrum_radius = maxcentrum;
		qh.cos_max = maxangle;
		qh.degen_mergeset = qh_settemp(qh.TEMPsize);
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		if (qh.hull_dim >= 3)
		{
			qh_mark_dupridges(qh.newfacet_list);
			qh_mergecycle_all(qh.newfacet_list, ref othermerge);
			qh_forcedmerges(ref othermerge );
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				if (newfacet.simplicial == 0 && newfacet.mergeridge == 0)
					qh_degen_redundant_neighbors(newfacet, null);
			}
			if (qh_merge_degenredundant() != 0)
				othermerge = True;
		}
		else
			qh_mergecycle_all(qh.newfacet_list, ref othermerge);
		qh_flippedmerges(qh.newfacet_list, ref othermerge);
		if (qh.MERGEexact == 0 || zzval_(Ztotmerge) != 0)
		{
			zinc_(Zpremergetot);
			qh.POSTmerging = False;
			qh_getmergeset_initial(qh.newfacet_list);
			qh_all_merges(othermerge, False);
		}
		qh_settempfree(ref qh.facet_mergeset);
		qh_settempfree(ref qh.degen_mergeset);
	}

	public static void qh_postmerge(string reason, realT maxcentrum, realT maxangle, boolT vneighbors)
	{
		facetT? newfacet;
		boolT othermerges = False;
		vertexT? vertex;

		if (qh.REPORTfreq != 0 || qh.IStracing != 0)
		{
			qh_buildtracing(null, null);
			ivp_message($"\n{reason} with 'C{qh_printf_g(maxcentrum, 0, 2)}' and 'A{qh_printf_g(maxangle, 0, 2)}'\n");
		}
		qh.centrum_radius = maxcentrum;
		qh.cos_max = maxangle;
		qh.POSTmerging = True;
		qh.degen_mergeset = qh_settemp(qh.TEMPsize);
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		if (qh.visible_list != qh.facet_list)
		{
			qh.NEWfacets = True;
			qh.visible_list = qh.newfacet_list = qh.facet_list;
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				newfacet.newfacet = True;
				if (newfacet.simplicial == 0)
					newfacet.newmerge = True;
				zinc_(Zpostfacets);
			}
			qh.newvertex_list = qh.vertex_list;
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				vertex.newlist = True;
			if (qh.VERTEXneighbors != 0)
			{
				for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
					vertex.delridge = True;
				if (qh.MERGEexact != 0)
				{
					if (qh.hull_dim <= qh_DIMreduceBuild)
						qh_reducevertices();
				}
			}
			if (qh.PREmerge == 0 && qh.MERGEexact == 0)
				qh_flippedmerges(qh.newfacet_list, ref othermerges);
		}
		qh_getmergeset_initial(qh.newfacet_list);
		qh_all_merges(False, vneighbors);
		qh_settempfree(ref qh.facet_mergeset);
		qh_settempfree(ref qh.degen_mergeset);
	}

	public static void qh_all_merges(boolT othermerge, boolT vneighbors)
	{
		facetT? facet1, facet2;
		mergeT? merge;
		boolT wasmerge = True, isreduce;
		vertexT? vertex;
		mergeType mergetype;
		int numcoplanar = 0, numconcave = 0, numdegenredun = 0, numnewmerges = 0;

		while (true)
		{
			wasmerge = False;
			while (qh_setsize(qh.facet_mergeset) != 0)
			{
				while ((merge = (mergeT?)qh_setdellast(qh.facet_mergeset)) != null)
				{
					facet1 = merge.facet1!;
					facet2 = merge.facet2!;
					mergetype = merge.type;
					if (facet1.visible != 0 || facet2.visible != 0)
						continue;
					if ((facet1.newfacet != 0 && facet1.tested == 0)
						|| (facet2.newfacet != 0 && facet2.tested == 0))
					{
						if (qh.MERGEindependent != 0 && mergetype <= MRGanglecoplanar)
							continue;
					}
					qh_merge_nonconvex(facet1, facet2, mergetype);
					numdegenredun += qh_merge_degenredundant();
					numnewmerges++;
					wasmerge = True;
					if (mergetype == MRGconcave)
						numconcave++;
					else
						numcoplanar++;
				}
				if (qh.POSTmerging != 0 && qh.hull_dim <= qh_DIMreduceBuild
				&& numnewmerges > qh_MAXnewmerges)
				{
					numnewmerges = 0;
					qh_reducevertices();
				}
				qh_getmergeset(qh.newfacet_list);
			}
			if (qh.VERTEXneighbors != 0)
			{
				isreduce = False;
				if (qh.hull_dim >= 4 && qh.POSTmerging != 0)
				{
					for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
						vertex.delridge = True;
					isreduce = True;
				}
				if ((wasmerge != 0 || othermerge != 0) && (qh.MERGEexact == 0 || qh.POSTmerging != 0)
					&& qh.hull_dim <= qh_DIMreduceBuild)
				{
					othermerge = False;
					isreduce = True;
				}
				if (isreduce != 0)
				{
					if (qh_reducevertices() != 0)
					{
						qh_getmergeset(qh.newfacet_list);
						continue;
					}
				}
			}
			if (vneighbors != 0 && qh_test_vneighbors( ) != 0)
				continue;
			break;
		}
		if (qh.CHECKfrequently != 0 && qh.MERGEexact == 0)
		{
			qh.old_randomdist = qh.RANDOMdist;
			qh.RANDOMdist = False;
			qh_checkconvex(qh.newfacet_list, qh_ALGORITHMfault);
			qh.RANDOMdist = qh.old_randomdist;
		}
	}


	public static void qh_appendmergeset(facetT? facet, facetT? neighbor, mergeType mergetype, ref realT angle)
	{
		mergeT merge;
		mergeT? lastmerge;

		if (facet!.redundant != 0)
			return;
		if (facet.degenerate != 0 && mergetype == MRGdegen)
			return;
		merge = new mergeT();
		merge.facet1 = facet;
		merge.facet2 = neighbor;
		merge.type = mergetype;
		merge.angle = 0.0;
		if (!Unsafe.IsNullRef(ref angle) && qh.ANGLEmerge != 0)
			merge.angle = angle;
		if (mergetype < MRGdegen)
			qh_setappend(ref (qh.facet_mergeset), merge);
		else if (mergetype == MRGdegen)
		{
			facet.degenerate = True;
			if ((lastmerge = (mergeT?)qh_setlast(qh.degen_mergeset)) == null
			|| lastmerge.type == MRGdegen)
				qh_setappend(ref (qh.degen_mergeset), merge);
			else
				qh_setaddnth(ref (qh.degen_mergeset), 0, merge);
		}
		else
		{
			facet.redundant = True;
			qh_setappend(ref (qh.degen_mergeset), merge);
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
			if (same.mergeridge != 0)
				continue;
			vertex = null; if (same.vertices != null) for (vertexp = 0; (vertex = (vertexT?)same.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.visitid != qh.vertex_visit)
				{
					qh_setappend(ref vertices, vertex);
					vertex.visitid = qh.vertex_visit;
					vertex.seen = False;
				}
			}
		}
		return vertices;
	}

	public static boolT qh_checkzero(boolT testall)
	{
		facetT? facet, neighbor;
		int neighborp;
		facetT? horizon, facetlist;
		int neighbor_i;
		vertexT? vertex;
		int vertexp;
		realT dist = 0;

		if (testall != 0)
			facetlist = qh.facet_list;
		else
		{
			facetlist = qh.newfacet_list;
			if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
			{
				horizon = (facetT?)SETfirst_(facet.neighbors!);
				if (horizon!.simplicial == 0)
					goto LABELproblem;
				if (facet.flipped != 0 || facet.dupridge != 0 || facet.normal == null)
					goto LABELproblem;
			}
			if (qh.MERGEexact != 0 && qh.ZEROall_ok != 0)
			{
				return True;
			}
		}
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			qh.vertex_visit++;
			neighbor_i = 0;
			horizon = null;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor_i == 0 && testall == 0)
				{
					horizon = neighbor;
					neighbor_i++;
					continue;
				}
				vertex = (vertexT?)SETelem_(facet.vertices!, neighbor_i++);
				vertex!.visitid = qh.vertex_visit;
				zzinc_(Zdistzero);
				qh_distplane(vertex.point, neighbor, ref dist);
				if (dist >= -qh.DISTround)
				{
					qh.ZEROall_ok = False;
					if (qh.MERGEexact == 0 || testall != 0 || dist > qh.DISTround)
						goto LABELnonconvex;
				}
			}
			if (testall == 0)
			{
				vertex = null; if (horizon!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)horizon.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.visitid != qh.vertex_visit)
					{
						zzinc_(Zdistzero);
						qh_distplane(vertex.point, facet, ref dist);
						if (dist >= -qh.DISTround)
						{
							qh.ZEROall_ok = False;
							if (qh.MERGEexact == 0 || dist > qh.DISTround)
								goto LABELnonconvex;
						}
						break;
					}
				}
			}
		}
		return True;

	LABELproblem:
		qh.ZEROall_ok = False;
		return False;

	LABELnonconvex:
		return False;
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
				ridge.nonconvex = True;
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
				qh_appendmergeset(facet, neighbor, MRGredundant, ref Unsafe.NullRef<realT>());
				return;
			}
		}
		if (qh_setsize(facet.neighbors) < qh.hull_dim)
		{
			qh_appendmergeset(facet, facet, MRGdegen, ref Unsafe.NullRef<realT>());
		}
	}


	public static void qh_degen_redundant_neighbors(facetT? facet, facetT? delfacet)
	{
		vertexT? vertex;
		int vertexp;
		facetT? neighbor;
		int neighborp;
		int size;

		if ((size = qh_setsize(facet!.neighbors)) < qh.hull_dim)
		{
			qh_appendmergeset(facet, facet, MRGdegen, ref Unsafe.NullRef<realT>());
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
				qh_appendmergeset(neighbor, facet, MRGredundant, ref Unsafe.NullRef<realT>());
			}
		}
		neighbor = null; if (delfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)delfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == facet)
				continue;
			if ((size = qh_setsize(neighbor.neighbors)) < qh.hull_dim)
			{
				qh_appendmergeset(neighbor, neighbor, MRGdegen, ref Unsafe.NullRef<realT>());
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
		int size, hashsize;
		int hash = 0;

		if (qh.IStracing >= 4)
		{
			ivp_message($"qh_find_newvertex: find new vertex for v{oldvertex!.id} from ");
			vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
				ivp_message($"v{vertex.id} ");
			ridge = null; if (ridges != null) for (ridgep = 0; (ridge = (ridgeT?)ridges.e[ridgep++].p) != null;)
				ivp_message($"r{ridge.id} ");
			ivp_message("\n");
		}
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
		if (qh.PRINTstatistics != 0)
		{
			size = qh_setsize(vertices);
			zinc_(Zintersect);
			zadd_(Zintersecttot, size);
			zmax_(Zintersectmax, size);
		}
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
					zinc_(Zdupridge);
					break;
				}
			}
			qh_settempfree(ref newridges);
			if (ridge == null)
				break;
		}
		if (vertex != null)
		{
		}
		else
		{
			zinc_(Zfindfail);
		}
		qh_setfree(ref qh.hash_table);
		return vertex;
	}

	public static void qh_findbest_test(boolT testcentrum, facetT? facet, facetT? neighbor, ref facetT? bestfacet, ref realT distp, ref realT mindistp, ref realT maxdistp)
	{
		realT dist = 0, mindist = 0, maxdist = 0;

		if (testcentrum != 0)
		{
			zzinc_(Zbestdist);
			qh_distplane(facet!.center, neighbor, ref dist);
			dist *= qh.hull_dim;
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
		boolT nonconvex = True, testcentrum = False;
		int size = qh_setsize(facet!.vertices);

		distp = REALmax;
		if (size > qh_BESTcentrum2 * qh.hull_dim + qh_BESTcentrum)
		{
			testcentrum = True;
			zinc_(Zbestcentrum);
			if (facet.center == null)
				facet.center = qh_getcentrum(facet);
		}
		if (size > qh.hull_dim + qh_BESTnonconvex)
		{
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			{
				if (ridge.nonconvex != 0)
				{
					neighbor = otherfacet_(ridge, facet);
					qh_findbest_test(testcentrum, facet, neighbor,
							  ref bestfacet, ref distp, ref mindistp, ref maxdistp);
				}
			}
		}
		if (bestfacet == null)
		{
			nonconvex = False;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				qh_findbest_test(testcentrum, facet, neighbor,
						ref bestfacet, ref distp, ref mindistp, ref maxdistp);
		}
		if (bestfacet == null)
		{
			ivp_message($"qhull internal error (qh_findbestneighbor): no neighbors for f{facet.id}\n");

			qh_errexit(qh_ERRqhull, facet, null);
		}
		if (testcentrum != 0)
			qh_getdistance(facet, bestfacet, ref mindistp, ref maxdistp);
		_ = nonconvex;
		return (bestfacet);
	}


	public static void qh_flippedmerges(facetT? facetlist, ref boolT wasmerge)
	{
		facetT? facet, neighbor, facet1;
		realT dist = 0, mindist = 0, maxdist = 0;
		mergeT? merge;
		int mergep;
		setT? othermerges;
		int nummerge = 0;

		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.flipped != 0 && facet.visible == 0)
				qh_appendmergeset(facet, facet, MRGflip, ref Unsafe.NullRef<realT>());
		}
		othermerges = qh_settemppop();
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		qh_settemppush(othermerges);
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			facet1 = merge.facet1;
			if (merge.type != MRGflip || facet1!.visible != 0)
				continue;
			if (qh.TRACEmerge - 1 == zzval_(Ztotmerge))
				qhmem.IStracing = qh.IStracing = qh.TRACElevel;
			neighbor = qh_findbestneighbor(facet1, ref dist, ref mindist, ref maxdist);
			qh_mergefacet(facet1, neighbor, ref mindist, ref maxdist, False );
			nummerge++;
			if (qh.PRINTstatistics != 0)
			{
				zinc_(Zflipped);
				wadd_(Wflippedtot, dist);
				wmax_(Wflippedmax, dist);
			}
			qh_merge_degenredundant();
		}
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (merge.facet1!.visible != 0 || merge.facet2!.visible != 0)
			{
			}
			else
				qh_setappend(ref qh.facet_mergeset, merge);
		}
		qh_settempfree(ref othermerges);
		if (nummerge != 0)
			wasmerge = True;
	}


	public static void qh_forcedmerges(ref boolT wasmerge)
	{
		facetT? facet1, facet2;
		mergeT? merge;
		int mergep;
		realT dist1, dist2, mindist1 = 0, mindist2 = 0, maxdist1 = 0, maxdist2 = 0;
		setT? othermerges;
		int nummerge = 0, numflip = 0;

		if (qh.TRACEmerge - 1 == zzval_(Ztotmerge))
			qhmem.IStracing = qh.IStracing = qh.TRACElevel;
		othermerges = qh_settemppop();
		qh.facet_mergeset = qh_settemp(qh.TEMPsize);
		qh_settemppush(othermerges);
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (merge.type != MRGridge)
				continue;
			facet1 = merge.facet1;
			facet2 = merge.facet2;
			while (facet1!.visible != 0)
				facet1 = facet1.f.replace;
			while (facet2!.visible != 0)
				facet2 = facet2.f.replace;
			if (facet1 == facet2)
				continue;
			if (qh_setin(facet2.neighbors, facet1) == 0)
			{
				ivp_message($"qhull internal error (qh_forcedmerges): f{merge.facet1!.id} and f{merge.facet2!.id} had a duplicate ridge but as f{facet1.id} and f{facet2.id} they are no longer neighbors\n");
				qh_errexit2(qh_ERRqhull, facet1, facet2);
			}
			if (qh.TRACEmerge - 1 == zzval_(Ztotmerge))
				qhmem.IStracing = qh.IStracing = qh.TRACElevel;
			dist1 = qh_getdistance(facet1, facet2, ref mindist1, ref maxdist1);
			dist2 = qh_getdistance(facet2, facet1, ref mindist2, ref maxdist2);
			if (dist1 < dist2)
				qh_mergefacet(facet1, facet2, ref mindist1, ref maxdist1, False );
			else
			{
				qh_mergefacet(facet2, facet1, ref mindist2, ref maxdist2, False );
				dist1 = dist2;
				facet1 = facet2;
			}
			if (facet1.flipped != 0)
			{
				zinc_(Zmergeflipdup);
				numflip++;
			}
			else
				nummerge++;
			if (qh.PRINTstatistics != 0)
			{
				zinc_(Zduplicate);
				wadd_(Wduplicatetot, dist1);
				wmax_(Wduplicatemax, dist1);
			}
		}
		merge = null; if (othermerges != null) for (mergep = 0; (merge = (mergeT?)othermerges.e[mergep++].p) != null;)
		{
			if (merge.type == MRGridge)
			{
			}
			else
				qh_setappend(ref qh.facet_mergeset, merge);
		}
		qh_settempfree(ref othermerges);
		if (nummerge != 0)
			wasmerge = True;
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
			if (facet.tested != 0)
				continue;
			facet.visitid = qh.visit_id;
			facet.tested = True;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				neighbor.seen = False;
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			{
				if (ridge.tested != 0 && ridge.nonconvex == 0)
					continue;
				neighbor = otherfacet_(ridge, facet);
				if (neighbor!.seen != 0)
				{
					ridge.tested = True;
					ridge.nonconvex = False;
				}
				else if (neighbor.visitid != qh.visit_id)
				{
					ridge.tested = True;
					ridge.nonconvex = False;
					neighbor.seen = True;
					if (qh_test_appendmerge(facet, neighbor) != 0)
						ridge.nonconvex = True;
				}
			}
		}
		nummerges = qh_setsize(qh.facet_mergeset);
		if (qh.ANGLEmerge != 0)
			qsort(qh.facet_mergeset!, nummerges, qh_compareangle);
		else
			qsort(qh.facet_mergeset!, nummerges, qh_comparemerge);
		if (qh.POSTmerging != 0)
		{
			zadd_(Zmergesettot2, nummerges);
		}
		else
		{
			zadd_(Zmergesettot, nummerges);
			zmax_(Zmergesetmax, nummerges);
		}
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
			facet.tested = True;
			neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid != qh.visit_id)
				{
					if (qh_test_appendmerge(facet, neighbor) != 0)
					{
						ridge = null; if (neighbor.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)neighbor.ridges.e[ridgep++].p) != null;)
						{
							if (facet == otherfacet_(ridge, neighbor))
							{
								ridge.nonconvex = True;
								break;
							}
						}
					}
				}
			}
			ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				ridge.tested = True;
		}
		nummerges = qh_setsize(qh.facet_mergeset);
		if (qh.ANGLEmerge != 0)
			qsort(qh.facet_mergeset!, nummerges, qh_compareangle);
		else
			qsort(qh.facet_mergeset!, nummerges, qh_comparemerge);
		if (qh.POSTmerging != 0)
		{
			zadd_(Zmergeinittot2, nummerges);
		}
		else
		{
			zadd_(Zmergeinittot, nummerges);
			zmax_(Zmergeinitmax, nummerges);
		}
	}


	public static void qh_hashridge(setT? hashtable, int hashsize, ridgeT? ridge, vertexT? oldvertex)
	{
		int hash;
		ridgeT? ridgeA;

		hash = (int)qh_gethash(hashsize, ridge!.vertices, qh.hull_dim - 1, 0, oldvertex);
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
		zinc_(Zhashridge);
		hash = (int)qh_gethash(hashsize, ridge!.vertices, qh.hull_dim - 1, 0, vertex);
		while ((ridgeA = (ridgeT?)SETelem_(hashtable!, hash)) != null)
		{
			if (ridgeA == ridge)
				hashslot = -1;
			else
			{
				zinc_(Zhashridgetest);
				if (qh_setequal_except(ridge.vertices!, vertex, ridgeA.vertices!, oldvertex) != 0)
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
		boolT toporient, mergeridge = False;

		if (facet!.simplicial == 0)
			return;
		facet.simplicial = False;
		neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor == qh_MERGEridge)
				mergeridge = True;
			else
				neighbor.seen = False;
		}
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
			otherfacet_(ridge, facet)!.seen = True;
		neighbor = null; if (facet.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)facet.neighbors.e[0].p,
			neighbor_n = qh_setsize(facet.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)facet.neighbors.e[++neighbor_i].p)
		{
			if (neighbor == qh_MERGEridge)
				continue;
			else if (neighbor!.seen == 0)
			{
				ridge = qh_newridge();
				ridge!.vertices = qh_setnew_delnthsorted(facet.vertices!, qh.hull_dim,
										  neighbor_i, 0);
				toporient = facet.toporient ^ (uint)(neighbor_i & 0x1);
				if (toporient != 0)
				{
					ridge.top = facet;
					ridge.bottom = neighbor;
				}
				else
				{
					ridge.top = neighbor;
					ridge.bottom = facet;
				}
				qh_setappend(ref (facet.ridges), ridge);
				qh_setappend(ref (neighbor.ridges), ridge);
			}
		}
		if (mergeridge != 0)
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
			if (facet.dupridge != 0)
			{
				neighbor = null; if (facet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor == qh_MERGEridge)
					{
						facet.mergeridge = True;
						continue;
					}
					if (neighbor.dupridge != 0
					&& qh_setin(neighbor.neighbors, facet) == 0)
					{
						qh_appendmergeset(facet, neighbor, MRGridge, ref Unsafe.NullRef<realT>());
						facet.mergeridge2 = True;
						facet.mergeridge = True;
						nummerge++;
					}
				}
			}
		}
		if (nummerge == 0)
			return;
		if (facetlist != null) for (facet = facetlist; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.mergeridge != 0 && facet.mergeridge2 == 0)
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
				zinc_(Zdropneighbor);
				qh_setdel(facet.neighbors, neighbor);
				neighborp--;
				qh_setdel(neighbor.neighbors, facet);
				if (qh_setsize(neighbor.neighbors) < qh.hull_dim)
				{
					zinc_(Zdropdegen);
					qh_appendmergeset(neighbor, neighbor, MRGdegen, ref angledegen);
				}
			}
		}
		if (qh_setsize(facet.neighbors) < qh.hull_dim)
		{
			zinc_(Zdropdegen);
			qh_appendmergeset(facet, facet, MRGdegen, ref angledegen);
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
			if (facet1.visible != 0)
				continue;
			facet1.degenerate = False;
			facet1.redundant = False;
			if (qh.TRACEmerge - 1 == zzval_(Ztotmerge))
				qhmem.IStracing = qh.IStracing = qh.TRACElevel;
			if (mergetype == MRGredundant)
			{
				zinc_(Zneighbor);
				while (facet2.visible != 0)
				{
					if (facet2.f.replace == null)
					{
						ivp_message($"qhull internal error (qh_merge_degenredunant): f{facet1.id} redundant but f{facet2.id} has no replacement\n");
						qh_errexit2(qh_ERRqhull, facet1, facet2);
					}
					facet2 = facet2.f.replace!;
				}
				if (facet1 == facet2)
				{
					qh_degen_redundant_facet(facet1);
					continue;
				}
				qh_mergefacet(facet1, facet2, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<realT>(), False );
				nummerges++;
			}
			else
			{
				if ((size = qh_setsize(facet1.neighbors)) == 0)
				{
					zinc_(Zdelfacetdup);
					qh_willdelete(facet1, null);
					vertex = null; if (facet1.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
					{
						qh_setdel(vertex.neighbors, facet1);
						if (SETfirst_(vertex.neighbors!) == null)
						{
							zinc_(Zdegenvertex);
							vertex.deleted = True;
							qh_setappend(ref qh.del_vertices, vertex);
						}
					}
					nummerges++;
				}
				else if (size < qh.hull_dim)
				{
					bestneighbor = qh_findbestneighbor(facet1, ref dist, ref mindist, ref maxdist);
					qh_mergefacet(facet1, bestneighbor, ref mindist, ref maxdist, False );
					nummerges++;
					if (qh.PRINTstatistics != 0)
					{
						zinc_(Zdegen);
						wadd_(Wdegentot, dist);
						wmax_(Wdegenmax, dist);
					}
				}
			}
		}
		return nummerges;
	}

	public static void qh_merge_nonconvex(facetT? facet1, facetT? facet2, mergeType mergetype)
	{
		facetT? bestfacet, bestneighbor, neighbor;
		realT dist = 0, dist2 = 0, mindist = 0, mindist2 = 0, maxdist = 0, maxdist2 = 0;

		if (qh.TRACEmerge - 1 == zzval_(Ztotmerge))
			qhmem.IStracing = qh.IStracing = qh.TRACElevel;
		if (facet1!.newfacet == 0)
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
			qh_mergefacet(bestfacet, bestneighbor, ref mindist, ref maxdist, False );
		}
		else if (qh.AVOIDold != 0 && facet2!.newfacet == 0
		&& ((mindist >= -qh.MAXcoplanar && maxdist <= qh.max_outside)
			 || dist * 1.5 < dist2))
		{
			zinc_(Zavoidold);
			wadd_(Wavoidoldtot, dist);
			wmax_(Wavoidoldmax, dist);
			qh_mergefacet(bestfacet, bestneighbor, ref mindist, ref maxdist, False );
		}
		else
		{
			qh_mergefacet(facet2, neighbor, ref mindist2, ref maxdist2, False );
			dist = dist2;
		}
		if (qh.PRINTstatistics != 0)
		{
			if (mergetype == MRGanglecoplanar)
			{
				zinc_(Zacoplanar);
				wadd_(Wacoplanartot, dist);
				wmax_(Wacoplanarmax, dist);
			}
			else if (mergetype == MRGconcave)
			{
				zinc_(Zconcave);
				wadd_(Wconcavetot, dist);
				wmax_(Wconcavemax, dist);
			}
			else
			{
				zinc_(Zcoplanar);
				wadd_(Wcoplanartot, dist);
				wmax_(Wcoplanarmax, dist);
			}
		}
	}

	public static void qh_mergecycle(facetT? samecycle, facetT? newfacet)
	{
		int traceonce = (int)False, tracerestore = 0;
		vertexT? apex;
		facetT? same;

		if (qh.VERTEXneighbors == 0)
			qh_vertexneighbors();
		zzinc_(Ztotmerge);
		if (qh.REPORTfreq2 != 0 && qh.POSTmerging != 0)
		{
			if (zzval_(Ztotmerge) > qh.mergereport + qh.REPORTfreq2)
				qh_tracemerging();
		}
		if (qh.TRACEmerge == zzval_(Ztotmerge))
			qhmem.IStracing = qh.IStracing = qh.TRACElevel;
		if (newfacet == qh.tracefacet)
		{
			tracerestore = qh.IStracing;
			qh.IStracing = 4;
			ivp_message($"qh_mergecycle: ========= trace merge {zzval_(Ztotmerge)} of samecycle {samecycle!.id} into trace f{newfacet!.id}, furthest is p{qh.furthest_id}\n");
			traceonce = (int)True;
		}
		if (qh.IStracing >= 4)
		{
			ivp_message("  same cycle:");
			for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
				ivp_message($" f{same.id}");
			ivp_message("\n");
		}
		apex = (vertexT?)SETfirst_(samecycle!.vertices!);
		qh_makeridges(newfacet);
		qh_mergecycle_neighbors(samecycle, newfacet);
		qh_mergecycle_ridges(samecycle, newfacet);
		qh_mergecycle_vneighbors(samecycle, newfacet);
		if ((vertexT?)SETfirst_(newfacet!.vertices!) != apex)
			qh_setaddnth(ref newfacet.vertices, 0, apex);
		if (newfacet.newfacet == 0)
			qh_newvertices(newfacet.vertices);
		qh_mergecycle_facets(samecycle, newfacet);
		qh_tracemerge(samecycle, newfacet);
		if (traceonce != 0)
		{
			ivp_message("qh_mergecycle: end of trace facet\n");
			qh.IStracing = tracerestore;
		}
	}

	public static void qh_mergecycle_all(facetT? facetlist, ref boolT wasmerge)
	{
		facetT? facet, same, prev, horizon;
		facetT? samecycle = null, nextfacet, nextsame;
		vertexT? apex, vertex;
		int vertexp;
		int cycles = 0, total = 0, facets, nummerge;

		for (facet = facetlist; facet != null && (nextfacet = facet.next) != null; facet = nextfacet)
		{
			if (facet.normal != null)
				continue;
			if (facet.mergehorizon == 0)
			{
				ivp_message($"qh_mergecycle_all: f{facet.id} without normal\n");
				qh_errexit(qh_ERRqhull, facet, null);
			}
			horizon = (facetT?)SETfirst_(facet.neighbors!);
			if (facet.f.samecycle == facet)
			{
				zinc_(Zonehorizon);
				apex = (vertexT?)SETfirst_(facet.vertices!);
				vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
				{
					if (vertex != apex)
						vertex.delridge = True;
				}
				horizon!.f.newcycle = null;
				qh_mergefacet(facet, horizon, ref Unsafe.NullRef<realT>(), ref Unsafe.NullRef<realT>(), qh_MERGEapex);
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
					if (same.cycledone != 0 || same.visible != 0)
						qh_infiniteloop(same);
					same.cycledone = True;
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
				while (nextfacet != null && nextfacet.cycledone != 0)
					nextfacet = nextfacet.next;
				horizon!.f.newcycle = null;
				qh_mergecycle(samecycle, horizon);
				nummerge = (int)horizon.nummerge + facets;
				if (nummerge > qh_MAXnummerge)
					horizon.nummerge = qh_MAXnummerge;
				else
					horizon.nummerge = (uint)nummerge;
				zzinc_(Zcyclehorizon);
				total += facets;
				zzadd_(Zcyclefacettot, facets);
				zmax_(Zcyclefacetmax, facets);
			}
			cycles++;
		}
		if (cycles != 0)
			wasmerge = True;
	}

	public static void qh_mergecycle_facets(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, next;

		qh_removefacet(newfacet);
		qh_appendfacet(newfacet);
		newfacet!.newfacet = True;
		newfacet.simplicial = False;
		newfacet.newmerge = True;

		for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : next))
		{
			next = same.f.samecycle;
			qh_willdelete(same, newfacet);
		}
		if (newfacet.center != null
			&& qh_setsize(newfacet.vertices) <= qh.hull_dim + qh_MAXnewcentrum)
		{
			qh_memfree(newfacet.center, qh.normal_size);
			newfacet.center = null;
		}
	}

	public static void qh_mergecycle_neighbors(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, neighbor;
		int neighborp;
		int delneighbors = 0, newneighbors = 0;
		uint samevisitid;
		ridgeT? ridge;
		int ridgep;

		samevisitid = ++qh.visit_id;
		for (same = samecycle!.f.samecycle; same != null; same = (same == samecycle ? null : same.f.samecycle))
		{
			if (same.visitid == samevisitid || same.visible != 0)
				qh_infiniteloop(samecycle);
			same.visitid = samevisitid;
		}
		newfacet!.visitid = ++qh.visit_id;
		neighbor = null; if (newfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)newfacet.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.visitid == samevisitid)
			{
				newfacet.neighbors.e[neighborp - 1].p = null;
				delneighbors++;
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
				if (neighbor.simplicial != 0)
				{
					if (neighbor.visitid != qh.visit_id)
					{
						qh_setappend(ref newfacet.neighbors, neighbor);
						qh_setreplace(neighbor.neighbors!, same, newfacet);
						newneighbors++;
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
						newneighbors++;
					}
				}
			}
		}
	}

	public static void qh_mergecycle_ridges(facetT? samecycle, facetT? newfacet)
	{
		facetT? same, neighbor = null;
		int numold = 0, numnew = 0;
		int neighbor_i, neighbor_n;
		uint samevisitid;
		ridgeT? ridge;
		int ridgep;
		boolT toporient;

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
					numold++;
					continue;
				}
				else
				{
					ivp_message($"qhull internal error (qh_mergecycle_ridges): bad ridge r{ridge.id}\n");
					qh_errexit(qh_ERRqhull, null, ridge);
				}
				if (neighbor == newfacet)
				{
					qh_setfree(ref (ridge.vertices));
					numold++;
				}
				else if (neighbor!.visitid == samevisitid)
				{
					qh_setdel(neighbor.ridges, ridge);
					qh_setfree(ref (ridge.vertices));
					numold++;
				}
				else
				{
					qh_setappend(ref newfacet.ridges, ridge);
					numold++;
				}
			}
			if (same.ridges != null)
				qh_settruncate(same.ridges, 0);
			if (same.simplicial == 0)
				continue;
			neighbor = null; if (same.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)same.neighbors.e[0].p,
				neighbor_n = qh_setsize(same.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)same.neighbors.e[++neighbor_i].p)
			{
				if (neighbor!.visitid != samevisitid && neighbor.simplicial != 0)
				{
					ridge = qh_newridge();
					ridge!.vertices = qh_setnew_delnthsorted(same.vertices!, qh.hull_dim,
											  neighbor_i, 0);
					toporient = same.toporient ^ (uint)(neighbor_i & 0x1);
					if (toporient != 0)
					{
						ridge.top = newfacet;
						ridge.bottom = neighbor;
					}
					else
					{
						ridge.top = neighbor;
						ridge.bottom = newfacet;
					}
					qh_setappend(ref (newfacet.ridges), ridge);
					qh_setappend(ref (neighbor.ridges), ridge);
					numnew++;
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
			vertex.delridge = True;
			neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == mergeid)
					vertex.neighbors.e[neighborp - 1].p = null;
			}
			qh_setcompact(vertex.neighbors);
			qh_setappend(ref vertex.neighbors, newfacet);
			if (SETsecond_(vertex.neighbors!) == null)
			{
				zinc_(Zcyclevertex);
				qh_setdelsorted(newfacet.vertices, vertex);
				vertex.deleted = True;
				qh_setappend(ref qh.del_vertices, vertex);
			}
		}
		qh_settempfree(ref vertices);
	}

	public static void qh_mergefacet(facetT? facet1, facetT? facet2, ref realT mindist, ref realT maxdist, boolT mergeapex)
	{
		boolT traceonce = False;
		vertexT? vertex;
		int vertexp;
		int tracerestore = 0, nummerge;

		zzinc_(Ztotmerge);
		if (qh.REPORTfreq2 != 0 && qh.POSTmerging != 0)
		{
			if (zzval_(Ztotmerge) > qh.mergereport + qh.REPORTfreq2)
				qh_tracemerging();
		}
		if (qh.build_cnt >= qh.RERUN)
		{
			if (!Unsafe.IsNullRef(ref mindist) && (-mindist > qh.TRACEdist || maxdist > qh.TRACEdist))
			{
				tracerestore = 0;
				qh.IStracing = qh.TRACElevel;
				traceonce = True;
				ivp_message($"qh_mergefacet: ========= trace wide merge #{zzval_(Ztotmerge)} ({qh_printf_g(fmax_(-mindist, maxdist), 2, 2)}) for f{facet1!.id} into f{facet2!.id}, last point was p{qh.furthest_id}\n");
			}
			else if (facet1 == qh.tracefacet || facet2 == qh.tracefacet)
			{
				tracerestore = qh.IStracing;
				qh.IStracing = 4;
				traceonce = True;
				ivp_message($"qh_mergefacet: ========= trace merge #{zzval_(Ztotmerge)} involving f{qh.tracefacet_id}, furthest is p{qh.furthest_id}\n");
			}
		}
		if (qh.IStracing >= 2)
		{
			realT mergemin = -2;
			realT mergemax = -2;

			if (!Unsafe.IsNullRef(ref mindist))
			{
				mergemin = mindist;
				mergemax = maxdist;
			}
			ivp_message($"qh_mergefacet: #{zzval_(Ztotmerge)} merge f{facet1!.id} into f{facet2!.id}, mindist= {qh_printf_g(mergemin, 2, 2)}, maxdist= {qh_printf_g(mergemax, 2, 2)}\n");
		}
		if (facet1 == facet2 || facet1!.visible != 0 || facet2!.visible != 0)
		{
			ivp_message($"qhull internal error (qh_mergefacet): either f{facet1!.id} and f{facet2!.id} are the same or one is a visible facet\n");
			qh_errexit2(qh_ERRqhull, facet1, facet2);
		}
		if (qh.num_facets - qh.num_visible <= qh.hull_dim + 1)
		{
			ivp_message($"\nqhull precision error: Only {qh.hull_dim + 1} facets remain.  Can not merge another\npair.  The convexity constraints may be too strong.  Reduce the\nmagnitude of 'Cn' or increase the magnitude of 'An'.  For example,\ntry 'C-0.001' instead of 'C-0.1' or 'A-0.999' instead of 'A-0.9'.\n");
			if (qh.hull_dim >= 5 && qh.MERGEexact == 0)
				ivp_message("Option 'Qx' may avoid this problem.\n");
			qh_errexit(qh_ERRinput, null, null);
		}
		if (qh.VERTEXneighbors == 0)
			qh_vertexneighbors();
		qh_makeridges(facet1);
		qh_makeridges(facet2);
		if (!Unsafe.IsNullRef(ref mindist))
		{
			if ((qh.max_outside) < (maxdist)) (qh.max_outside) = (maxdist);
			if ((qh.max_vertex) < (maxdist)) (qh.max_vertex) = (maxdist);
			if ((facet2!.maxoutside) < (maxdist)) (facet2.maxoutside) = (maxdist);
			if ((qh.min_vertex) > (mindist)) (qh.min_vertex) = (mindist);
			if (facet2.keepcentrum == 0
			&& (maxdist > qh.WIDEfacet || mindist < -qh.WIDEfacet))
			{
				facet2.keepcentrum = True;
				zinc_(Zwidefacet);
			}
		}
		nummerge = (int)facet1!.nummerge + (int)facet2!.nummerge + 1;
		if (nummerge >= qh_MAXnummerge)
			facet2.nummerge = qh_MAXnummerge;
		else
			facet2.nummerge = (uint)nummerge;
		facet2.newmerge = True;
		facet2.dupridge = False;
		qh_updatetested(facet1, facet2);
		if (qh.hull_dim > 2 && qh_setsize(facet1.vertices) == qh.hull_dim)
			qh_mergesimplex(facet1, facet2, mergeapex);
		else
		{
			qh.vertex_visit++;
			vertex = null; if (facet2.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet2.vertices.e[vertexp++].p) != null;)
				vertex.visitid = qh.vertex_visit;
			if (qh.hull_dim == 2)
				qh_mergefacet2d(facet1, facet2);
			else
			{
				qh_mergeneighbors(facet1, facet2);
				qh_mergevertices(facet1.vertices, ref facet2.vertices);
			}
			qh_mergeridges(facet1, facet2);
			qh_mergevertex_neighbors(facet1, facet2);
			if (facet2.newfacet == 0)
				qh_newvertices(facet2.vertices);
		}
		if (mergeapex == 0)
			qh_degen_redundant_neighbors(facet2, facet1);
		if (facet2.coplanar != 0 || facet2.newfacet == 0)
		{
			zinc_(Zmergeintohorizon);
		}
		else if (facet1.newfacet == 0 && facet2.newfacet != 0)
		{
			zinc_(Zmergehorizon);
		}
		else
		{
			zinc_(Zmergenew);
		}
		qh_willdelete(facet1, facet2);
		qh_removefacet(facet2);
		qh_appendfacet(facet2);
		facet2.newfacet = True;
		facet2.tested = False;
		qh_tracemerge(facet1, facet2);
		if (traceonce != 0)
		{
			ivp_message("qh_mergefacet: end of wide tracing\n");
			qh.IStracing = tracerestore;
		}
	}


	public static void qh_mergefacet2d(facetT? facet1, facetT? facet2)
	{
		vertexT? vertex1A, vertex1B, vertex2A, vertex2B, vertexA, vertexB;
		facetT? neighbor1A, neighbor1B, neighbor2A, neighbor2B, neighborA, neighborB;

		vertex1A = (vertexT?)SETfirst_(facet1!.vertices!);
		vertex1B = (vertexT?)SETsecond_(facet1.vertices!);
		vertex2A = (vertexT?)SETfirst_(facet2!.vertices!);
		vertex2B = (vertexT?)SETsecond_(facet2.vertices!);
		neighbor1A = (facetT?)SETfirst_(facet1.neighbors!);
		neighbor1B = (facetT?)SETsecond_(facet1.neighbors!);
		neighbor2A = (facetT?)SETfirst_(facet2.neighbors!);
		neighbor2B = (facetT?)SETsecond_(facet2.neighbors!);
		if (vertex1A == vertex2A)
		{
			vertexA = vertex1B;
			vertexB = vertex2B;
			neighborA = neighbor2A;
			neighborB = neighbor1A;
		}
		else if (vertex1A == vertex2B)
		{
			vertexA = vertex1B;
			vertexB = vertex2A;
			neighborA = neighbor2B;
			neighborB = neighbor1A;
		}
		else if (vertex1B == vertex2A)
		{
			vertexA = vertex1A;
			vertexB = vertex2B;
			neighborA = neighbor2A;
			neighborB = neighbor1B;
		}
		else
		{
			vertexA = vertex1A;
			vertexB = vertex2A;
			neighborA = neighbor2B;
			neighborB = neighbor1B;
		}
		if (vertexA!.id > vertexB!.id)
		{
			facet2.vertices!.e[0].p = vertexA;
			facet2.vertices.e[1].p = vertexB;
			if (vertexB == vertex2A)
				facet2.toporient = facet2.toporient != 0 ? False : True;
			facet2.neighbors!.e[0].p = neighborA;
			facet2.neighbors.e[1].p = neighborB;
		}
		else
		{
			facet2.vertices!.e[0].p = vertexB;
			facet2.vertices.e[1].p = vertexA;
			if (vertexB == vertex2B)
				facet2.toporient = facet2.toporient != 0 ? False : True;
			facet2.neighbors!.e[0].p = neighborB;
			facet2.neighbors.e[1].p = neighborA;
		}
		qh_makeridges(neighborB);
		qh_setreplace(neighborB!.neighbors!, facet1, facet2);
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
				if (neighbor.simplicial != 0)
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
				qh_setappend(ref (facet2.neighbors), neighbor);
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
					vertex.delridge = True;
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
			qh_setappend(ref (facet2.ridges), ridge);
		}
	}


	public static void qh_mergesimplex(facetT? facet1, facetT? facet2, boolT mergeapex)
	{
		vertexT? vertex, apex;
		int vertexp;
		ridgeT? ridge;
		int ridgep;
		boolT issubset = False;
		int vertex_i = -1, vertex_n;
		facetT? neighbor, otherfacet;
		int neighborp;

		if (mergeapex != 0)
		{
			if (facet2!.newfacet == 0)
				qh_newvertices(facet2.vertices);
			apex = (vertexT?)SETfirst_(facet1!.vertices!);
			if ((vertexT?)SETfirst_(facet2.vertices!) != apex)
				qh_setaddnth(ref facet2.vertices, 0, apex);
			else
				issubset = True;
		}
		else
		{
			zinc_(Zmergesimplex);
			vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
				vertex.seen = False;
			ridge = null; if (facet1.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
			{
				if (otherfacet_(ridge, facet1) == facet2)
				{
					vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
					{
						vertex.seen = True;
						vertex.delridge = True;
					}
					break;
				}
			}
			vertex = null; if (facet1.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
			{
				if (vertex.seen == 0)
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
					issubset = True;
					break;
				}
			}
			if (issubset == 0)
				qh_setaddnth(ref facet2.vertices, vertex_i, apex);
			if (facet2.newfacet == 0)
				qh_newvertices(facet2.vertices);
			else if (apex!.newlist == 0)
			{
				qh_removevertex(apex);
				qh_appendvertex(apex);
			}
		}
		vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
		{
			if (vertex == apex && issubset == 0)
				qh_setreplace(vertex.neighbors!, facet1, facet2);
			else
			{
				qh_setdel(vertex.neighbors, facet1);
				if (SETsecond_(vertex.neighbors!) == null)
					qh_mergevertex_del(vertex, facet1, facet2);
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
				qh_setfree(ref (ridge.vertices));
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
					if (otherfacet.simplicial != 0)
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

	public static void qh_mergevertex_del(vertexT? vertex, facetT? facet1, facetT? facet2)
	{

		zinc_(Zmergevertex);
		qh_setdelsorted(facet2!.vertices, vertex);
		vertex!.deleted = True;
		qh_setappend(ref qh.del_vertices, vertex);
	}

	public static void qh_mergevertex_neighbors(facetT? facet1, facetT? facet2)
	{
		vertexT? vertex;
		int vertexp;

		if (qh.tracevertex != null)
		{
			ivp_message($"qh_mergevertex_neighbors: of f{facet1!.id} and f{facet2!.id} at furthest p{qh.furthest_id} f0= {qh.tracevertex.neighbors!.e[0].p}\n");
		}
		vertex = null; if (facet1!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet1.vertices.e[vertexp++].p) != null;)
		{
			if (vertex.visitid != qh.vertex_visit)
				qh_setreplace(vertex.neighbors!, facet1, facet2);
			else
			{
				qh_setdel(vertex.neighbors, facet1);
				if (SETsecond_(vertex.neighbors!) == null)
					qh_mergevertex_del(vertex, facet1, facet2);
			}
		}
	}


	public static void qh_mergevertices(setT? vertices1, ref setT? vertices2)
	{
		int newsize = qh_setsize(vertices1) + qh_setsize(vertices2) - qh.hull_dim + 1;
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
			qh_errexit(qh_ERRqhull, null, null);
		}
		qh_setfree(ref vertices2);
		vertices2 = mergedvertices;
		qh_settemppop();
	}


	public static setT? qh_neighbor_intersections(vertexT? vertex)
	{
		facetT? neighbor, neighborA, neighborB;
		int neighborp;
		setT? intersect;
		int neighbor_i, neighbor_n;

		neighbor = null; if (vertex!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
		{
			if (neighbor.simplicial != 0)
				return null;
		}
		neighborA = (facetT?)SETfirst_(vertex.neighbors!);
		neighborB = (facetT?)SETsecond_(vertex.neighbors!);
		zinc_(Zintersectnum);
		if (neighborA == null)
			return null;
		if (neighborB == null)
			intersect = qh_setcopy(neighborA.vertices!, 0);
		else
			intersect = qh_vertexintersect_new(neighborA.vertices, neighborB.vertices);
		qh_settemppush(intersect);
		qh_setdelsorted(intersect, vertex);
		neighbor = null; if (vertex.neighbors != null) for (neighbor_i = 0, neighbor = (facetT?)vertex.neighbors.e[0].p,
			neighbor_n = qh_setsize(vertex.neighbors); neighbor_i < neighbor_n; neighbor = (facetT?)vertex.neighbors.e[++neighbor_i].p)
		{
			if (neighbor_i >= 2)
			{
				zinc_(Zintersectnum);
				qh_vertexintersect(ref intersect, neighbor!.vertices);
				if (SETfirst_(intersect!) == null)
				{
					zinc_(Zintersectfail);
					qh_settempfree(ref intersect);
					return null;
				}
			}
		}
		return intersect;
	}

	public static void qh_newvertices(setT? vertices)
	{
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
	}

	public static boolT qh_reducevertices()
	{
		int numshare = 0, numrename = 0;
		boolT degenredun = False;
		facetT? newfacet;
		vertexT? vertex;
		int vertexp;

		if (qh.hull_dim == 2)
			return False;
		if (qh_merge_degenredundant() != 0)
			degenredun = True;
	LABELrestart:
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (newfacet.newmerge != 0)
			{
				if (qh.MERGEvertices == 0)
					newfacet.newmerge = False;
				qh_remove_extravertices(newfacet);
			}
		}
		if (qh.MERGEvertices == 0)
			return False;
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			if (newfacet.newmerge != 0)
			{
				newfacet.newmerge = False;
				vertex = null; if (newfacet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)newfacet.vertices.e[vertexp++].p) != null;)
				{
					if (vertex.delridge != 0)
					{
						if (qh_rename_sharedvertex(vertex, newfacet) != null)
						{
							numshare++;
							vertexp--;
						}
					}
				}
			}
		}
		for (vertex = qh.newvertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
		{
			if (vertex.delridge != 0 && vertex.deleted == 0)
			{
				vertex.delridge = False;
				if (qh.hull_dim >= 4 && qh_redundant_vertex(vertex) != null)
				{
					numrename++;
					if (qh_merge_degenredundant() != 0)
					{
						degenredun = True;
						goto LABELrestart;
					}
				}
			}
		}
		return degenredun;
	}

	public static vertexT? qh_redundant_vertex(vertexT? vertex)
	{
		vertexT? newvertex = null;
		setT? vertices, ridges;

		if ((vertices = qh_neighbor_intersections(vertex)) != null)
		{
			ridges = qh_vertexridges(vertex);
			if ((newvertex = qh_find_newvertex(vertex, vertices, ridges)) != null)
				qh_renamevertex(vertex, newvertex, ridges, null, null);
			qh_settempfree(ref ridges);
			qh_settempfree(ref vertices);
		}
		return newvertex;
	}

	public static boolT qh_remove_extravertices(facetT? facet)
	{
		ridgeT? ridge;
		int ridgep;
		vertexT? vertex;
		int vertexp;
		boolT foundrem = False;

		vertex = null; if (facet!.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
			vertex.seen = False;
		ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
		{
			vertex = null; if (ridge.vertices != null) for (vertexp = 0; (vertex = (vertexT?)ridge.vertices.e[vertexp++].p) != null;)
				vertex.seen = True;
		}
		vertex = null; if (facet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)facet.vertices.e[vertexp++].p) != null;)
		{
			if (vertex.seen == 0)
			{
				foundrem = True;
				zinc_(Zremvertex);
				qh_setdelsorted(facet.vertices, vertex);
				qh_setdel(vertex.neighbors, facet);
				if (qh_setsize(vertex.neighbors) == 0)
				{
					vertex.deleted = True;
					qh_setappend(ref qh.del_vertices, vertex);
					zinc_(Zremvertexdel);
				}
				vertexp--;
			}
		}
		return foundrem;
	}

	public static vertexT? qh_rename_sharedvertex(vertexT? vertex, facetT? facet)
	{
		facetT? neighbor, neighborA = null;
		int neighborp;
		setT? vertices, ridges;
		vertexT? newvertex;

		if (qh_setsize(vertex!.neighbors) == 2)
		{
			neighborA = (facetT?)SETfirst_(vertex.neighbors!);
			if (neighborA == facet)
				neighborA = (facetT?)SETsecond_(vertex.neighbors!);
		}
		else if (qh.hull_dim == 3)
			return null;
		else
		{
			qh.visit_id++;
			neighbor = null; if (facet!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)facet.neighbors.e[neighborp++].p) != null;)
				neighbor.visitid = qh.visit_id;
			neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == qh.visit_id)
				{
					if (neighborA != null)
						return null;
					neighborA = neighbor;
				}
			}
			if (neighborA == null)
			{
				ivp_message($"qhull internal error (qh_rename_sharedvertex): v{vertex.id}'s neighbors not in f{facet.id}\n");
				qh_errexit(qh_ERRqhull, null, null);
			}
		}
		ridges = qh_settemp(qh.TEMPsize);
		neighborA!.visitid = ++qh.visit_id;
		qh_vertexridges_facet(vertex, facet, ref ridges);
		zinc_(Zintersectnum);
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
				zinc_(Zdelridge);
				if (ridge.nonconvex != 0)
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
		boolT istrace = False;

		if (qh.IStracing >= 2 || oldvertex!.id == qh.tracevertex_id ||
			newvertex!.id == qh.tracevertex_id)
			istrace = True;
		ridge = null; if (ridges != null) for (ridgep = 0; (ridge = (ridgeT?)ridges.e[ridgep++].p) != null;)
			qh_renameridgevertex(ridge, oldvertex, newvertex);
		if (oldfacet == null)
		{
			zinc_(Zrenameall);
			if (istrace != 0)
				ivp_message($"qh_renamevertex: renamed v{oldvertex!.id} to v{newvertex!.id} in several facets\n");
			neighbor = null; if (oldvertex!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)oldvertex.neighbors.e[neighborp++].p) != null;)
			{
				qh_maydropneighbor(neighbor);
				qh_setdelsorted(neighbor.vertices, oldvertex);
				if (qh_remove_extravertices(neighbor) != 0)
					neighborp--;
			}
			if (oldvertex.deleted == 0)
			{
				oldvertex.deleted = True;
				qh_setappend(ref qh.del_vertices, oldvertex);
			}
		}
		else if (qh_setsize(oldvertex!.neighbors) == 2)
		{
			zinc_(Zrenameshare);
			if (istrace != 0)
				ivp_message($"qh_renamevertex: renamed v{oldvertex.id} to v{newvertex!.id} in oldfacet f{oldfacet.id}\n");
			neighbor = null; if (oldvertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)oldvertex.neighbors.e[neighborp++].p) != null;)
				qh_setdelsorted(neighbor.vertices, oldvertex);
			oldvertex.deleted = True;
			qh_setappend(ref qh.del_vertices, oldvertex);
		}
		else
		{
			zinc_(Zrenamepinch);
			if (istrace != 0 || qh.IStracing != 0)
				ivp_message($"qh_renamevertex: renamed pinched v{oldvertex.id} to v{newvertex!.id} between f{oldfacet.id} and f{neighborA!.id}\n");
			qh_setdelsorted(oldfacet.vertices, oldvertex);
			qh_setdel(oldvertex.neighbors, oldfacet);
			qh_remove_extravertices(neighborA);
		}
	}


	public static boolT qh_test_appendmerge(facetT? facet, facetT? neighbor)
	{
		realT dist = 0, dist2 = -REALmax, angle = -REALmax;
		boolT isconcave = False, iscoplanar = False, okangle = False;

		if (qh.SKIPconvex != 0 && qh.POSTmerging == 0)
			return False;
		if ((qh.MERGEexact == 0 || qh.POSTmerging != 0) && qh.cos_max < REALmax / 2)
		{
			angle = qh_getangle(facet!.normal, neighbor!.normal);
			zinc_(Zangletests);
			if (angle > qh.cos_max)
			{
				zinc_(Zcoplanarangle);
				qh_appendmergeset(facet, neighbor, MRGanglecoplanar, ref angle);
				return True;
			}
			else
				okangle = True;
		}
		if (facet!.center == null)
			facet.center = qh_getcentrum(facet);
		zzinc_(Zcentrumtests);
		qh_distplane(facet.center, neighbor, ref dist);
		if (dist > qh.centrum_radius)
			isconcave = True;
		else
		{
			if (dist > -qh.centrum_radius)
				iscoplanar = True;
			if (neighbor!.center == null)
				neighbor.center = qh_getcentrum(neighbor);
			zzinc_(Zcentrumtests);
			qh_distplane(neighbor.center, facet, ref dist2);
			if (dist2 > qh.centrum_radius)
				isconcave = True;
			else if (iscoplanar == 0 && dist2 > -qh.centrum_radius)
				iscoplanar = True;
		}
		if (isconcave == 0 && (iscoplanar == 0 || (qh.MERGEexact != 0 && qh.POSTmerging == 0)))
			return False;
		if (okangle == 0 && qh.ANGLEmerge != 0)
		{
			angle = qh_getangle(facet.normal, neighbor!.normal);
			zinc_(Zangletests);
		}
		if (isconcave != 0)
		{
			zinc_(Zconcaveridge);
			if (qh.ANGLEmerge != 0)
				angle += qh_ANGLEconcave + 0.5;
			qh_appendmergeset(facet, neighbor, MRGconcave, ref angle);
		}
		else
		{
			zinc_(Zcoplanarcentrum);
			qh_appendmergeset(facet, neighbor, MRGcoplanar, ref angle);
		}
		return True;
	}

	public static boolT qh_test_vneighbors( )
	{
		facetT? newfacet, neighbor;
		int neighborp;
		vertexT? vertex;
		int vertexp;
		int nummerges = 0;

		if (qh.VERTEXneighbors == 0)
			qh_vertexneighbors();
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			newfacet.seen = False;
		for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
		{
			newfacet.seen = True;
			newfacet.visitid = qh.visit_id++;
			neighbor = null; if (newfacet.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)newfacet.neighbors.e[neighborp++].p) != null;)
				newfacet.visitid = qh.visit_id;
			vertex = null; if (newfacet.vertices != null) for (vertexp = 0; (vertex = (vertexT?)newfacet.vertices.e[vertexp++].p) != null;)
			{
				neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
				{
					if (neighbor.seen != 0 || neighbor.visitid == qh.visit_id)
						continue;
					if (qh_test_appendmerge(newfacet, neighbor) != 0)
						nummerges++;
				}
			}
		}
		zadd_(Ztestvneighbor, nummerges);
		return (nummerges > 0) ? True : False;
	}

	public static void qh_tracemerge(facetT? facet1, facetT? facet2)
	{
		boolT waserror = False;

		if (facet2 == qh.tracefacet || (qh.tracevertex != null && qh.tracevertex.newlist != 0))
		{
			ivp_message($"qh_tracemerge: trace facet and vertex after merge of f{facet1!.id} and f{facet2!.id}, furthest p{qh.furthest_id}\n");
		}
		if (qh.tracevertex != null)
		{
			if (qh.tracevertex.deleted != 0)
				ivp_message($"qh_tracemerge: trace vertex deleted at furthest p{qh.furthest_id}\n");
			else
				qh_checkvertex(qh.tracevertex);
		}
		if (qh.tracefacet != null)
		{
			qh_checkfacet(qh.tracefacet, True, ref waserror);
			if (waserror != 0)
				qh_errexit(qh_ERRqhull, qh.tracefacet, null);
		}
		if (qh.CHECKfrequently != 0 || qh.IStracing >= 4)
		{
			qh_checkfacet(facet2, True, ref waserror);
			if (waserror != 0)
				qh_errexit(qh_ERRqhull, null, null);
		}
	}

	public static void qh_tracemerging()
	{
		realT cpu;
		int total;

		DateTime tp;

		qh.mergereport = zzval_(Ztotmerge);
		tp = DateTime.Now;
		cpu = qh_CPUclock;
		cpu /= qh_SECticks;
		total = zzval_(Ztotmerge) - zzval_(Zcyclehorizon) + zzval_(Zcyclefacettot);
		ivp_message($"\nAt {tp.Hour}:{tp.Minute}:{tp.Second} & {qh_printf_g(cpu, 2, 5)} CPU secs, qhull has merged {total} facets.  The hull\n  contains {qh.num_facets - qh.num_visible} facets and {qh.num_vertices - qh_setsize(qh.del_vertices)} vertices.\n");
	}

	public static void qh_updatetested(facetT? facet1, facetT? facet2)
	{
		ridgeT? ridge;
		int ridgep;
		int size;

		facet2!.tested = False;
		ridge = null; if (facet1!.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet1.ridges.e[ridgep++].p) != null;)
			ridge.tested = False;
		if (facet2.center == null)
			return;
		size = qh_setsize(facet2.vertices);
		if (facet2.keepcentrum == 0)
		{
			if (size > qh.hull_dim + qh_MAXnewcentrum)
			{
				facet2.keepcentrum = True;
				zinc_(Zwidevertices);
			}
		}
		else if (size <= qh.hull_dim + qh_MAXnewcentrum)
		{
			if (size == qh.hull_dim || qh.POSTmerging != 0)
				facet2.keepcentrum = False;
		}
		if (facet2.keepcentrum == 0)
		{
			qh_memfree(facet2.center, qh.normal_size);
			facet2.center = null;
			ridge = null; if (facet2.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet2.ridges.e[ridgep++].p) != null;)
				ridge.tested = False;
		}
	}

	public static setT? qh_vertexridges(vertexT? vertex)
	{
		facetT? neighbor;
		int neighborp;
		setT? ridges = qh_settemp(qh.TEMPsize);
		int size;

		qh.visit_id++;
		neighbor = null; if (vertex!.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
			neighbor.visitid = qh.visit_id;
		neighbor = null; if (vertex.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)vertex.neighbors.e[neighborp++].p) != null;)
		{
			if (vertex.neighbors.e[neighborp].p != null)
				qh_vertexridges_facet(vertex, neighbor, ref ridges);
		}
		if (qh.PRINTstatistics != 0 || qh.IStracing != 0)
		{
			size = qh_setsize(ridges);
			zinc_(Zvertexridge);
			zadd_(Zvertexridgetot, size);
			zmax_(Zvertexridgemax, size);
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
			&& qh_setin(ridge.vertices, vertex) != 0)
				qh_setappend(ref ridges, ridge);
		}
		facet.visitid = qh.visit_id - 1;
	}

	public static void qh_willdelete(facetT? facet, facetT? replace)
	{

		qh_removefacet(facet);
		qh_prependfacet(facet, ref qh.visible_list);
		qh.num_visible++;
		facet!.visible = True;
		facet.f.replace = replace;
	}
}
