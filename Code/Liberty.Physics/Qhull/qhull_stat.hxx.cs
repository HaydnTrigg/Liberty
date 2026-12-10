global using static Liberty.Physics.qhull_stat;
global using static Liberty.Physics.statistics;
global using static Liberty.Physics.ztypes;

namespace Liberty.Physics;

public enum statistics
{
	Zacoplanar,
	Wacoplanarmax,
	Wacoplanartot,
	Zangle,
	Wangle,
	Wanglemax,
	Wanglemin,
	Zangletests,
	Wareatot,
	Wareamax,
	Wareamin,
	Zavoidold,
	Wavoidoldmax,
	Wavoidoldtot,
	Zback0,
	Zbestcentrum,
	Zbestdist,
	Zcentrumtests,
	Zcheckpart,
	Zcomputefurthest,
	Zconcave,
	Wconcavemax,
	Wconcavetot,
	Zconcaveridges,
	Zconcaveridge,
	Zcoplanar,
	Wcoplanarmax,
	Wcoplanartot,
	Zcoplanarangle,
	Zcoplanarcentrum,
	Zcoplanarhorizon,
	Zcoplanarinside,
	Zcoplanarpart,
	Zcoplanarridges,
	Wcpu,
	Zcyclefacetmax,
	Zcyclefacettot,
	Zcyclehorizon,
	Zcyclevertex,
	Zdegen,
	Wdegenmax,
	Wdegentot,
	Zdegenvertex,
	Zdelfacetdup,
	Zdelridge,
	Zdelvertextot,
	Zdelvertexmax,
	Zdetsimplex,
	Zdistcheck,
	Zdistconvex,
	Zdistgood,
	Zdistio,
	Zdistplane,
	Zdiststat,
	Zdistvertex,
	Zdistzero,
	Zdoc1,
	Zdoc2,
	Zdoc3,
	Zdoc4,
	Zdoc5,
	Zdoc6,
	Zdoc7,
	Zdoc8,
	Zdoc9,
	Zdoc10,
	Zdoc11,
	Zdropdegen,
	Zdropneighbor,
	Zdupflip,
	Zduplicate,
	Wduplicatemax,
	Wduplicatetot,
	Zdupridge,
	Zdupsame,
	Zfindfail,
	Zflipped,
	Wflippedmax,
	Wflippedtot,
	Zflippedfacets,
	Zgauss0,
	Zgoodfacet,
	Zhashlookup,
	Zhashridge,
	Zhashridgetest,
	Zhashtests,
	Zinsidevisible,
	Zintersect,
	Zintersectfail,
	Zintersectmax,
	Zintersectnum,
	Zintersecttot,
	Zmaxneighbors,
	Wmaxout,
	Wmaxoutside,
	Zmaxridges,
	Zmaxvertex,
	Zmaxvertices,
	Zmaxvneighbors,
	Zmemfacets,
	Zmempoints,
	Zmemridges,
	Zmemvertices,
	Zmergeflipdup,
	Zmergehorizon,
	Zmergeinittot,
	Zmergeinitmax,
	Zmergeinittot2,
	Zmergeintohorizon,
	Zmergenew,
	Zmergesettot,
	Zmergesetmax,
	Zmergesettot2,
	Zmergesimplex,
	Zmergevertex,
	Wmindenom,
	Wminvertex,
	Zminnorm,
	Zmultiridge,
	Znearlysingular,
	Zneighbor,
	Wnewbalance,
	Wnewbalance2,
	Znewfacettot,
	Znewfacetmax,
	Znewvertex,
	Wnewvertex,
	Wnewvertexmax,
	Znoarea,
	Znotgood,
	Znotgoodnew,
	Znotmax,
	Znumfacets,
	Znummergemax,
	Znummergetot,
	Znumneighbors,
	Znumridges,
	Znumvertices,
	Znumvisibility,
	Znumvneighbors,
	Zonehorizon,
	Zpartcoplanar,
	Zpartinside,
	Zpartition,
	Zpartitionall,
	Zpartnear,
	Zpbalance,
	Wpbalance,
	Wpbalance2,
	Zpostfacets,
	Zpremergetot,
	Zprocessed,
	Zremvertex,
	Zremvertexdel,
	Zrenameall,
	Zrenamepinch,
	Zrenameshare,
	Zretry,
	Wretrymax,
	Zridge,
	Wridge,
	Wridgemax,
	Zridge0,
	Wridge0,
	Wridge0max,
	Zridgemid,
	Wridgemid,
	Wridgemidmax,
	Zridgeok,
	Wridgeok,
	Wridgeokmax,
	Zsearchpoints,
	Zsetplane,
	Ztestvneighbor,
	Ztotcheck,
	Ztothorizon,
	Ztotmerge,
	Ztotpartcoplanar,
	Ztotpartition,
	Ztotridges,
	Ztotvertices,
	Ztotvisible,
	Wvertexmax,
	Wvertexmin,
	Zvertexridge,
	Zvertexridgetot,
	Zvertexridgemax,
	Zvertices,
	Zvisfacettot,
	Zvisfacetmax,
	Zvisvertextot,
	Zvisvertexmax,
	Zwidefacet,
	Zwidevertices,
	ZEND
}

