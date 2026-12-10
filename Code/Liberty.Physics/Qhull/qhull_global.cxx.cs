using System;

using static Liberty.Physics.qhull_global_cxx;

namespace Liberty.Physics;

internal static unsafe class qhull_global_cxx
{
}

public static unsafe partial class qhull_a
{

	public static void qh_freebuild(boolT allmem)
	{
		facetT? facet;
		vertexT? vertex;
		ridgeT? ridge;
		int ridgep;

		if (qh.del_vertices != null)
			qh_settruncate(qh.del_vertices, 0);
		if (allmem != 0)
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
		else if (qh.VERTEXneighbors != 0)
		{
			for (vertex = qh.vertex_list; vertex != null && vertex.next != null; vertex = vertex.next)
				qh_setfreelong(ref vertex.neighbors);
		}
		qh.VERTEXneighbors = False;
		qh.GOODclosest = null;
		if (allmem != 0)
		{
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					ridge.seen = False;
			}
			for (facet = qh.facet_list; facet != null && facet.next != null; facet = facet.next)
			{
				if (facet.visible != 0)
				{
					ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
					{
						if (otherfacet_(ridge, facet)!.visible == 0)
							ridge.seen = True;
					}
				}
			}
			while ((facet = qh.facet_list) != null)
			{
				ridge = null; if (facet.ridges != null) for (ridgep = 0; (ridge = (ridgeT?)facet.ridges.e[ridgep++].p) != null;)
				{
					if (ridge.seen != 0)
					{
						qh_setfree(ref ridge.vertices);
					}
					else
						ridge.seen = True;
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
				if (facet.simplicial == 0)
				{
					qh_setfreelong(ref facet.neighbors);
					qh_setfreelong(ref facet.ridges);
					qh_setfreelong(ref facet.vertices);
				}
			}
		}
		qh_setfree(ref qh.hash_table);
		qh_memfree(qh.interior_point, qh.normal_size);
		qh.interior_point = null;
		qh.facet_mergeset = null;
		qh.degen_mergeset = null;
		qh_settempfree_all();
	}
}

public static unsafe partial class qhull
{

	public static void qh_freebuffers()
	{
		qh_memfree(qh.NEARzero, qh_DIM * sizeof(realT));
		qh_memfree(qh.lower_threshold, (qh_DIM + 1) * sizeof(realT));
		qh_memfree(qh.upper_threshold, (qh_DIM + 1) * sizeof(realT));
		qh_memfree(qh.lower_bound, (qh_DIM + 1) * sizeof(realT));
		qh_memfree(qh.upper_bound, (qh_DIM + 1) * sizeof(realT));
		qh_memfree(qh.gm_matrix, (qh_DIM + 1) * qh_DIM * sizeof(coordT));
		qh_memfree(qh.gm_row, (qh_DIM + 1) * sizeof(coordT*));
		qh.NEARzero = qh.lower_threshold = qh.upper_threshold = null;
		qh.lower_bound = qh.upper_bound = null;
		qh.gm_matrix = null;
		qh.gm_row = null;
		qh_setfree(ref qh.other_points);
		qh_setfree(ref qh.del_vertices);
		qh_setfree(ref qh.searchset);
		if (qh.line != null)
		{ p_free(qh.line); qh.line = null; }
		if (qh.half_space != null)
		{ p_free(qh.half_space); qh.half_space = null; }
		if (qh.temp_malloc != null)
		{ p_free(qh.temp_malloc); qh.temp_malloc = null; }
		if (qh.feasible_point != null)
		{ p_free(qh.feasible_point); qh.feasible_point = null; }
		if (qh.feasible_string != null)
		{ p_free(qh.feasible_string); qh.feasible_string = null; }
		qh.line = qh.feasible_string = null;
		qh.half_space = qh.feasible_point = qh.temp_malloc = null;
		if (qh.first_point != null && qh.POINTSmalloc != 0)
		{
			{ p_free(qh.first_point); qh.first_point = null; }
			qh.first_point = null;
		}
		if (qh.input_points != null && qh.input_malloc != 0)
		{
			{ p_free(qh.input_points); qh.input_points = null; }
			qh.input_points = null;
		}
	}

	public static void qh_freeqhull(boolT allmem)
	{
		qh_freebuild(allmem);
		qh_freebuffers();
		qh_qh = new qhT();
	}

	public static void qh_init_B(coordT* points, int numpoints)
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
		qh.NEARzero = (realT*)qh_memalloc(qh_DIM * sizeof(realT));
		qh.lower_threshold = (realT*)qh_memalloc((qh_DIM + 1) * sizeof(realT));
		qh.upper_threshold = (realT*)qh_memalloc((qh_DIM + 1) * sizeof(realT));
		qh.lower_bound = (realT*)qh_memalloc((qh_DIM + 1) * sizeof(realT));
		qh.upper_bound = (realT*)qh_memalloc((qh_DIM + 1) * sizeof(realT));
		for (k = qh_DIM + 1; k-- != 0;)
		{
			qh.lower_threshold[k] = -REALmax;
			qh.upper_threshold[k] = REALmax;
			qh.lower_bound[k] = -REALmax;
			qh.upper_bound[k] = REALmax;
		}
		qh.gm_matrix = (coordT*)qh_memalloc((qh_DIM + 1) * qh_DIM * sizeof(coordT));
		qh.gm_row = (coordT**)qh_memalloc((qh_DIM + 1) * sizeof(coordT*));
	}

	public static void qh_initqhull_globals(coordT* points, int numpoints)
	{
		int pointsneeded;

		qh.first_point = points;
		qh.num_points = numpoints;
		qh.ZEROall_ok = True;
		qh.CENTERtype = qh_AScentrum;
		qh.normal_size = qh_DIM * sizeof(coordT);
		qh.center_size = qh.normal_size - sizeof(coordT);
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
