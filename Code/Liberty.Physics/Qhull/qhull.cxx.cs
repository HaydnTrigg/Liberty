using System;

namespace Liberty.Physics;

public static partial class qhull
{

	public static void qh_qhull()
	{
		qh.hulltime = qh_CPUclock;
		if (qh.JOGGLEmax < REALmax / 2)
			qh_build_withrestart();
		else
		{
			qh_initbuild();
			qh_buildhull();
		}
		if (!(qh.ZEROall_ok && !qh.WAScoplanar))
		{
			qh_check_maxout();
		}
		if (!qh.maxoutdone)
			qh_nearcoplanar();
		if (qh_setsize(qhmem.tempstack) != 0)
		{
			ivp_message($"qhull internal error (qh_qhull): temporary sets not empty ({qh_setsize(qhmem.tempstack)})\n");
			qh_errexit(qh_ERRqhull);
		}
		qh.hulltime = (uint)qh_CPUclock - qh.hulltime;
	}

	public static void qh_addpoint(pointT[] furthest, facetT? facet)
	{
		facetT? newfacet;

		qh.maxoutdone = false;
		if (qh_pointid(furthest) == -1)
			qh_setappend(ref qh.other_points, qh_pointelem(furthest));
		if (facet == null)
		{
			ivp_message("qh_addpoint: NULL facet.  Use qh_findbestfacet\n");
			qh_errexit(qh_ERRqhull);
		}
		qh_wrapvisitids();
		qh_findhorizon(furthest, facet);
		qh_makenewfacets(furthest );
		qh_makenewplanes( );
		qh_matchnewfacets();
		qh_updatevertices();
		qh_premerge(qh.premerge_centrum, REALmax);
		if (qh.totmerge > qh_USEfindbestnew)
			qh.findbestnew = true;
		else
		{
			for (newfacet = qh.newfacet_list; newfacet != null && newfacet.next != null; newfacet = newfacet.next)
			{
				if (!newfacet.simplicial)
				{
					qh.findbestnew = true;
					break;
				}
			}
		}
		qh_partitionvisible();
		qh.findbestnew = false;
		qh.findbest_notsharp = false;
		qh_deletevisible( );
		qh.NEWfacets = false;
		qh_resetlists();
	}
}

public static partial class qhull_a
{
	public static void qh_build_withrestart()
	{
		qh_freebuild(true);
		qh_joggleinput();
		qh_initbuild();
		qh_buildhull();
	}

	public static void qh_buildhull()
	{
		facetT? facet = null;
		pointT[] furthest;
		vertexT? vertex;

		for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
		{
			if (facet.visible || facet.newfacet)
			{
				ivp_message($"qhull internal error (qh_buildhull): visible or new facet f{facet.id} in facet list\n");
				qh_errexit(qh_ERRqhull);
			}
		}
		for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
		{
			if (vertex.newlist)
			{
				ivp_message($"qhull internal error (qh_buildhull): new vertex f{vertex.id} in vertex list\n");
				qh_errexit(qh_ERRqhull);
			}
		}
		qh.facet_next = qh.facet_list;
		while ((furthest = qh_nextfurthest(ref facet)) != null)
		{
			qh.num_outside--;
			qh_addpoint(furthest, facet);
		}
		if (qh.NARROWhull)
			qh_outcoplanar(  );
		if (qh.num_outside != 0 && furthest == null)
		{
			ivp_message($"qhull internal error (qh_buildhull): {qh.num_outside} outside points were never processed.\n");
			qh_errexit(qh_ERRqhull);
		}
	}

	public static void qh_wrapvisitids()
	{
		facetT? facet;
		vertexT? vertex;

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
	}

	public static void qh_errexit2(int exitcode)
	{
		qh_errexit(exitcode);
	}

