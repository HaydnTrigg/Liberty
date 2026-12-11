using System;

namespace Liberty.Physics;

internal static class qhull_mem_cxx
{
	internal static int qh_intcompare(int i, int j)
	{
		return (i - j);
	}
}

public static partial class qhull_mem
{

	public static void qh_memfreeshort()
	{
		qhmem = new qhmemT();
	}

	public static void qh_meminit()
	{
		qhmem = new qhmemT();
	}

	public static void qh_meminitbuffers(int alignment, int numsizes, int bufsize, int bufinit)
	{
		qhmem.NUMsizes = numsizes;
		qhmem.BUFsize = bufsize;
		qhmem.BUFinit = bufinit;
		qhmem.ALIGNmask = alignment - 1;
		if ((qhmem.ALIGNmask & ~qhmem.ALIGNmask) != 0)
		{
			ivp_message($"qhull internal error (qh_meminit): memory alignment {alignment} is not a power of 2\n");
			qh_errexit(qhmem_ERRqhull);
		}
		qhmem.sizetable = new int[numsizes];
	}

	public static void qh_memsetup()
	{
		int k, i;

		qsort(qhmem.sizetable.AsSpan(0, qhmem.TABLEsize), qhull_mem_cxx.qh_intcompare);
		qhmem.LASTsize = qhmem.sizetable[qhmem.TABLEsize - 1];
		if (qhmem.LASTsize >= qhmem.BUFsize || qhmem.LASTsize >= qhmem.BUFinit)
		{
			ivp_message($"qhull error (qh_memsetup): largest mem size {qhmem.LASTsize} is >= buffer size {qhmem.BUFsize} or initial buffer size {qhmem.BUFinit}\n");
			qh_errexit(qhmem_ERRmem);
		}
		qhmem.indextable = new int[qhmem.LASTsize + 1];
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
			qh_errexit(qhmem_ERRqhull);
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
