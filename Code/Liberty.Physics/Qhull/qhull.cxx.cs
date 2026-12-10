using System;
using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static unsafe partial class qhull
{

	public static void qh_qhull()
	{
		int numoutside = 0;

		qh.hulltime = qh_CPUclock;
		if (qh.RERUN != 0 || qh.JOGGLEmax < REALmax / 2)
			qh_build_withrestart();
		else
		{
			qh_initbuild();
			qh_buildhull();
		}
		if (qh.STOPpoint == 0 && qh.STOPcone == 0)
		{
			if (qh.ZEROall_ok != 0 && qh.TESTvneighbors == 0 && qh.MERGEexact != 0)
				qh_checkzero(qh_ALL);
			if (qh.ZEROall_ok != 0 && qh.TESTvneighbors == 0 && qh.WAScoplanar == 0)
			{
			}
			else
			{
				if (qh.MERGEexact != 0 || (qh.hull_dim > qh_DIMreduceBuild && qh.PREmerge != 0))
					qh_postmerge("First post-merge", qh.premerge_centrum, qh.premerge_cos,
						 (qh.POSTmerge != 0 ? False : qh.TESTvneighbors));
				else if (qh.POSTmerge == 0 && qh.TESTvneighbors != 0)
					qh_postmerge("For testing vertex neighbors", qh.premerge_centrum,
						 qh.premerge_cos, True);
				if (qh.POSTmerge != 0)
					qh_postmerge("For post-merging", qh.postmerge_centrum,
						 qh.postmerge_cos, qh.TESTvneighbors);
				if (qh.visible_list == qh.facet_list)
				{
					qh.findbestnew = True;
					qh_partitionvisible( False , ref numoutside);
					qh.findbestnew = False;
					qh_deletevisible( );
					qh_resetlists(False );
				}
				if (qh.DOcheckmax != 0)
				{
					if (qh.REPORTfreq != 0)
					{
						qh_buildtracing(null, null);
						ivp_message("\nTesting all coplanar points.\n");
					}
					qh_check_maxout();
				}
			}
		}
		if (qh.KEEPnearinside != 0 && qh.maxoutdone == 0)
			qh_nearcoplanar();
		if (qh_setsize(qhmem.tempstack) != 0)
		{
			ivp_message($"qhull internal error (qh_qhull): temporary sets not empty ({qh_setsize(qhmem.tempstack)})\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		qh.hulltime = (uint)qh_CPUclock - qh.hulltime;
		qh.QHULLfinished = True;
	}

	public static boolT qh_addpoint(pointT* furthest, facetT? facet, boolT checkdist)
	{
		int goodvisible = 0, goodhorizon = 0;
		vertexT? vertex;
		facetT? newfacet;
		realT dist = 0, newbalance, pbalance;
		boolT isoutside = False;
		int numpart = 0, numpoints = 0, numnew, firstnew;

		qh.maxoutdone = False;
		if (qh_pointid(furthest) == -1)
			qh_setappend(ref qh.other_points, qh_pointelem(furthest));
		if (facet == null)
		{
			ivp_message("qh_addpoint: NULL facet.  Use qh_findbestfacet\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
		if (checkdist != 0)
		{
			facet = qh_findbest(furthest, facet, False , False, False ,
					ref dist, ref isoutside, ref numpart);
			zzadd_(Zpartition, numpart);
			if (isoutside == 0)
			{
				zinc_(Znotmax);
				facet!.notfurthest = True;
				qh_partitioncoplanar(furthest, facet, ref dist);
				return True;
			}
		}
		qh_buildtracing(furthest, facet);
		if (qh.STOPpoint < 0 && qh.furthest_id == -qh.STOPpoint - 1)
		{
			facet!.notfurthest = True;
			return False;
		}
		qh_findhorizon(furthest, facet, ref goodvisible, ref goodhorizon);
		if (qh.ONLYgood != 0 && (goodvisible + goodhorizon) == 0 && qh.GOODclosest == null)
		{
			zinc_(Znotgood);
			facet!.notfurthest = True;
			qh_resetlists(False );
			return True;
		}
		zzinc_(Zprocessed);
		firstnew = (int)qh.facet_id;
		vertex = qh_makenewfacets(furthest );
		qh_makenewplanes( );
		numnew = (int)(qh.facet_id - (uint)firstnew);
		newbalance = numnew - (realT)(qh.num_facets - qh.num_visible)
					 * qh.hull_dim / qh.num_vertices;
		wadd_(Wnewbalance, newbalance);
		wadd_(Wnewbalance2, newbalance * newbalance);
		if (qh.ONLYgood != 0
		&& qh_findgood(qh.newfacet_list, goodhorizon) == 0 && qh.GOODclosest == null)
		{
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
				qh_delfacet(newfacet);
			qh_delvertex(vertex);
			qh_resetlists(True );
			zinc_(Znotgoodnew);
			facet!.notfurthest = True;
			return True;
		}
		if (qh.ONLYgood != 0)
			qh_attachnewfacets( );
		qh_matchnewfacets();
		qh_updatevertices();
		if (qh.STOPcone != 0 && qh.furthest_id == qh.STOPcone - 1)
		{
			facet!.notfurthest = True;
			return False;
		}
		if (qh.PREmerge != 0 || qh.MERGEexact != 0)
		{
			qh_premerge(vertex, qh.premerge_centrum, qh.premerge_cos);
			if (zzval_(Ztotmerge) > qh_USEfindbestnew)
				qh.findbestnew = True;
			else
			{
				for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
				{
					if (newfacet.simplicial == 0)
					{
						qh.findbestnew = True;
						break;
					}
				}
			}
		}
		else if (qh.BESToutside != 0)
			qh.findbestnew = True;
		qh_partitionvisible( False , ref numpoints);
		qh.findbestnew = False;
		qh.findbest_notsharp = False;
		zinc_(Zpbalance);
		pbalance = numpoints - (realT)qh.hull_dim
					* (qh.num_points - qh.num_vertices) / qh.num_vertices;
		wadd_(Wpbalance, pbalance);
		wadd_(Wpbalance2, pbalance * pbalance);
		qh_deletevisible( );
		zmax_(Zmaxvertex, qh.num_vertices);
		qh.NEWfacets = False;
		if (qh.CHECKfrequently != 0)
		{
			if (qh.num_facets < 50)
				qh_checkpolygon(qh.facet_list);
			else
				qh_checkpolygon(qh.newfacet_list);
		}
		if (qh.STOPpoint > 0 && qh.furthest_id == qh.STOPpoint - 1)
			return False;
		qh_resetlists(True );
		if (qh.hull_dim > 3 && qh.TRACEpoint == qh_pointid(furthest))
		{
			qh.IStracing = 0;
			qhmem.IStracing = 0;
		}
		return True;
	}
}

public static unsafe partial class qhull_a
{
	public static void qh_build_withrestart()
	{
		int restart = 0;

		qh.ALLOWrestart = True;
		while (True != 0)
		{
			try
			{
				if (restart != 0)
				{
					zzinc_(Zretry);
					wmax_(Wretrymax, qh.JOGGLEmax);
					qh.ERREXITcalled = False;
					qh.STOPcone = (int)True;
				}
				if (qh.RERUN == 0 && qh.JOGGLEmax < REALmax / 2)
				{
					if (qh.build_cnt > qh_JOGGLEmaxretry)
					{
						qh_errexit(qh_ERRqhull, null, null);
					}
					if (qh.build_cnt != 0 && restart == 0)
						break;
				}
				else if (qh.build_cnt != 0 && qh.build_cnt >= qh.RERUN)
					break;
				qh.STOPcone = (int)False;
				qh_freebuild(True);
				qh.build_cnt++;
				if (qh.qhull_optionsiz == 0)
					qh.qhull_optionsiz = qh.qhull_options.Length;
				else
				{
					if (qh.qhull_options.Length > qh.qhull_optionsiz)
						qh.qhull_options = qh.qhull_options.Substring(0, qh.qhull_optionsiz);
					qh.qhull_optionlen = 80;
				}
				qh_option("_run", qh.build_cnt, null);
				if (qh.build_cnt == qh.RERUN)
				{
					qh.IStracing = qh.TRACElastrun;
					if (qh.TRACEpoint != -1 || qh.TRACEdist < REALmax / 2 || qh.TRACEmerge != 0)
					{
						qh.TRACElevel = (qh.IStracing != 0 ? qh.IStracing : 3);
						qh.IStracing = 0;
					}
					qhmem.IStracing = qh.IStracing;
				}
				if (qh.JOGGLEmax < REALmax / 2)
					qh_joggleinput();
				qh_initbuild();
				qh_buildhull();
				if (qh.JOGGLEmax < REALmax / 2 && qh.MERGING == 0)
					qh_checkconvex(qh.facet_list, qh_ALGORITHMfault);
				restart = 0;
			}
			catch (qh_longjmp jump) when (jump.env == qh.restartexit)
			{
				restart = jump.value;
			}
		}
		qh.ALLOWrestart = False;
	}

	public static void qh_buildhull()
	{
		facetT? facet = null;
		pointT* furthest;
		vertexT? vertex;
		int id;

		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.visible != 0 || facet.newfacet != 0)
			{
				ivp_message($"qhull internal error (qh_buildhull): visible or new facet f{facet.id} in facet list\n");
				qh_errexit(qh_ERRqhull, facet, null);
			}
		}
		for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
		{
			if (vertex.newlist != 0)
			{
				ivp_message($"qhull internal error (qh_buildhull): new vertex f{vertex.id} in vertex list\n");
				qh_errexit(qh_ERRqhull, null, null);
			}
			id = qh_pointid(vertex.point);
			if ((qh.STOPpoint > 0 && id == qh.STOPpoint - 1) ||
				(qh.STOPpoint < 0 && id == -qh.STOPpoint - 1) ||
				(qh.STOPcone > 0 && id == qh.STOPcone - 1))
			{
				return;
			}
		}
		qh.facet_next = qh.facet_list;
		while ((furthest = qh_nextfurthest(ref facet)) != null)
		{
			qh.num_outside--;
			if (qh_addpoint(furthest, facet, qh.ONLYmax) == 0)
				break;
		}
		if (qh.NARROWhull != 0)
			qh_outcoplanar(  );
		if (qh.num_outside != 0 && furthest == null)
		{
			ivp_message($"qhull internal error (qh_buildhull): {qh.num_outside} outside points were never processed.\n");
			qh_errexit(qh_ERRqhull, null, null);
		}
	}

	public static void qh_buildtracing(pointT* furthest, facetT? facet)
	{
		realT dist = 0;
		float cpu;
		int total, furthestid;
		DateTime tp;
		vertexT? vertex;

		qh.old_randomdist = qh.RANDOMdist;
		qh.RANDOMdist = False;
		if (furthest == null)
		{
			tp = DateTime.Now;
			cpu = (uint)qh_CPUclock - qh.hulltime;
			cpu /= qh_SECticks;
			total = zzval_(Ztotmerge) - zzval_(Zcyclehorizon) + zzval_(Zcyclefacettot);
			ivp_message($"\nAt {tp.Hour:00}:{tp.Minute:00}:{tp.Second:00} & {qh_printf_g(cpu, 2, 5)} CPU secs, qhull has created {qh.facet_id - 1} facets and merged {total}.\n" +
				$" The current hull contains {qh.num_facets} facets and {qh.num_vertices} vertices.  Last point was p{qh.furthest_id}\n");
			return;
		}
		furthestid = qh_pointid(furthest);
		if (qh.TRACEpoint == furthestid)
		{
			qh.IStracing = qh.TRACElevel;
			qhmem.IStracing = qh.TRACElevel;
		}
		if (qh.REPORTfreq != 0 && (qh.facet_id - 1 > qh.lastreport + (uint)qh.REPORTfreq))
		{
			qh.lastreport = qh.facet_id - 1;
			tp = DateTime.Now;
			cpu = (uint)qh_CPUclock - qh.hulltime;
			cpu /= qh_SECticks;
			total = zzval_(Ztotmerge) - zzval_(Zcyclehorizon) + zzval_(Zcyclefacettot);
			zinc_(Zdistio);
			qh_distplane(furthest, facet, ref dist);
			ivp_message($"\nAt {tp.Hour:00}:{tp.Minute:00}:{tp.Second:00} & {qh_printf_g(cpu, 2, 5)} CPU secs, qhull has created {qh.facet_id - 1} facets and merged {total}.\n" +
				$" The current hull contains {qh.num_facets} facets and {qh.num_vertices} vertices.  There are {qh.num_outside + 1}\n" +
				$" outside points.  Next is point p{furthestid} (v{qh.vertex_id}), {qh_printf_g(dist, 2, 2)} above f{getid_(facet)}.\n");
		}
		else if (qh.IStracing >= 1)
		{
			cpu = (uint)qh_CPUclock - qh.hulltime;
			cpu /= qh_SECticks;
			qh_distplane(furthest, facet, ref dist);
			ivp_message($"qh_addpoint: add p{furthestid} (v{qh.vertex_id}) to hull of {qh.num_facets} facets ({qh_printf_g(dist, 2, 2)} above f{getid_(facet)}) and {qh.num_outside + 1} outside at {qh_printf_g(cpu, 4, 4)} CPU secs.  Previous was p{qh.furthest_id}.\n");
		}
		if (qh.visit_id > (uint)int.MaxValue)
		{
			qh.visit_id = 0;
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
				facet.visitid = qh.visit_id;
		}
		if (qh.vertex_visit > (uint)int.MaxValue)
		{
			qh.vertex_visit = 0;
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				vertex.visitid = qh.vertex_visit;
		}
		qh.furthest_id = furthestid;
		qh.RANDOMdist = qh.old_randomdist;
	}

	public static void qh_errexit2(int exitcode, facetT? facet, facetT? otherfacet)
	{
		qh_errexit(exitcode, null, null);
	}

	public static void qh_findhorizon(pointT* point, facetT? facet, ref int goodvisible, ref int goodhorizon)
	{
		facetT? neighbor, visible;
		int neighborp;
		int numhorizon = 0, coplanar = 0;
		realT dist = 0;

		goodvisible = goodhorizon = 0;
		zinc_(Ztotvisible);
		qh_removefacet(facet);
		qh_appendfacet(facet);
		qh.num_visible = 1;
		if (facet!.good != 0)
			(goodvisible)++;
		qh.visible_list = facet;
		facet.visible = True;
		facet.f.replace = null;
		qh.visit_id++;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			visible.visitid = qh.visit_id;
			neighbor = null; if (visible.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)visible.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == qh.visit_id)
					continue;
				neighbor.visitid = qh.visit_id;
				zzinc_(Znumvisibility);
				qh_distplane(point, neighbor, ref dist);
				if (dist > qh.MINvisible)
				{
					zinc_(Ztotvisible);
					qh_removefacet(neighbor);
					qh_appendfacet(neighbor);
					neighbor.visible = True;
					neighbor.f.replace = null;
					qh.num_visible++;
					if (neighbor.good != 0)
						(goodvisible)++;
				}
				else
				{
					if (dist > -qh.MAXcoplanar)
					{
						neighbor.coplanar = True;
						zzinc_(Zcoplanarhorizon);
						qh_precision("coplanar horizon");
						coplanar++;
						if (qh.MERGING != 0)
						{
							if (dist > 0)
							{
								if ((qh.max_outside) < (dist)) (qh.max_outside) = (dist);
								if ((qh.max_vertex) < (dist)) (qh.max_vertex) = (dist);
								if ((neighbor.maxoutside) < (dist)) (neighbor.maxoutside) = (dist);
							}
							else
								if ((qh.min_vertex) > (dist)) (qh.min_vertex) = (dist);
						}
					}
					else
						neighbor.coplanar = False;
					zinc_(Ztothorizon);
					numhorizon++;
					if (neighbor.good != 0)
						(goodhorizon)++;
				}
			}
		}
		if (numhorizon == 0)
		{
			qh_precision("empty horizon");
			qh_errexit(qh_ERRprec, null, null);
		}
	}

	public static pointT* qh_nextfurthest(ref facetT? visible)
	{
		facetT? facet;
		int size, index;
		realT randr, dist;
		pointT* furthest;

		while ((facet = qh.facet_next) != qh.facet_tail)
		{
			if (facet!.outsideset == null)
			{
				qh.facet_next = facet.next;
				continue;
			}
			size = SETreturnsize_(facet.outsideset);
			if (size == 0)
			{
				qh_setfree(ref facet.outsideset);
				qh.facet_next = facet.next;
				continue;
			}
			if (qh.NARROWhull != 0)
			{
				if (facet.notfurthest != 0)
					qh_furthestout(facet);
				furthest = qh_elempoint(qh_setlast(facet.outsideset));
				dist = facet.furthestdist;
				if (dist < qh.MINoutside)
				{
					qh.facet_next = facet.next;
					continue;
				}
			}
			if (qh.RANDOMoutside == 0 && qh.VIRTUALmemory == 0)
			{
				if (qh.PICKfurthest != 0)
				{
					qh_furthestnext( );
					facet = qh.facet_next;
				}
				visible = facet;
				return (qh_elempoint(qh_setdellast(facet!.outsideset)));
			}
			if (qh.RANDOMoutside != 0)
			{
				int outcoplanar = 0;
				if (qh.NARROWhull != 0)
				{
					for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
					{
						if (facet == qh.facet_next)
							break;
						if (facet.outsideset != null)
							outcoplanar += qh_setsize(facet.outsideset);
					}
				}
				randr = qh_RANDOMint;
				randr = randr / (qh_RANDOMmax + 1);
				index = ToInt(floor((qh.num_outside - outcoplanar) * randr));
				if (qh.facet_next != null) for (facet = qh.facet_next; facet != null && facet.next != null; facet = facet.next)
				{
					if (facet.outsideset != null)
					{
						size = SETreturnsize_(facet.outsideset);
						if (size == 0)
							qh_setfree(ref facet.outsideset);
						else if (size > index)
						{
							visible = facet;
							return (qh_elempoint(qh_setdelnth(facet.outsideset, index)));
						}
						else
							index -= size;
					}
				}
				ivp_message($"qhull internal error (qh_nextfurthest): num_outside {qh.num_outside} is too low\nby at least {index + 1}, or a random real {qh_printf_g(randr, 0, -1)} >= 1.0\n");
				qh_errexit(qh_ERRqhull, null, null);
			}
			else
			{
				facet = qh.facet_tail!.previous;
				if ((furthest = qh_elempoint(qh_setdellast(facet!.outsideset))) == null)
				{
					if (facet.outsideset != null)
						qh_setfree(ref facet.outsideset);
					qh_removefacet(facet);
					qh_prependfacet(facet, ref qh.facet_list);
					continue;
				}
				visible = facet;
				return furthest;
			}
		}
		return null;
	}

	public static void qh_partitionall(setT? vertices, pointT* points, int numpoints)
	{
		setT? pointset;
		vertexT? vertex;
		int vertexp;
		pointT* point, bestpoint;
		int pointp;
		int size, point_i, point_n, point_end, remaining, i, id;
		facetT? facet;
		realT bestdist = -REALmax, dist = 0, distoutside;

		pointset = qh_settemp(numpoints);
		qh.num_outside = 0;
		pointp = 0;
		for (i = numpoints, point = points; i-- != 0; point += qh.hull_dim)
			pointset.e[pointp++].p = qh_pointelem(point);
		qh_settruncate(pointset, numpoints);
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if ((id = qh_pointid(vertex.point)) >= 0)
				pointset.e[id].p = null;
		}
		id = qh_pointid(qh.GOODpointp);
		if (id >= 0 && qh.STOPcone - 1 != id && -qh.STOPpoint - 1 != id)
			pointset.e[id].p = null;
		if (qh.GOODvertexp != null && qh.ONLYgood != 0 && qh.MERGING == 0)
		{
			if ((id = qh_pointid(qh.GOODvertexp)) >= 0)
				pointset.e[id].p = null;
		}
		if (qh.BESToutside == 0)
		{
			if (qh.MERGING != 0)
				distoutside = qh_DISToutside;
			else
				distoutside = qh.MINoutside;
			zval_(Ztotpartition) = qh.num_points - qh.hull_dim - 1;
			remaining = qh.num_facets;
			point_end = numpoints;
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				size = point_end / (remaining--) + 100;
				facet.outsideset = qh_setnew(size);
				bestpoint = null;
				point_end = 0;
				point = null; if (pointset != null) for (point_i = 0, point = qh_elempoint(pointset.e[0].p), point_n = qh_setsize(pointset); point_i < point_n; point = qh_elempoint(pointset.e[++point_i].p))
				{
					if (point != null)
					{
						zzinc_(Zpartitionall);
						qh_distplane(point, facet, ref dist);
						if (dist < distoutside)
							pointset.e[point_end++].p = qh_pointelem(point);
						else
						{
							qh.num_outside++;
							if (bestpoint == null)
							{
								bestpoint = point;
								bestdist = dist;
							}
							else if (dist > bestdist)
							{
								qh_setappend(ref facet.outsideset, qh_pointelem(bestpoint));
								bestpoint = point;
								bestdist = dist;
							}
							else
								qh_setappend(ref facet.outsideset, qh_pointelem(point));
						}
					}
				}
				if (bestpoint != null)
				{
					qh_setappend(ref facet.outsideset, qh_pointelem(bestpoint));
					facet.furthestdist = bestdist;
				}
				else
					qh_setfree(ref facet.outsideset);
				qh_settruncate(pointset, point_end);
			}
		}
		if (qh.BESToutside != 0 || qh.MERGING != 0 || qh.KEEPcoplanar != 0 || qh.KEEPinside != 0)
		{
			qh.findbestnew = True;
			point = null; if (pointset != null) for (point_i = 0, point = qh_elempoint(pointset.e[0].p), point_n = qh_setsize(pointset); point_i < point_n; point = qh_elempoint(pointset.e[++point_i].p))
			{
				if (point != null)
					qh_partitionpoint(point, qh.facet_list);
			}
			qh.findbestnew = False;
		}
		zzadd_(Zpartitionall, zzval_(Zpartition));
		zzval_(Zpartition) = 0;
		qh_settempfree(ref pointset);
	}

	public static void qh_partitioncoplanar(pointT* point, facetT? facet, ref realT dist)
	{
		facetT? bestfacet;
		pointT* oldfurthest;
		realT bestdist = 0, dist2 = 0;
		int numpart = 0;
		boolT isoutside = False, istrace = False;

		qh.WAScoplanar = True;
		if (Unsafe.IsNullRef(ref dist))
		{
			if (qh.findbestnew != 0)
				bestfacet = qh_findbestnew(point, facet,
						  ref bestdist, ref Unsafe.NullRef<boolT>(), ref numpart);
			else
				bestfacet = qh_findbest(point, facet, qh_ALL, False, False ,
						  ref bestdist, ref isoutside, ref numpart);
			zinc_(Ztotpartcoplanar);
			zzadd_(Zpartcoplanar, numpart);
			if (qh.KEEPinside == 0)
			{
				if (qh.KEEPnearinside != 0)
				{
					if (bestdist < -qh.NEARinside)
					{
						zinc_(Zcoplanarinside);
						return;
					}
				}
				else if (bestdist < -qh.MAXcoplanar)
				{
					zinc_(Zcoplanarinside);
					return;
				}
			}
		}
		else
		{
			bestfacet = facet;
			bestdist = dist;
		}
		if ((qh.KEEPcoplanar + qh.KEEPinside + qh.KEEPnearinside) != 0)
		{
			oldfurthest = qh_elempoint(qh_setlast(bestfacet!.coplanarset));
			if (oldfurthest != null)
			{
				zinc_(Zcomputefurthest);
				qh_distplane(oldfurthest, bestfacet, ref dist2);
			}
			if (oldfurthest == null || dist2 < bestdist)
			{
				qh_setappend(ref bestfacet.coplanarset, qh_pointelem(point));
				if (bestdist > qh.max_outside)
				{
					qh.max_outside = bestdist;
					if (bestdist > qh.TRACEdist)
						istrace = True;
				}
			}
			else
				qh_setappend2ndlast(ref bestfacet.coplanarset, qh_pointelem(point));
		}
		else
		{
			if (bestdist > qh.max_outside)
			{
				qh.max_outside = bestdist;
				if (bestdist > qh.TRACEdist)
					istrace = True;
			}
		}
		if (istrace != 0)
		{
			ivp_message($"qh_partitioncoplanar: ====== p{qh_pointid(point)} increases max_outside to {qh_printf_g(bestdist, 2, 2)} of f{bestfacet!.id} last p{qh.furthest_id}\n");
		}
	}

	public static void qh_partitionpoint(pointT* point, facetT? facet)
	{
		realT bestdist = 0;
		boolT isoutside = False;
		facetT? bestfacet;
		int numpart = 0;

		if (qh.findbestnew != 0)
			bestfacet = qh_findbestnew(point, facet,
					  ref bestdist, ref isoutside, ref numpart);
		else
			bestfacet = qh_findbest(point, facet, qh.BESToutside, True, False ,
					  ref bestdist, ref isoutside, ref numpart);
		zinc_(Ztotpartition);
		zzadd_(Zpartition, numpart);
		if (qh.NARROWhull != 0)
		{
			if (qh.DELAUNAY != 0 && isoutside == 0 && bestdist >= -qh.MAXcoplanar)
				qh_precision("nearly incident point (narrow hull)");
			if (qh.KEEPnearinside != 0)
			{
				if (bestdist >= -qh.NEARinside)
					isoutside = True;
			}
			else if (bestdist >= -qh.MAXcoplanar)
				isoutside = True;
		}

		if (isoutside != 0)
		{
			if (bestfacet!.outsideset == null
			|| qh_setlast(bestfacet.outsideset) == null)
			{
				qh_setappend(ref (bestfacet.outsideset), qh_pointelem(point));
				if (bestfacet.newfacet == 0)
				{
					qh_removefacet(bestfacet);
					qh_appendfacet(bestfacet);
				}
				bestfacet.furthestdist = bestdist;
			}
			else
			{
				if (bestfacet.furthestdist < bestdist)
				{
					qh_setappend(ref (bestfacet.outsideset), qh_pointelem(point));
					bestfacet.furthestdist = bestdist;
				}
				else
					qh_setappend2ndlast(ref (bestfacet.outsideset), qh_pointelem(point));
			}
			qh.num_outside++;
		}
		else if (bestdist >= -qh.MAXcoplanar)
		{
			zzinc_(Zcoplanarpart);
			if (qh.DELAUNAY != 0)
				qh_precision("nearly incident point");
			if ((qh.KEEPcoplanar + qh.KEEPnearinside) != 0 || bestdist > qh.max_outside)
				qh_partitioncoplanar(point, bestfacet, ref bestdist);
		}
		else if (qh.KEEPnearinside != 0 && bestdist > -qh.NEARinside)
		{
			zinc_(Zpartnear);
			qh_partitioncoplanar(point, bestfacet, ref bestdist);
		}
		else
		{
			zinc_(Zpartinside);
			if (qh.KEEPinside != 0)
				qh_partitioncoplanar(point, bestfacet, ref bestdist);
		}
	}

	public static void qh_partitionvisible( boolT allpoints, ref int numoutside)
	{
		facetT? visible, newfacet;
		pointT* point;
		int pointp;
		int coplanar = 0, size;
		uint count;
		vertexT? vertex;
		int vertexp;

		if (qh.ONLYmax != 0)
			if ((qh.MINoutside) < (qh.max_vertex)) (qh.MINoutside) = (qh.max_vertex);
		numoutside = 0;
		for (visible = qh.visible_list; visible != null && visible.visible != 0; visible = visible.next)
		{
			if (visible.outsideset == null && visible.coplanarset == null)
				continue;
			newfacet = visible.f.replace;
			count = 0;
			while (newfacet != null && newfacet.visible != 0)
			{
				newfacet = newfacet.f.replace;
				if (count++ > qh.facet_id)
					qh_infiniteloop(visible);
			}
			if (newfacet == null)
				newfacet = qh.newfacet_list;
			if (visible.outsideset != null)
			{
				size = qh_setsize(visible.outsideset);
				numoutside += size;
				qh.num_outside -= size;
				point = null; if (visible.outsideset != null) for (pointp = 0; (point = qh_elempoint(visible.outsideset.e[pointp++].p)) != null;)
					qh_partitionpoint(point, newfacet);
			}
			if (visible.coplanarset != null && (qh.KEEPcoplanar + qh.KEEPinside + qh.KEEPnearinside) != 0)
			{
				size = qh_setsize(visible.coplanarset);
				coplanar += size;
				point = null; if (visible.coplanarset != null) for (pointp = 0; (point = qh_elempoint(visible.coplanarset.e[pointp++].p)) != null;)
				{
					if (allpoints != 0)
						qh_partitionpoint(point, newfacet);
					else
						qh_partitioncoplanar(point, newfacet, ref Unsafe.NullRef<realT>());
				}
			}
		}
		vertex = null; if (qh.del_vertices != null) for (vertexp = 0; (vertex = (vertexT?)qh.del_vertices.e[vertexp++].p) != null;)
		{
			if (vertex.point != null)
			{
				if (allpoints != 0)
					qh_partitionpoint(vertex.point, qh.newfacet_list);
				else
					qh_partitioncoplanar(vertex.point, qh.newfacet_list, ref Unsafe.NullRef<realT>());
			}
		}
	}

	public static void qh_precision(string reason)
	{
		if (qh.ALLOWrestart != 0 && qh.PREmerge == 0 && qh.MERGEexact == 0)
		{
			if (qh.JOGGLEmax < REALmax / 2)
			{
				longjmp(qh.restartexit, qh_ERRprec);
			}
		}
	}
}
