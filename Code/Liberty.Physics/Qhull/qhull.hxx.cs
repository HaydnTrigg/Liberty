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

public sealed unsafe class facetT
{
	public coordT furthestdist;
	public coordT maxoutside;
	public coordT offset;
	public coordT* normal;
	public facetT_f f;
	public coordT* center;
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
	public flagT newfacet;
	public flagT visible;
	public flagT toporient;
	public flagT simplicial;
	public flagT seen;
	public flagT flipped;
	public flagT upperdelaunay;
	public flagT notfurthest;

	public flagT dupridge;
	public flagT mergeridge;
	public flagT mergeridge2;
	public flagT coplanar;
	public flagT mergehorizon;
	public flagT cycledone;
	public flagT tested;
	public flagT keepcentrum;
	public flagT newmerge;
	public flagT degenerate;
	public flagT redundant;
}

public sealed class ridgeT
{
	public setT? vertices;
	public facetT? top;
	public facetT? bottom;
	private uint id_bits;
	public uint id { get => id_bits; set => id_bits = value & 0xFFFFFF; }
	public flagT seen;
	public flagT tested;
	public flagT nonconvex;
}

public sealed unsafe class vertexT
{
	public vertexT? next;
	public vertexT? previous;
	public pointT* point;
	public setT? neighbors;
	public uint visitid;
	private uint id_bits;
	public uint id { get => id_bits; set => id_bits = value & 0xFFFFFF; }
	public flagT seen;
	public flagT delridge;
	public flagT deleted;
	public flagT newlist;
}

public sealed unsafe class qhT
{
	public realT MINoutside;
	public realT MAXcoplanar;
	public realT premerge_centrum;
	public realT MINvisible;
	public byte* feasible_string;
	public coordT* feasible_point;
	public int num_points;
	public pointT* first_point;
	public boolT POINTSmalloc;
	public pointT* input_points;
	public boolT input_malloc;
	public boolT VERTEXneighbors;
	public realT* upper_threshold;
	public realT* lower_threshold;
	public realT* upper_bound;
	public realT* lower_bound;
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
	public boolT NARROWhull;
	public realT* NEARzero;
	public realT NEARinside;
	public realT ONEmerge;
	public realT WIDEfacet;
	public jmp_buf errexit = new();
	public FILE? ferr;
	public pointT* interior_point;
	public int normal_size;
	public int center_size;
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
	public boolT maxoutdone;
	public realT max_outside;
	public realT max_vertex;
	public realT min_vertex;
	public boolT NEWfacets;
	public boolT findbestnew;
	public boolT findbest_notsharp;
	public uint visit_id;
	public uint vertex_visit;
	public boolT ZEROall_ok;
	public boolT WAScoplanar;
	public setT? facet_mergeset;
	public setT? degen_mergeset;
	public setT? hash_table;
	public setT? other_points;
	public setT? del_vertices;
	public coordT* gm_matrix;
	public coordT** gm_row;
	public byte* line;
	public coordT* half_space;
	public coordT* temp_malloc;
	public setT? searchset;
}

public static unsafe partial class qhull
{
	public const boolT False = 0;
	public const boolT True = 1;

	public const boolT qh_ALL = True;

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
