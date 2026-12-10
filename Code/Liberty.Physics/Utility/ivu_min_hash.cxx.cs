using System.Runtime.CompilerServices;

namespace Liberty.Physics;

public partial class IVP_U_Min_Hash
{
	private static int sort_counter = 1;

	private int hash_index(object key)
	{
		int k = RuntimeHelpers.GetHashCode(key);
		uint x = (uint)(k * 101);
		uint y = (x >> 8) + (uint)(k * 1001);
		return (int)(y & (size - 1));
	}

	public IVP_U_Min_Hash(int sizei = 256)
	{
		size = (uint)sizei;

		elems = new IVP_U_Min_Hash_Elem[size];
		stadel = new IVP_U_Min_Hash_Elem[size * 2];
		counter = 0;
	}

	private void min_added_at_index(IVP_U_Min_Hash_Elem elem, int i)
	{
		uint height;
		IVP_DOUBLE val = elem.value;
		i += (int)size;
		stadel[i] = elem;
		for (height = size >> 1; height > 0; height >>= 1)
		{
			i = i >> 1;
			if (stadel[i] != null && val >= stadel[i].value)
			{
				break;
			}
			stadel[i] = elem;
		}
	}

	private void min_removed_at_index(IVP_U_Min_Hash_Elem elem, int i)
	{
		{
			IVP_U_Min_Hash_Elem new_min = elems[i];
			IVP_U_Min_Hash_Elem el;
			el = new_min;
			if (el != null)
			{
				for (el = el.next; el != null; el = el.next)
				{
					if (el.value < new_min.value ||
						(el.value == new_min.value && el.cmp_index < new_min.cmp_index))
					{
						new_min = el;
					}
				}
			}
			stadel[size + i] = new_min;
		}

		uint height;
		i += (int)size;
		for (height = size >> 1; height > 0; height >>= 1)
		{
			i = i >> 1;
			if (elem != stadel[i])
			{
				break;
			}
			int j = i * 2;
			if (stadel[j] == null)
			{
				stadel[i] = stadel[j + 1];
			}
			else if (stadel[j + 1] == null)
			{
				stadel[i] = stadel[j];
			}
			else
			{
				if (stadel[j].value < stadel[j + 1].value ||
					(stadel[j].value == stadel[j + 1].value && stadel[j].cmp_index < stadel[j + 1].cmp_index))
				{
					stadel[i] = stadel[j];
				}
				else
				{
					stadel[i] = stadel[j + 1];
				}
			}
		}
	}

	public void add(object elem, IVP_DOUBLE val)
	{
		int i = hash_index(elem);
		IVP_U_Min_Hash_Elem el = new IVP_U_Min_Hash_Elem();
		el.cmp_index = sort_counter++;
		el.elem = elem;
		el.next = elems[i];
		elems[i] = el;
		el.value = val;
		counter++;
		if (stadel[size + i] == null || val < stadel[size + i].value)
		{
			this.min_added_at_index(el, i);
		}
	}

	public void remove(object elem)
	{
		int i = hash_index(elem);
		IVP_U_Min_Hash_Elem el, last_el;
		last_el = null;
		for (el = elems[i]; el != null; el = el.next)
		{
			if (el.elem == elem)
			{
				if (last_el != null)
				{
					last_el.next = el.next;
				}
				else
				{
					elems[i] = el.next;
				}
				if (el == stadel[size + i])
				{
					min_removed_at_index(el, i);
				}
				el = null;
				counter--;
				return;
			}
			last_el = el;
		}
	}

	public void remove_min()
	{
		object min = this.find_min_elem();
		if (min != null)
		{
			this.remove(min);
		}
	}
}