	public static void qh_findhorizon(pointT[] point, facetT? facet)
	{
		facetT? neighbor, visible;
		int neighborp;
		int numhorizon = 0;
		realT dist = 0;

		qh_removefacet(facet);
		qh_appendfacet(facet);
		qh.num_visible = 1;
		qh.visible_list = facet;
		facet.visible = true;
		facet.f.replace = null;
		qh.visit_id++;
		for (visible = qh.visible_list; visible != null && visible.visible; visible = visible.next)
		{
			visible.visitid = qh.visit_id;
			neighbor = null; if (visible.neighbors != null) for (neighborp = 0; (neighbor = (facetT?)visible.neighbors.e[neighborp++].p) != null;)
			{
				if (neighbor.visitid == qh.visit_id)
					continue;
				neighbor.visitid = qh.visit_id;
				qh_distplane(point, neighbor, ref dist);
				if (dist > qh.MINvisible)
				{
					qh_removefacet(neighbor);
					qh_appendfacet(neighbor);
					neighbor.visible = true;
					neighbor.f.replace = null;
					qh.num_visible++;
				}
				else
				{
					if (dist > -qh.MAXcoplanar)
					{
						neighbor.coplanar = true;
						if (dist > 0)
						{
							if (qh.max_outside < dist) qh.max_outside = dist;
							if (qh.max_vertex < dist) qh.max_vertex = dist;
							if (neighbor.maxoutside < dist) neighbor.maxoutside = dist;
						}
						else
							if (qh.min_vertex > dist) qh.min_vertex = dist;
					}
					else
						neighbor.coplanar = false;
					numhorizon++;
				}
			}
		}
		if (numhorizon == 0)
		{
			qh_errexit(qh_ERRprec);
		}
	}

