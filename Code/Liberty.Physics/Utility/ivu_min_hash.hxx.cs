namespace Liberty.Physics;

public class IVP_U_Min_Hash_Elem
{
	public IVP_U_Min_Hash_Elem next;
	public IVP_DOUBLE value;
	public int cmp_index;
	public object elem;
}

public partial class IVP_U_Min_Hash
{
	internal uint size;
	private IVP_U_Min_Hash_Elem[] stadel;
	internal IVP_U_Min_Hash_Elem[] elems;

	public int counter;

	public object find_min_elem() { if (stadel[1] == null) return null; else return stadel[1].elem; }
	public IVP_DOUBLE find_min_value() { return stadel[1].value; }
}

public class IVP_U_Min_Hash_Enumerator
{
	private IVP_U_Min_Hash min_hash;
	private IVP_U_Min_Hash_Elem loop_elem;
	private int loop_index;

	public IVP_U_Min_Hash_Enumerator(IVP_U_Min_Hash mh)
	{
		min_hash = mh;
		loop_elem = null;
		loop_index = -1;
	}

	public object get_next_element()
	{
		if (loop_elem != null)
		{
			loop_elem = loop_elem.next;
		}
		while (loop_elem == null)
		{
			loop_index++;
			if (loop_index >= (int)min_hash.size) return null;
			loop_elem = min_hash.elems[loop_index];
		}
		return loop_elem.elem;
	}

	public object get_next_element_lt(IVP_DOUBLE max_limit)
	{
		while (true)
		{
			if (loop_elem != null)
			{
				loop_elem = loop_elem.next;
			}
			while (loop_elem == null)
			{
				loop_index++;
				if (loop_index >= (int)min_hash.size) return null;
				loop_elem = min_hash.elems[loop_index];
			}
			if (loop_elem.value < max_limit)
			{
				return loop_elem.elem;
			}
		}
	}
}
