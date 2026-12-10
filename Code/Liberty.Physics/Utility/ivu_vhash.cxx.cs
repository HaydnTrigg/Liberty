namespace Liberty.Physics;

public abstract partial class IVP_VHash
{
	protected IVP_VHash(int size_i)
	{
		size_mm = size_i - 1;
		nelems = 0;
		dont_free = IVP_FALSE;
		elems = new IVP_VHash_Elem[size_i];
	}

	private void rehash(int new_size)
	{
		IVP_VHash_Elem[] old_elems = elems;
		int old_size = size_mm + 1;

		size_mm = new_size - 1;
		elems = new IVP_VHash_Elem[new_size];

		int e = 0;
		uint old_nelems = nelems;
		for (int i = old_size - 1; i >= 0; i--)
		{
			if (old_elems[e].elem != null)
			{
				this.add_elem(old_elems[e].elem, (int)old_elems[e].hash_index);
			}
			e++;
		}
		nelems = old_nelems;

		dont_free = IVP_FALSE;
	}

	public void add_elem(object elem, int hash_index)
	{
		if ((int)(nelems + nelems) > size_mm)
		{
			this.rehash(size_mm + size_mm + 2);
		}

		int index = (int)((uint)hash_index & (uint)size_mm);
		int pos = index;
		nelems++;
		for (; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Elem e = ref elems[pos];
			if (e.elem == null) break;
			int e_index = (int)(e.hash_index & (uint)size_mm);
			if (index >= e_index) continue;

			object h_e = e.elem;
			int h_i = (int)e.hash_index;
			e.elem = elem;
			e.hash_index = (uint)hash_index;
			elem = h_e;
			hash_index = h_i;
			index = e_index;
		}
		elems[pos].elem = elem;
		elems[pos].hash_index = (uint)hash_index;
	}

	public object remove_elem(object elem, uint hash_index)
	{
		int index = (int)(hash_index & (uint)size_mm);
		int pos = index;

		for (; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Elem e = ref elems[pos];
			if (e.elem == null) throw ivp_fatal_error();
			if ((e.hash_index | IVP_VHASH_TOUCH_BIT) != hash_index) continue;
			if (compare(e.elem, elem) == IVP_TRUE)
			{
				break;
			}
		}
		elem = elems[pos].elem;
		nelems--;
		int last_pos = pos;

		int ideal_pos_of_last_element = size_mm;
		if (elems[size_mm].elem != null)
		{
			ideal_pos_of_last_element = (int)(elems[size_mm].hash_index & (uint)size_mm);
		}

		for (pos = (pos + 1) & size_mm; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Elem en = ref elems[pos];
			if (en.elem == null) break;
			int ideal_pos = (int)(en.hash_index & (uint)size_mm);

			if (pos > last_pos)
			{
				if (ideal_pos < ideal_pos_of_last_element)
				{
					if (ideal_pos > last_pos) continue;
				}
				else if (ideal_pos == ideal_pos_of_last_element)
				{
					if (ideal_pos <= pos)
					{
						if (ideal_pos > last_pos) continue;
					}
					else
					{
					}
				}
			}
			else
			{
				if (last_pos != size_mm) break;
				if (ideal_pos < ideal_pos_of_last_element) continue;
			}

			elems[last_pos] = en;
			last_pos = pos;
		}
		elems[last_pos].elem = null;
		elems[last_pos].hash_index = 0;

		return elem;
	}

	public object find_elem(object elem, uint hash_index)
	{
		int pos = (int)(hash_index & (uint)size_mm);

		for (; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Elem e = ref elems[pos];
			if (e.elem == null) break;
			if ((e.hash_index | IVP_VHASH_TOUCH_BIT) != hash_index) continue;
			if (compare(e.elem, elem) == IVP_FALSE)
			{
				continue;
			}
			return e.elem;
		}
		return null;
	}
}

public partial class IVP_VHash_Store<TValue>
{
	public IVP_VHash_Store(int size_i)
	{
		size = size_i;
		size_mm = size_i - 1;
		nelems = 0;
		elems_store = new IVP_VHash_Store_Elem<TValue>[size_i];
	}

	private void rehash(int new_size)
	{
		IVP_VHash_Store_Elem<TValue>[] old_elems = elems_store;
		int old_size = size;

		size = new_size;
		size_mm = new_size - 1;
		elems_store = new IVP_VHash_Store_Elem<TValue>[new_size];

		int e = 0;
		int old_nelems = nelems;
		for (int i = old_size - 1; i >= 0; i--)
		{
			if (!is_empty(old_elems[e].elem))
			{
				this.add_elem(old_elems[e].key_elem, old_elems[e].elem, (int)old_elems[e].hash_index);
			}
			e++;
		}
		nelems = old_nelems;
	}

