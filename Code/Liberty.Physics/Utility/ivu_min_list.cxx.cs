namespace Liberty.Physics;

public partial class IVP_U_Min_List
{
	public IVP_U_Min_List(int start_size = 4)
	{
		malloced_size = (ushort)start_size;
		counter = 0;
		elems = new IVP_U_Min_List_Element[malloced_size];
		uint i = 0;
		free_list = (ushort)i;
		for (; i < malloced_size; i++)
		{
			elems[i].next = (ushort)(i + 1);
		}

		elems[malloced_size - 1].next = IVP_U_MINLIST_UNUSED;
		first_element = IVP_U_MINLIST_UNUSED;

		first_long = IVP_U_MINLIST_UNUSED;
		min_value = IVP_U_MINLIST_MAXVALUE;
	}

	public IVP_U_MINLIST_INDEX add(object elem, IVP_U_MINLIST_FIXED_POINT value)
	{
		IVP_U_MINLIST_INDEX return_index;
		counter += 1;
		int e;

		if (free_list != IVP_U_MINLIST_UNUSED)
		{
			return_index = free_list;
			e = free_list;
			free_list = elems[e].next;
		}
		else
		{
			uint i;
			IVP_U_Min_List_Element[] new_elems = new IVP_U_Min_List_Element[2 * (malloced_size + 1)];

			for (i = 0; i < malloced_size; i++)
			{
				new_elems[i] = elems[i];
			}

			malloced_size = (ushort)(malloced_size * 2 + 1);

			elems = new_elems;
			return_index = i;
			e = (int)i++;
			free_list = (ushort)i;

			for (; i < malloced_size; i++)
			{
				elems[i].next = (ushort)(i + 1);
			}

			elems[malloced_size - 1].next = IVP_U_MINLIST_UNUSED;
		}

		elems[e].element = elem;
		elems[e].value = value;

		elems[e].long_next = IVP_U_MINLIST_LONG_UNUSED;

		if (value <= min_value)
		{
			min_value = value;
			elems[e].next = first_element;
			if (first_element != IVP_U_MINLIST_UNUSED)
			{
				elems[first_element].prev = (ushort)return_index;
			}
			first_element = (ushort)return_index;

			elems[e].prev = IVP_U_MINLIST_UNUSED;

			return return_index;
		}

		int lastj = first_element;

		int lo = first_long;
		int max_cmp_len = 3;
		while (lo != IVP_U_MINLIST_UNUSED)
		{
			ref IVP_U_Min_List_Element flong = ref elems[lo];
			if (flong.value >= value)
			{
				break;
			}
			max_cmp_len++;
			lastj = lo;
			lo = flong.long_next;
		}

		int firstj_after = lastj;
		int count_cmp = 0;

		int f = lastj;
		int j;
		bool inserted = false;
		for (j = elems[f].next; j != IVP_U_MINLIST_UNUSED; j = elems[f].next)
		{
			f = j;

			count_cmp++;
			if (value > elems[f].value)
			{
				lastj = j;
				continue;
			}
			int l = lastj;
			elems[e].next = elems[l].next;
			elems[j].prev = (ushort)return_index;
			elems[e].prev = (ushort)lastj;
			elems[l].next = (ushort)return_index;
			inserted = true;
			break;
		}
		if (!inserted)
		{
			elems[e].next = (ushort)j;
			elems[e].prev = (ushort)lastj;
			elems[f].next = (ushort)return_index;
		}

		if (count_cmp > max_cmp_len)
		{
			int new_long_pos = firstj_after;

			for (int k = 2; k < max_cmp_len; k++)
			{
				new_long_pos = elems[new_long_pos].next;
			}

			int next_of_first = elems[firstj_after].long_next;
			ref IVP_U_Min_List_Element nl = ref elems[new_long_pos];

			if (next_of_first != IVP_U_MINLIST_LONG_UNUSED)
			{
				nl.long_next = (ushort)next_of_first;
				nl.long_prev = (ushort)firstj_after;
				if (next_of_first != IVP_U_MINLIST_UNUSED)
				{
					elems[next_of_first].long_prev = (ushort)new_long_pos;
				}
				elems[firstj_after].long_next = (ushort)new_long_pos;
			}
			else
			{
				nl.long_next = first_long;
				nl.long_prev = IVP_U_MINLIST_UNUSED;
				if (first_long != IVP_U_MINLIST_UNUSED)
				{
					elems[first_long].long_prev = (ushort)new_long_pos;
				}
				first_long = (ushort)new_long_pos;
			}
		}

		return return_index;
	}

	public void remove_minlist_elem(IVP_U_MINLIST_INDEX index)
	{
		ref IVP_U_Min_List_Element e = ref elems[index];
		uint prev = e.prev;
		uint next = e.next;
		if (prev != IVP_U_MINLIST_UNUSED)
		{
			elems[prev].next = (ushort)next;
			if (next != IVP_U_MINLIST_UNUSED)
			{
				elems[next].prev = (ushort)prev;
			}
		}
		else
		{
			first_element = (ushort)next;
			if (next != IVP_U_MINLIST_UNUSED)
			{
				elems[next].prev = (ushort)prev;
				min_value = elems[next].value;
			}
			else
			{
				min_value = IVP_U_MINLIST_MAXVALUE;
			}
		}

		uint long_next = e.long_next;
		if (long_next != IVP_U_MINLIST_LONG_UNUSED)
		{
			uint long_prev = e.long_prev;
			if (long_next != IVP_U_MINLIST_UNUSED)
			{
				elems[long_next].long_prev = (ushort)long_prev;
			}

			if (long_prev == IVP_U_MINLIST_UNUSED)
			{
				first_long = (ushort)long_next;
			}
			else
			{
				elems[long_prev].long_next = (ushort)long_next;
			}
		}

		counter -= 1;
		e.next = free_list;
		free_list = (ushort)index;
	}
}
