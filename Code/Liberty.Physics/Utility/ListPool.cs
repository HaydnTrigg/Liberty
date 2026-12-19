using System.Collections.Generic;

namespace Liberty.Physics.Utility;

internal static class ListPool<T>
{
	private static readonly Stack<List<T>> s_free = new();

	public static List<T> Rent() => s_free.TryPop(out List<T>? list) ? list : [];

	public static void Return(List<T> list)
	{
		list.Clear();
		s_free.Push(list);
	}
}