public enum ztypes { zdoc, zinc, zadd, zmax, zmin, ZTYPEreal, wadd, wmax, wmin, ZTYPEend }

public struct intrealT
{
	public int i;
	public realT r;
}

public sealed class qhstatT
{
	public intrealT[] stats = new intrealT[(int)ZEND];
	public byte[] id = new byte[(int)ZEND + 10];
	public string?[] doc = new string?[(int)ZEND];
	public short[] count = new short[(int)ZEND];
	public sbyte[] type = new sbyte[(int)ZEND];
	public sbyte[] printed = new sbyte[(int)ZEND];
	public intrealT[] init = new intrealT[(int)ZTYPEend];
	public int next;
	public int precision;
	public int vridges;
	public int tempi;
	public realT tempr;
}

public static partial class qhull_stat
{
	public static qhstatT qh_qhstat = new();
	public static qhstatT qhstat => qh_qhstat;

	public static void zzdef_(ztypes stype, statistics name, string? @string, int cnt)
	{
		qhstat.id[qhstat.next++] = (byte)name;
		qhstat.doc[(int)name] = @string; qhstat.count[(int)name] = (short)cnt; qhstat.type[(int)name] = (sbyte)stype;
	}
	public static void zdef_(ztypes stype, statistics name, string? @string, int cnt)
	{
		qhstat.id[qhstat.next++] = (byte)name;
		qhstat.doc[(int)name] = @string; qhstat.count[(int)name] = (short)cnt; qhstat.type[(int)name] = (sbyte)stype;
	}

	public static void zzinc_(statistics id) { qhstat.stats[(int)id].i++; }
	public static void zinc_(statistics id) { qhstat.stats[(int)id].i++; }

	public static void zzadd_(statistics id, int val) { qhstat.stats[(int)id].i += (val); }
	public static void wwadd_(statistics id, realT val) { qhstat.stats[(int)id].r += (val); }
	public static void zadd_(statistics id, int val) { qhstat.stats[(int)id].i += (val); }
	public static void wadd_(statistics id, realT val) { qhstat.stats[(int)id].r += (val); }

	public static ref int zzval_(statistics id) => ref (qhstat.stats[(int)id]).i;
	public static ref realT wwval_(statistics id) => ref (qhstat.stats[(int)id]).r;
	public static ref int zval_(statistics id) => ref (qhstat.stats[(int)id]).i;
	public static ref realT wval_(statistics id) => ref (qhstat.stats[(int)id]).r;

	public static void wwmax_(statistics id, realT val) { if ((qhstat.stats[(int)id].r) < ((val))) (qhstat.stats[(int)id].r) = ((val)); }
	public static void zmax_(statistics id, int val) { if ((qhstat.stats[(int)id].i) < ((val))) (qhstat.stats[(int)id].i) = ((val)); }
	public static void wmax_(statistics id, realT val) { if ((qhstat.stats[(int)id].r) < ((val))) (qhstat.stats[(int)id].r) = ((val)); }

	public static void zmin_(statistics id, int val) { if ((qhstat.stats[(int)id].i) > ((val))) (qhstat.stats[(int)id].i) = ((val)); }
	public static void wmin_(statistics id, realT val) { if ((qhstat.stats[(int)id].r) > ((val))) (qhstat.stats[(int)id].r) = ((val)); }
}
