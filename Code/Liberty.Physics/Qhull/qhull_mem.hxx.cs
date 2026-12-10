global using ptr_intT = nuint;
global using static Liberty.Physics.qhull_mem;

namespace Liberty.Physics;

public sealed unsafe class qhmemT
{
	public int BUFsize;
	public int BUFinit;
	public int TABLEsize;
	public int NUMsizes;
	public int LASTsize;
	public int ALIGNmask;
	public int* sizetable;
	public int* indextable;
	public byte* shortblocks;
	public setT? tempstack;
	public FILE? ferr;
	public int IStracing;
	public int cntquick;
	public int cntshort;
	public int cntlong;
	public int curlong;
	public int freeshort;
	public int freelong;
	public int totshort;
	public int totlong;
	public int maxlong;
	public int cntlarger;
	public int totlarger;
}

public static partial class qhull_mem
{
	public const int qhmem_ERRmem = 4;
	public const int qhmem_ERRqhull = 5;

	public static qhmemT qhmem = new();

	public static int sizeof_facetT => System.IntPtr.Size == 8 ? 120 : 88;
	public static int sizeof_vertexT => System.IntPtr.Size == 8 ? 40 : 24;
	public static int sizeof_ridgeT => System.IntPtr.Size == 8 ? 32 : 16;
	public static int sizeof_mergeT => System.IntPtr.Size == 8 ? 32 : 24;
	public static int sizeof_hashentryT => System.IntPtr.Size == 8 ? 24 : 12;
	public static int sizeof_setT => 2 * System.IntPtr.Size;
}
