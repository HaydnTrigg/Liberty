using System.Collections.Generic;

namespace Liberty.Physics.Utility;

internal static class ListExtensions
{
	public static void RemoveLast<T>(this List<T> list, T element) => list.RemoveAt(list.LastIndexOf(element));

	public static void SwapElements<T>(this List<T> list, int firstIndex, int secondIndex) =>
		(list[firstIndex], list[secondIndex]) = (list[secondIndex], list[firstIndex]);
}
