global using static Liberty.Physics.qhull;
global using static Liberty.Physics.qh_CENTER;

using System;

namespace Liberty.Physics;

public sealed class FILE
{
}

public sealed class jmp_buf
{
}

public sealed class qh_longjmp : Exception
{
	public readonly jmp_buf env;
	public readonly int value;

	public qh_longjmp(jmp_buf env, int value) : base("qhull longjmp")
	{
		this.env = env;
		this.value = value;
	}
}

public enum qh_CENTER
{
	qh_ASnone = 0, qh_ASvoronoi, qh_AScentrum
}

public struct facetT_f
{
	private facetT? facet;
	public facetT? replace { readonly get => facet; set => facet = value; }
	public facetT? samecycle { readonly get => facet; set => facet = value; }
	public facetT? newcycle { readonly get => facet; set => facet = value; }
}

public sealed class facetT
{
	public coordT furthestdist;
	public coordT maxoutside;
	public coordT offset;
	public coordT[] normal;
	public facetT_f f;
	public coordT[] center;
	public facetT? previous;
	public facetT? next;
	public setT? vertices;
	public setT? ridges;
	public setT? neighbors;
	public setT? outsideset;
	public setT? coplanarset;
	public uint visitid;
	public uint id;
	public uint nummerge;
	public bool newfacet;
	public bool visible;
	public bool toporient;
	public bool simplicial;
	public bool seen;
	public bool flipped;
	public bool upperdelaunay;
	public bool notfurthest;

	public bool dupridge;
	public bool mergeridge;
	public bool mergeridge2;
	public bool coplanar;
	public bool mergehorizon;
	public bool cycledone;
	public bool tested;
	public bool keepcentrum;
	public bool newmerge;
	public bool degenerate;
	public bool redundant;
}

public sealed class ridgeT
{
	public setT? vertices;
	public facetT? top;
	public facetT? bottom;
	private uint id_bits;
	public uint id { get => id_bits; set => id_bits = value & 0xFFFFFF; }
	public bool seen;
	public bool tested;
	public bool nonconvex;
}

public sealed class vertexT
{
	public vertexT? next;
	public vertexT? previous;
	public pointT[] point;
	public setT? neighbors;
	public uint visitid;
	private uint id_bits;
	public uint id { get => id_bits; set => id_bits = value & 0xFFFFFF; }
	public bool seen;
	public bool delridge;
	public bool deleted;
	public bool newlist;
}

public sealed class qhT
{
	public realT MINoutside;
	public realT MAXcoplanar;
	public realT premerge_centrum;
	public realT MINvisible;
	public int num_points;
	public pointT[][] first_point;
	public pointT[][] input_points;
	public bool VERTEXneighbors;
	public realT centrum_radius;
	public realT cos_max;
	public realT DISTround;
	public realT MAXabs_coord;
	public realT MAXsumcoord;
	public realT MAXwidth;
	public realT MINdenom_1;
	public realT MINdenom;
	public realT MINdenom_1_2;
	public realT MINdenom_2;
	public bool NARROWhull;
	public realT[] NEARzero;
	public realT NEARinside;
	public realT ONEmerge;
	public realT WIDEfacet;
	public jmp_buf errexit = new();
	public FILE? ferr;
	public pointT[] interior_point;
	public int normal_size;
	public int TEMPsize;
	public facetT? facet_list;
	public facetT? facet_tail;
	public facetT? facet_next;
	public facetT? newfacet_list;
	public facetT? visible_list;
	public int num_visible;
	public int totmerge;
	public int setplanes;
	public realT maxnewvertexdist;
	public vertexT? vertex_list;
	public vertexT? vertex_tail;
	public vertexT? newvertex_list;
	public int num_facets;
	public int num_vertices;
	public int num_outside;
	public uint facet_id;
	public uint ridge_id;
	public uint vertex_id;
	public uint hulltime;
	public qh_CENTER CENTERtype;
	public facetT? GOODclosest;
	public realT JOGGLEmax;
	public bool maxoutdone;
	public realT max_outside;
	public realT max_vertex;
	public realT min_vertex;
	public bool NEWfacets;
	public bool findbestnew;
	public bool findbest_notsharp;
	public uint visit_id;
	public uint vertex_visit;
	public bool ZEROall_ok;
	public bool WAScoplanar;
	public setT? facet_mergeset;
	public setT? degen_mergeset;
	public setT? hash_table;
	public setT? other_points;
	public setT? del_vertices;
	public coordT[][] gm_matrix;
	public coordT[][] gm_row;
	public setT? searchset;
}

public static partial class qhull
{

	public const bool qh_ALL = true;

	public const int qh_ERRinput = 1;
	public const int qh_ERRsingular = 2;
	public const int qh_ERRprec = 3;
	public const int qh_ERRmem = 4;
	public const int qh_ERRqhull = 5;

	public const int qh_MAXnummerge = 511;

	public static qhT qh_qh = new();
	public static qhT qh => qh_qh;

	public static facetT? otherfacet_(ridgeT ridge, facetT facet) => ((ridge.top == facet) ? ridge.bottom : ridge.top);

	public static void longjmp(jmp_buf env, int value) => throw new qh_longjmp(env, value == 0 ? 1 : value);
}
