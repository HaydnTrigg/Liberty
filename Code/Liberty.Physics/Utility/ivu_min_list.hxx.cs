global using static Liberty.Physics.ivu_min_list;
global using IVP_U_MINLIST_FIXED_POINT = float;
global using IVP_U_MINLIST_INDEX = uint;

using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public static class ivu_min_list
{
	public const IVP_U_MINLIST_FIXED_POINT IVP_U_MINLIST_MAXVALUE = 1e10f;
	public const int IVP_U_MINLIST_UNUSED = (1 << 16) - 1;
	public const int IVP_U_MINLIST_LONG_UNUSED = (1 << 16) - 2;
	public const int IVP_U_MINLIST_MAX_ALLOCATION = (1 << 16) - 4;
}

public struct IVP_U_Min_List_Element
{
	public ushort long_next;
	public ushort long_prev;
	public ushort next;
	public ushort prev;
	public IVP_U_MINLIST_FIXED_POINT value;
	public object element;
}

public partial class IVP_U_Min_List
{
	internal ushort malloced_size;
	internal ushort free_list;
	internal IVP_U_Min_List_Element[] elems;

	public IVP_U_MINLIST_FIXED_POINT min_value;
	public ushort first_long;
	public ushort first_element;
	public ushort counter;

	public object find_min_elem()
	{
		return elems[first_element].element;
	}

	public IVP_BOOL has_elements()
	{
		return ivp_bool(counter > 0);
	}

	public IVP_U_MINLIST_FIXED_POINT find_min_value()
	{
		return min_value;
	}
}

public class IVP_U_Min_List_Enumerator
{
	private IVP_U_Min_List min_list;
	private IVP_U_MINLIST_INDEX loop_elem;

	public IVP_U_Min_List_Enumerator(IVP_U_Min_List mh)
	{
		min_list = mh;
		loop_elem = mh.first_element;
	}

	public object get_next_element()
	{
		object e;
		if (loop_elem != IVP_U_MINLIST_UNUSED)
		{
			e = min_list.elems[loop_elem].element;
			loop_elem = min_list.elems[loop_elem].next;
		}
		else
		{
			e = null;
		}
		return e;
	}

	public ref IVP_U_Min_List_Element get_next_element_header()
	{
		if (loop_elem != IVP_U_MINLIST_UNUSED)
		{
			ref IVP_U_Min_List_Element el = ref min_list.elems[loop_elem];
			loop_elem = el.next;
			return ref el;
		}
		else
		{
			return ref Unsafe.NullRef<IVP_U_Min_List_Element>();
		}
	}

	public object get_next_element_lt(IVP_FLOAT max_limit)
	{
		object e;
		if (loop_elem != IVP_U_MINLIST_UNUSED)
		{
			ref IVP_U_Min_List_Element el = ref min_list.elems[loop_elem];
			if (el.value >= max_limit) return null;
			loop_elem = min_list.elems[loop_elem].next;
			e = el.element;
		}
		else
		{
			e = null;
		}
		return e;
	}
}
