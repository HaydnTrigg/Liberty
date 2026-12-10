global using static Liberty.Physics.qhull;
global using static Liberty.Physics.qh_CENTER;
global using static Liberty.Physics.qh_PRINT;

using System;

namespace Liberty.Physics;

public sealed class FILE
{
	private FILE() { }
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

public enum qh_PRINT
{
	qh_PRINTnone = 0, qh_PRINTarea, qh_PRINTaverage,
	qh_PRINTcoplanars, qh_PRINTcentrums,
	qh_PRINTfacets, qh_PRINTfacets_xridge,
	qh_PRINTgeom, qh_PRINTids, qh_PRINTinner, qh_PRINTneighbors,
	qh_PRINTnormals, qh_PRINTouter, qh_PRINTincidences,
	qh_PRINTmathematica, qh_PRINTmerges, qh_PRINToff,
	qh_PRINToptions, qh_PRINTpointintersect, qh_PRINTpointnearest,
	qh_PRINTpoints, qh_PRINTqhull, qh_PRINTsize, qh_PRINTsummary,
	qh_PRINTtriangles, qh_PRINTvertices, qh_PRINTvneighbors, qh_PRINTextremes,
	qh_PRINTEND
}

public struct facetT_f
{
	public realT area;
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
	public flagT seen2;
	public flagT flipped;
	public flagT upperdelaunay;
	public flagT notfurthest;