	public static pointT[] qh_nextfurthest(ref facetT? visible)
	{
		facetT? facet;
		int size;
		realT dist;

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
			if (qh.NARROWhull)
			{
				if (facet.notfurthest)
					qh_furthestout(facet);
				dist = facet.furthestdist;
				if (dist < qh.MINoutside)
				{
					qh.facet_next = facet.next;
					continue;
				}
			}
			visible = facet;
			return (qh_elempoint(qh_setdellast(facet!.outsideset)));
		}
		return null;
	}

	public static void qh_partitionall(setT? vertices, pointT[][] points, int numpoints)
	{
		setT? pointset;
		vertexT? vertex;
		int vertexp;
		pointT[] point, bestpoint;
		int pointp;
		int size, point_i, point_n, point_end, remaining, i, id;
		facetT? facet;
		realT bestdist = -REALmax, dist = 0, distoutside;

		pointset = qh_settemp(numpoints);
		qh.num_outside = 0;
		pointp = 0;
		for (i = 0; i < numpoints; i++)
			pointset.e[pointp++].p = qh_pointelem(points[i]);
		qh_settruncate(pointset, numpoints);
		vertex = null; if (vertices != null) for (vertexp = 0; (vertex = (vertexT?)vertices.e[vertexp++].p) != null;)
		{
			if ((id = qh_pointid(vertex.point)) >= 0)
				pointset.e[id].p = null;
		}
		distoutside = qh_DISToutside;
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
		qh.findbestnew = true;
		point = null; if (pointset != null) for (point_i = 0, point = qh_elempoint(pointset.e[0].p), point_n = qh_setsize(pointset); point_i < point_n; point = qh_elempoint(pointset.e[++point_i].p))
		{
			if (point != null)
				qh_partitionpoint(point, qh.facet_list);
		}
		qh.findbestnew = false;
		qh_settempfree(ref pointset);
	}

	public static void qh_partitioncoplanar(pointT[] point, facetT? facet, realT? dist)
	{
		facetT? bestfacet;
		pointT[] oldfurthest;
		realT bestdist = 0, dist2 = 0;
		bool isoutside = false;

		qh.WAScoplanar = true;
		if (dist == null)
		{
			if (qh.findbestnew)
				bestfacet = qh_findbestnew(point, facet,
						  ref bestdist, false, ref isoutside);
			else
				bestfacet = qh_findbest(point, facet, qh_ALL, false, false ,
						  ref bestdist, true, ref isoutside);
			if (bestdist < -qh.NEARinside)
			{
				return;
			}
		}
		else
		{
			bestfacet = facet;
			bestdist = dist.Value;
		}
		oldfurthest = qh_elempoint(qh_setlast(bestfacet!.coplanarset));
		if (oldfurthest != null)
		{
			qh_distplane(oldfurthest, bestfacet, ref dist2);
		}
		if (oldfurthest == null || dist2 < bestdist)
		{
			qh_setappend(ref bestfacet.coplanarset, qh_pointelem(point));
			if (bestdist > qh.max_outside)
				qh.max_outside = bestdist;
		}
		else
			qh_setappend2ndlast(ref bestfacet.coplanarset, qh_pointelem(point));
	}

	public static void qh_partitionpoint(pointT[] point, facetT? facet)
	{
		realT bestdist = 0;
		bool isoutside = false;
		facetT? bestfacet;

		if (qh.findbestnew)
			bestfacet = qh_findbestnew(point, facet,
					  ref bestdist, true, ref isoutside);
		else
			bestfacet = qh_findbest(point, facet, false, true, false ,
					  ref bestdist, true, ref isoutside);
		if (qh.NARROWhull)
		{
			if (bestdist >= -qh.NEARinside)
				isoutside = true;
		}

		if (isoutside)
		{
			if (bestfacet!.outsideset == null
			|| qh_setlast(bestfacet.outsideset) == null)
			{
				qh_setappend(ref bestfacet.outsideset, qh_pointelem(point));
				if (!bestfacet.newfacet)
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
					qh_setappend(ref bestfacet.outsideset, qh_pointelem(point));
					bestfacet.furthestdist = bestdist;
				}
				else
					qh_setappend2ndlast(ref bestfacet.outsideset, qh_pointelem(point));
			}
			qh.num_outside++;
		}
		else if (bestdist >= -qh.MAXcoplanar)
		{
			qh_partitioncoplanar(point, bestfacet, bestdist);
		}
		else if (bestdist > -qh.NEARinside)
		{
			qh_partitioncoplanar(point, bestfacet, bestdist);
		}
		else
		{
		}
	}

	public static void qh_partitionvisible()
	{
		facetT? visible, newfacet;
		pointT[] point;
		int pointp;
		int size;
		uint count;
		vertexT? vertex;
		int vertexp;

		for (visible = qh.visible_list; visible != null && visible.visible; visible = visible.next)
		{
			if (visible.outsideset == null && visible.coplanarset == null)
				continue;
			newfacet = visible.f.replace;
			count = 0;
			while (newfacet != null && newfacet.visible)
			{
				newfacet = newfacet.f.replace;
				if (count++ > qh.facet_id)
					qh_infiniteloop();
			}
			if (newfacet == null)
				newfacet = qh.newfacet_list;
			if (visible.outsideset != null)
			{
				size = qh_setsize(visible.outsideset);
				qh.num_outside -= size;
				point = null; if (visible.outsideset != null) for (pointp = 0; (point = qh_elempoint(visible.outsideset.e[pointp++].p)) != null;)
					qh_partitionpoint(point, newfacet);
			}
			if (visible.coplanarset != null)
			{
				point = null; if (visible.coplanarset != null) for (pointp = 0; (point = qh_elempoint(visible.coplanarset.e[pointp++].p)) != null;)
					qh_partitioncoplanar(point, newfacet, null);
			}
		}
		vertex = null; if (qh.del_vertices != null) for (vertexp = 0; (vertex = (vertexT?)qh.del_vertices.e[vertexp++].p) != null;)
		{
			if (vertex.point != null)
				qh_partitioncoplanar(vertex.point, qh.newfacet_list, null);
		}
	}
}
