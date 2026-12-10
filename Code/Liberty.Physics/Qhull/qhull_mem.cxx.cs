using System.Runtime.InteropServices;

namespace Liberty.Physics;

internal static unsafe class qhull_mem_cxx
{
	internal static int qh_intcompare(int i, int j)
	{
		return (i - j);
	}

	internal static readonly int SHORTheader = 2 * sizeof(nint) < 16 ? 16 : 2 * sizeof(nint);
}

public static unsafe partial class qhull_mem
{

	public static void* qh_memalloc(int insize)
	{
		int index;
		int outsize;
		void* @object;

		if ((uint)insize <= (uint)qhmem.LASTsize)
		{
			index = qhmem.indextable[insize];
			outsize = qhmem.sizetable[index];
			qhmem.cntshort++;
			qhmem.totshort += outsize;
			byte* block = (byte*)NativeMemory.Alloc((nuint)(qhull_mem_cxx.SHORTheader + outsize));
			((byte**)block)[0] = null;
			((byte**)block)[1] = qhmem.shortblocks;
			if (qhmem.shortblocks != null)
				((byte**)qhmem.shortblocks)[0] = block;
			qhmem.shortblocks = block;
			@object = block + qhull_mem_cxx.SHORTheader;
			return @object;
		}
		else
		{
			if (qhmem.indextable == null)
			{
				ivp_message("qhull internal error (qh_memalloc): qhmem has not been initialized.\n");
				qh_errexit(qhmem_ERRqhull, null, null);
			}
			outsize = insize;
			qhmem.cntlong++;
			qhmem.curlong++;
			qhmem.totlong += outsize;
			if (qhmem.maxlong < qhmem.totlong)
				qhmem.maxlong = qhmem.totlong;
			if ((@object = p_malloc((uint)outsize)) == null)
			{
				ivp_message("qhull error (qh_memalloc): insufficient memory\n");
				qh_errexit(qhmem_ERRmem, null, null);
			}
			if (qhmem.IStracing >= 5)
				ivp_message($"qh_memalloc long: {outsize} bytes at {(nint)@object:X8}\n");
		}
		return (@object);
	}

	public static void qh_memfree(void* @object, int size)
	{
		if (@object == null)
			return;
		if (size <= qhmem.LASTsize)
		{
			qhmem.freeshort++;
			byte* block = (byte*)@object - qhull_mem_cxx.SHORTheader;
			byte* previous = ((byte**)block)[0];
			byte* next = ((byte**)block)[1];
			if (previous != null)
				((byte**)previous)[1] = next;
			else
				qhmem.shortblocks = next;
			if (next != null)
				((byte**)next)[0] = previous;
			NativeMemory.Free(block);
		}
		else
		{
			qhmem.freelong++;
			qhmem.totlong -= size;
			p_free(@object);
			if (qhmem.IStracing >= 5)
				ivp_message($"qh_memfree long: {size} bytes at {(nint)@object:X8}\n");
		}
	}

	public static void qh_memfreeshort(ref int curlong, ref int totlong)
	{
		byte* buffer, nextbuffer;

		curlong = qhmem.cntlong - qhmem.freelong;
		totlong = qhmem.totlong;
		for (buffer = qhmem.shortblocks; buffer != null; buffer = nextbuffer)
		{
			nextbuffer = ((byte**)buffer)[1];
			NativeMemory.Free(buffer);
		}
		qhmem.shortblocks = null;
		if (qhmem.LASTsize != 0)
		{
			p_free(qhmem.indextable);
			p_free(qhmem.sizetable);
		}
		qhmem = new qhmemT();
	}

	public static void qh_meminit(FILE? ferr)
	{
		qhmem = new qhmemT();
		qhmem.ferr = ferr;
	}

	public static void qh_meminitbuffers(int tracelevel, int alignment, int numsizes, int bufsize, int bufinit)
	{
		qhmem.IStracing = tracelevel;
		qhmem.NUMsizes = numsizes;
		qhmem.BUFsize = bufsize;
		qhmem.BUFinit = bufinit;
		qhmem.ALIGNmask = alignment - 1;
		if ((qhmem.ALIGNmask & ~qhmem.ALIGNmask) != 0)
		{
			ivp_message($"qhull internal error (qh_meminit): memory alignment {alignment} is not a power of 2\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		qhmem.sizetable = (int*)p_calloc(numsizes, sizeof(int));
		if (qhmem.sizetable == null)
		{
			ivp_message("qhull error (qh_meminit): insufficient memory\n");
			qh_errexit(qhmem_ERRmem, null, null);
		}
		if (qhmem.IStracing >= 1)
			ivp_message($"qh_meminitbuffers: memory initialized with alignment {alignment}\n");
	}

	public static void qh_memsetup()
	{
		int k, i;

		qsort(new System.Span<int>(qhmem.sizetable, qhmem.TABLEsize), qhull_mem_cxx.qh_intcompare);
		qhmem.LASTsize = qhmem.sizetable[qhmem.TABLEsize - 1];
		if (qhmem.LASTsize >= qhmem.BUFsize || qhmem.LASTsize >= qhmem.BUFinit)
		{
			ivp_message($"qhull error (qh_memsetup): largest mem size {qhmem.LASTsize} is >= buffer size {qhmem.BUFsize} or initial buffer size {qhmem.BUFinit}\n");
			qh_errexit(qhmem_ERRmem, null, null);
		}
		if ((qhmem.indextable = (int*)p_malloc((uint)((qhmem.LASTsize + 1) * sizeof(int)))) == null)
		{
			ivp_message("qhull error (qh_memsetup): insufficient memory\n");
			qh_errexit(qhmem_ERRmem, null, null);
		}
		for (k = qhmem.LASTsize + 1; k-- != 0;)
			qhmem.indextable[k] = k;
		i = 0;
		for (k = 0; k <= qhmem.LASTsize; k++)
		{
			if (qhmem.indextable[k] <= qhmem.sizetable[i])
				qhmem.indextable[k] = i;
			else
				qhmem.indextable[k] = ++i;
		}
	}

	public static void qh_memsize(int size)
	{
		int k;

		if (qhmem.LASTsize != 0)
		{
			ivp_message("qhull error (qh_memsize): called after qhmem_setup\n");
			qh_errexit(qhmem_ERRqhull, null, null);
		}
		size = (size + qhmem.ALIGNmask) & ~qhmem.ALIGNmask;
		for (k = qhmem.TABLEsize; k-- != 0;)
		{
			if (qhmem.sizetable[k] == size)
				return;
		}
		if (qhmem.TABLEsize < qhmem.NUMsizes)
			qhmem.sizetable[qhmem.TABLEsize++] = size;
		else
			ivp_message($"qhull warning (memsize): free list table has room for only {qhmem.NUMsizes} sizes\n");
	}
}