	public flagT good;
	public flagT isarea;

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
	public flagT seen2;
	public flagT delridge;
	public flagT deleted;
	public flagT newlist;
}

public sealed unsafe class qhT
{
	public boolT ALLpoints;
	public boolT ANGLEmerge;
	public boolT APPROXhull;
	public realT MINoutside;
	public boolT ATinfinity;
	public boolT AVOIDold;
	public boolT BESToutside;
	public boolT CDDinput;
	public boolT CDDoutput;
	public boolT CHECKfrequently;
	public realT premerge_cos;
	public realT postmerge_cos;
	public boolT DELAUNAY;
	public boolT DOintersections;
	public int DROPdim;
	public boolT FORCEoutput;
	public int GOODpoint;
	public pointT* GOODpointp;
	public boolT GOODthreshold;
	public int GOODvertex;
	public pointT* GOODvertexp;
	public boolT HALFspace;
	public int IStracing;
	public int KEEParea;
	public boolT KEEPcoplanar;
	public boolT KEEPinside;
	public int KEEPmerge;
	public realT KEEPminArea;
	public realT MAXcoplanar;
	public boolT MERGEexact;
	public boolT MERGEindependent;
	public boolT MERGING;
	public realT premerge_centrum;
	public realT postmerge_centrum;
	public boolT MERGEvertices;
	public realT MINvisible;
	public boolT NOnearinside;
	public boolT NOpremerge;
	public boolT ONLYgood;
	public boolT ONLYmax;
	public boolT PICKfurthest;
	public boolT POSTmerge;
	public boolT PREmerge;
	public boolT PRINTcentrums;
	public boolT PRINTcoplanar;
	public int PRINTdim;
	public boolT PRINTdots;
	public boolT PRINTgood;
	public boolT PRINTinner;
	public boolT PRINTneighbors;
	public boolT PRINTnoplanes;
	public boolT PRINToptions1st;
	public boolT PRINTouter;
	public boolT PRINTprecision;
	public qh_PRINT[] PRINTout = new qh_PRINT[(int)qh_PRINT.qh_PRINTEND];
	public boolT PRINTridges;
	public boolT PRINTspheres;
	public boolT PRINTstatistics;
	public boolT PRINTsummary;
	public boolT PRINTtransparent;
	public boolT PROJECTdelaunay;
	public int PROJECTinput;
	public boolT QUICKhelp;
	public boolT RANDOMdist;
	public realT RANDOMfactor;
	public realT RANDOMa;
	public realT RANDOMb;
	public boolT RANDOMoutside;
	public int REPORTfreq;
	public int REPORTfreq2;
	public int RERUN;
	public int ROTATErandom;
	public boolT SCALEinput;
	public boolT SCALElast;
	public boolT SETroundoff;
	public boolT SKIPcheckmax;
	public boolT SKIPconvex;
	public boolT SPLITthresholds;
	public int STOPcone;
	public int STOPpoint;
	public boolT TESTvneighbors;
	public int TRACElevel;
	public int TRACElastrun;
	public int TRACEpoint;
	public realT TRACEdist;
	public int TRACEmerge;
	public boolT UPPERdelaunay;
	public boolT VERIFYoutput;
	public boolT VIRTUALmemory;
	public boolT VORONOI;
	public realT AREAfactor;
	public boolT DOcheckmax;
	public byte* feasible_string;
	public coordT* feasible_point;
	public boolT GETarea;
	public boolT KEEPnearinside;
	public int hull_dim;
	public int input_dim;
	public int num_points;
	public pointT* first_point;
	public boolT POINTSmalloc;
	public pointT* input_points;
	public boolT input_malloc;
	public string qhull_command = "";
	public string rbox_command = "";
	public string qhull_options = "";
	public int qhull_optionlen;
	public int qhull_optionsiz;
	public boolT VERTEXneighbors;
	public boolT ZEROcentrum;
	public realT* upper_threshold;
	public realT* lower_threshold;
	public realT* upper_bound;
	public realT* lower_bound;
	public realT ANGLEround;
	public realT centrum_radius;
	public realT cos_max;
	public realT DISTround;
	public realT MAXabs_coord;
	public realT MAXlastcoord;
	public realT MAXsumcoord;
	public realT MAXwidth;
	public realT MINdenom_1;
	public realT MINdenom;
	public realT MINdenom_1_2;
	public realT MINdenom_2;
	public realT MINlastcoord;
	public boolT NARROWhull;
	public realT* NEARzero;
	public realT NEARinside;
	public realT ONEmerge;
	public realT outside_err;
	public realT WIDEfacet;
	public string qhull = "";
	public object? old_stat;
	public jmp_buf errexit = new();
	public jmp_buf restartexit = new();
	public FILE? fin;
	public FILE? fout;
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
	public uint tracefacet_id;
	public facetT? tracefacet;
	public uint tracevertex_id;
	public vertexT? tracevertex;
	public vertexT? vertex_list;
	public vertexT? vertex_tail;
	public vertexT? newvertex_list;
	public int num_facets;
	public int num_vertices;
	public int num_outside;
	public int num_good;
	public uint facet_id;
	public uint ridge_id;
	public uint vertex_id;
	public uint hulltime;
	public boolT ALLOWrestart;
	public int build_cnt;
	public qh_CENTER CENTERtype;
	public int furthest_id;
	public facetT? GOODclosest;
	public realT JOGGLEmax;
	public boolT maxoutdone;
	public realT max_outside;
	public realT max_vertex;
	public realT min_vertex;
	public boolT NEWfacets;
	public boolT findbestnew;
	public boolT findbest_notsharp;
	public boolT NOerrexit;
	public realT PRINTcradius;
	public realT PRINTradius;
	public boolT POSTmerging;
	public int printoutvar;
	public int printoutnum;
	public boolT QHULLfinished;
	public realT totarea;
	public realT totvol;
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
	public int maxline;
	public coordT* half_space;
	public coordT* temp_malloc;
	public boolT ERREXITcalled;
	public boolT firstcentrum;
	public realT last_low;
	public realT last_high;
	public realT last_newhigh;
	public uint lastreport;
	public int mergereport;
	public boolT old_randomdist;
	public int ridgeoutnum;
	public object? old_qhstat;
	public setT? old_tempstack;
	public setT? searchset;
}

public static unsafe partial class qhull
{
	public const boolT False = 0;
	public const boolT True = 1;

	public const boolT qh_ALL = True;
	public const boolT qh_NOupper = True;

	public const int qh_ERRnone = 0;
	public const int qh_ERRinput = 1;
	public const int qh_ERRsingular = 2;
	public const int qh_ERRprec = 3;
	public const int qh_ERRmem = 4;
	public const int qh_ERRqhull = 5;

	public const int qh_MAXnummerge = 511;

	public static string qh_version = "ipion 99/07/10";

	public static qhT qh_qh = new();
	public static qhT qh => qh_qh;

	public static facetT? otherfacet_(ridgeT ridge, facetT facet) => ((ridge.top == facet) ? ridge.bottom : ridge.top);

	public static int getid_(facetT? p) => (p != null) ? (int)(p.id) : -1;
	public static int getid_(ridgeT? p) => (p != null) ? (int)(p.id) : -1;
	public static int getid_(vertexT? p) => (p != null) ? (int)(p.id) : -1;

	public static void longjmp(jmp_buf env, int value) => throw new qh_longjmp(env, value == 0 ? 1 : value);
}
