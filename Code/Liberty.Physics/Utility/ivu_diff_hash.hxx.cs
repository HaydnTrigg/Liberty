using System;

namespace Liberty.Physics;

public interface IVP_Diff_Hash_CMP<TBase, TSearch>
{
	static abstract int calc_hash_index(TSearch o);

	static abstract int calc_hash_index(TBase c, TSearch reference);

	static abstract IVP_BOOL are_equal(TBase c, TSearch search);
}

public ref struct IVP_Diff_Hash<TCmp, TBase, TSearch>
	where TCmp : IVP_Diff_Hash_CMP<TBase, TSearch>
	where TBase : class, IVP_U_FVector_Elem
{
	public Span<short> hash_to_vector_index;
	public int buffersize_minus_one;
	public IVP_BOOL private_buffer;
	public IVP_U_FVector<TBase> base_vector;
	public int n_found_objects;

	public IVP_Diff_Hash(IVP_U_FVector<TBase> @base, Span<short> buffer, int buffer_size, TSearch reference)
	{
		if (buffer_size <= @base.len())
		{
			private_buffer = IVP_TRUE;
			int x = buffer_size;
			while (x <= (@base.len() << 1)) x <<= 1;
			buffersize_minus_one = x - 1;
			hash_to_vector_index = new short[x];
		}
		else
		{
			private_buffer = IVP_FALSE;
			buffersize_minus_one = buffer_size - 1;
			hash_to_vector_index = buffer;
		}
		n_found_objects = 0;
		base_vector = @base;
		for (int i = buffersize_minus_one >> 1; i >= 0; i--)
		{
			hash_to_vector_index[2 * i] = -1;
			hash_to_vector_index[2 * i + 1] = -1;
		}

		{
			for (int i = base_vector.len() - 1; i >= 0; i--)
			{
				TBase b = base_vector.element_at(i);
				for (int index = TCmp.calc_hash_index(b, reference); ; index++)
				{
					index &= buffersize_minus_one;
					if (hash_to_vector_index[index] == -1)
					{
						hash_to_vector_index[index] = (short)i;
						break;
					}
				}
			}
		}
	}

	public TBase check_element(TSearch elem, TSearch reference)
	{
		for (int index = TCmp.calc_hash_index(elem); ; index++)
		{
			index &= buffersize_minus_one;
			int vector_index = hash_to_vector_index[index];
			if (vector_index == -1)
			{
				return null;
			}
			TBase base_elem = base_vector.element_at(vector_index);
			if (TCmp.are_equal(base_elem, elem) == IVP_FALSE)
			{
				continue;
			}
			if (vector_index > n_found_objects)
			{
				TBase nfb = base_vector.element_at(n_found_objects);
				for (int i = TCmp.calc_hash_index(nfb, reference); ; i++)
				{
					i &= buffersize_minus_one;
					if (hash_to_vector_index[i] != n_found_objects)
					{
						continue;
					}
					hash_to_vector_index[i] = (short)vector_index;
					hash_to_vector_index[index] = (short)n_found_objects;
					base_vector.swap_elems(n_found_objects, vector_index);
					break;
				}
			}
			n_found_objects++;
			return base_elem;
		}
	}
}