	public void add_elem(object key_elem, TValue elem)
	{
		int hash_val = void_pointer_to_index(key_elem);
		add_elem(key_elem, elem, hash_val);
	}

	public void add_elem(object key_elem, TValue elem, int hash_index)
	{
		if (nelems + nelems >= size)
		{
			this.rehash(size + size);
		}

		int index = hash_index & size_mm;
		int pos = index;
		nelems++;
		for (; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Store_Elem<TValue> e = ref elems_store[pos];
			if (e.key_elem == null) break;
			int e_index = (int)(e.hash_index & (uint)size_mm);
			if (index >= e_index) continue;

			object h_ke = e.key_elem;
			TValue h_e = e.elem;
			int h_i = (int)e.hash_index;
			e.key_elem = key_elem;
			e.elem = elem;
			e.hash_index = (uint)hash_index;
			key_elem = h_ke;
			elem = h_e;
			hash_index = h_i;
			index = e_index;
		}
		elems_store[pos].key_elem = key_elem;
		elems_store[pos].elem = elem;
		elems_store[pos].hash_index = (uint)hash_index;
	}

	public TValue remove_elem(object key_elem)
	{
		int hash_val = void_pointer_to_index(key_elem);
		return remove_elem(key_elem, (uint)hash_val);
	}

	public TValue remove_elem(object key_elem, uint hash_index)
	{
		int index = (int)(hash_index & (uint)size_mm);
		int pos = index;

		for (; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Store_Elem<TValue> e = ref elems_store[pos];
			if ((e.hash_index | IVP_VHASH_TOUCH_BIT) != hash_index) continue;
			if (compare_store_hash(e.key_elem, key_elem) == IVP_TRUE)
			{
				break;
			}
		}
		TValue elem;
		elem = elems_store[pos].elem;
		nelems--;
		int last_pos = pos;

		int ideal_pos_of_last_element = size_mm;
		if (elems_store[size_mm].key_elem != null)
		{
			ideal_pos_of_last_element = (int)(elems_store[size_mm].hash_index & (uint)size_mm);
		}

		for (pos = (pos + 1) & size_mm; ; pos = (pos + 1) & size_mm)
		{
			ref IVP_VHash_Store_Elem<TValue> en = ref elems_store[pos];
			if (en.key_elem == null) break;
			int ideal_pos = (int)(en.hash_index & (uint)size_mm);

			if (pos > last_pos)
			{
				if (ideal_pos < ideal_pos_of_last_element)
				{
					if (ideal_pos > last_pos) continue;
				}
				else if (ideal_pos == ideal_pos_of_last_element)
				{
					if (ideal_pos <= pos)
					{
						if (ideal_pos > last_pos) continue;
					}
					else
					{
					}
				}
			}
			else
			{
				if (last_pos != size_mm) break;
				if (ideal_pos < ideal_pos_of_last_element) continue;
			}

			elems_store[last_pos] = en;
			last_pos = pos;
		}
		elems_store[last_pos].key_elem = null;
		elems_store[last_pos].hash_index = 0;

		return elem;
	}

	public TValue find_elem(object key_elem)
	{
		uint hash_index = (uint)void_pointer_to_index(key_elem);
		return find_elem(key_elem, hash_index);
	}

	public TValue find_elem(object key_elem, uint hash_index)
	{
		int pos = (int)(hash_index & (uint)size_mm);
		int searched_so_far = 0;

		for (; ; pos = (pos + 1) & size_mm)
		{
			if (searched_so_far >= size) break;
			searched_so_far++;
			ref IVP_VHash_Store_Elem<TValue> e = ref elems_store[pos];
			if (is_empty(e.elem)) break;
			if ((e.hash_index | IVP_VHASH_TOUCH_BIT) != hash_index) continue;
			if (compare_store_hash(e.key_elem, key_elem) == IVP_FALSE)
			{
				continue;
			}
			return e.elem;
		}
		return default;
	}

	public void change_elem(object key_elem, TValue new_value)
	{
		uint hash_index = (uint)void_pointer_to_index(key_elem);
		int pos = (int)(hash_index & (uint)size_mm);
		int searched_so_far = 0;

		for (; ; pos = (pos + 1) & size_mm)
		{
			if (searched_so_far >= size) break;
			searched_so_far++;
			ref IVP_VHash_Store_Elem<TValue> e = ref elems_store[pos];
			if (is_empty(e.elem)) break;
			if ((e.hash_index | IVP_VHASH_TOUCH_BIT) != hash_index) continue;
			if (compare_store_hash(e.key_elem, key_elem) == IVP_FALSE)
			{
				continue;
			}
			e.elem = new_value;
			return;
		}
		return;
	}
}
