using System;

using static Liberty.Physics.qhull_global_cxx;

namespace Liberty.Physics;

internal static class qhull_global_cxx
{
}

public static partial class qhull_a
{

	public static void qh_freebuild(bool allmem)
	{
		facetT? facet;
		vertexT? vertex;
		ridgeT? ridge;
		int ridgep;

		if (qh.del_vertices != null)
			qh_settruncate(qh.del_vertices, 0);
		if (allmem)
		{
			qh_clearcenters(qh_ASnone);
			while ((vertex = qh.vertex_list) != null)
			{
				if (vertex.next != null)
					qh_delvertex(vertex);
				else
				{
					qh.newvertex_list = qh.vertex_list = null;
				}
			}
		}
		else if (qh.VERTEXneighbors)
		{
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				qh_setfreelong(ref vertex.neighbors);
		}
		qh.VERTEXneighbors = false;
		qh.GOODclosest = null;
		if (allmem)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					ridge.seen = false;
			}
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.visible)
				{
					ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					{
						if (!(otherfacet_(ridge, facet)!.visible))
							ridge.seen = true;
					}
				}
			}
			while ((facet = qh.facet_list) != null)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				{
					if (ridge.seen)
					{
						qh_setfree(ref ridge.vertices);
					}
					else
						ridge.seen = true;
				}
				qh_setfree(ref facet.outsideset);
				qh_setfree(ref facet.coplanarset);
				qh_setfree(ref facet.neighbors);
				qh_setfree(ref facet.ridges);
				qh_setfree(ref facet.vertices);
				if (facet.next != null)
					qh_delfacet(facet);
				else
				{
					qh.visible_list = qh.newfacet_list = qh.facet_list = null;
				}
			}
		}
		else
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				qh_setfreelong(ref facet.outsideset);
				qh_setfreelong(ref facet.coplanarset);
				if (!facet.simplicial)
				{
					qh_setfreelong(ref facet.neighbors);
					qh_setfreelong(ref facet.ridges);
					qh_setfreelong(ref facet.vertices);
				}
			}
		}
		qh_setfree(ref qh.hash_table);
		qh.interior_point = null;
		qh.facet_mergeset = null;
		qh.degen_mergeset = null;
		qh_settempfree_all();
	}
}

public static partial class qhull
{

	public static void qh_freebuffers()
	{
		qh.NEARzero = null;
		qh.gm_matrix = null;
		qh.gm_row = null;
		qh_setfree(ref qh.other_points);
		qh_setfree(ref qh.del_vertices);
		qh_setfree(ref qh.searchset);
		qh.first_point = null;
		qh.input_points = null;
	}

	public static void qh_freeqhull(bool allmem)
	{
		qh_freebuild(allmem);
		qh_freebuffers();
		qh_qh = new qhT();
	}

	public static void qh_init_B(pointT[][] points, int numpoints)
	{
		qh_initqhull_globals(points, numpoints);
		if (qhmem.LASTsize == 0)
			qh_initqhull_mem();
		qh_initqhull_buffers();
	}

	public static void qh_initqhull_buffers()
	{
		int k;

		qh.TEMPsize = (int)(((nuint)qhmem.LASTsize - (nuint)sizeof_setT) / (nuint)SETelemsize);
		if (qh.TEMPsize <= 0 || qh.TEMPsize > qhmem.LASTsize)
			qh.TEMPsize = 8;
		qh.other_points = qh_setnew(qh.TEMPsize);
		qh.del_vertices = qh_setnew(qh.TEMPsize);
		qh.searchset = qh_setnew(qh.TEMPsize);
		qh.NEARzero = new realT[qh_DIM];
		qh.gm_matrix = new coordT[qh_DIM + 1][];
		for (k = qh_DIM + 1; k-- != 0;)
			qh.gm_matrix[k] = new coordT[qh_DIM];
		qh.gm_row = new coordT[qh_DIM + 1][];
	}

	public static void qh_initqhull_globals(pointT[][] points, int numpoints)
	{
		int pointsneeded;

		qh.first_point = points;
		qh.num_points = numpoints;
		qh.ZEROall_ok = true;
		qh.CENTERtype = qh_AScentrum;
		qh.normal_size = qh_DIM * sizeof(coordT);
		pointsneeded = qh_DIM + 1;
		if (numpoints < pointsneeded)
		{
			qh_errexit(qh_ERRinput);
		}
	}

	public static void qh_initqhull_mem()
	{
		int numsizes;
		int i;

		numsizes = 18;
		qh_meminitbuffers(qh_MEMalign, numsizes,
				qh_MEMbufsize, qh_MEMinitbuf);
		qh_memsize(sizeof_vertexT);
		qh_memsize(sizeof_ridgeT);
		qh_memsize(sizeof_mergeT);
		qh_memsize(sizeof_facetT);
		qh_memsize(sizeof_hashentryT);
		i = sizeof_setT + (qh_DIM - 1) * SETelemsize;
		qh_memsize(i);
		qh_memsize(qh.normal_size);
		i += SETelemsize;
		qh_memsize(i);
		qh_user_memsizes();
		qh_memsetup();
	}

	public static void qh_initqhull_start(realT joggle)
	{
		qh_qh = new qhT();
		qh.maxnewvertexdist = -REALmax;
		qh.MAXwidth = -REALmax;
		qh.MINvisible = REALmax;
		qh.MAXcoplanar = REALmax;
		qh_RANDOMseed_(1);
		qh.JOGGLEmax = joggle;
		qh.premerge_centrum = -0.0;
		qh.MINoutside = 1e-14;
		qh.DISTround = 1e-18;
	}
}
