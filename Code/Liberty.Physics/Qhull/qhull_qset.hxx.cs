global using static Liberty.Physics.qhull_qset;

using System;

namespace Liberty.Physics;

public struct setelemT
{
	public object? p;
	public int i
	{
		readonly get => p == null ? 0 : (int)p;
		set => p = value == 0 ? null : value;
	}
}

public sealed class setT
{
	public int maxsize;
	public setelemT[] e;

	public setT(int maxsize)
	{
		this.maxsize = maxsize;
		e = new setelemT[maxsize + 1];
	}
}

public static partial class qhull_qset
{
	public static int SETelemsize => IntPtr.Size;

	public static object? qh_pointelem(pointT[] point) => point;

	public static pointT[] qh_elempoint(object? elem) => (pointT[])elem;

	public static object? SETelem_(setT set, int n) => set.e[n].p;

	public static object? SETfirst_(setT set) => set.e[0].p;

	public static object? SETsecond_(setT set) => set.e[1].p;

	public static int SETreturnsize_(setT set)
	{
		int size;
		return ((size = set.e[set.maxsize].i) != 0) ? (--size) : (size = set.maxsize);
	}

}
