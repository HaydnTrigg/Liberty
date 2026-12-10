using System.Collections.Generic;

namespace Liberty.Physics;

public abstract class IVP_U_Vector_Base<T>
{
	public ushort memsize;
	public ushort n_elems;
	public T[] elems;
	protected bool elems_preallocated;

	public void increment_mem()
	{
		int i;
		T[] new_elems = new T[2 * (memsize + 1)];
		memsize = (ushort)(memsize * 2 + 1);
		for (i = 0; i < n_elems; i++)
		{
			new_elems[i] = elems[i];
		}
		elems_preallocated = false;
		elems = new_elems;
	}

	protected IVP_U_Vector_Base(int size, bool preallocated)
	{
		memsize = (ushort)size;
		n_elems = 0;
		elems = size != 0 ? new T[size] : null;
		elems_preallocated = preallocated;
	}

	protected static bool same(T a, T b) => EqualityComparer<T>.Default.Equals(a, b);
}

public class IVP_U_Vector<T> : IVP_U_Vector_Base<T>
{
	public void ensure_capacity()
	{
		if (n_elems >= memsize)
		{
			this.increment_mem();
		}
	}

	protected IVP_U_Vector(int size, bool preallocated) : base(size, preallocated) { }

	public IVP_U_Vector(int size = 0) : base(size, false) { }

	public void clear()
	{
		if (!elems_preallocated)
		{
			elems = null;
			memsize = 0;
		}
		n_elems = 0;
	}

	public void remove_all()
	{
		n_elems = 0;
	}

	public void Delete()
	{
		this.clear();
	}

	public int len()
	{
		return n_elems;
	}

	public int index_of(T elem)
	{
		int i;
		for (i = n_elems - 1; i >= 0; i--)
		{
			if (same(elems[i], elem)) break;
		}
		return i;
	}

	public int add(T elem)
	{
		ensure_capacity();
		elems[n_elems] = elem;
		return n_elems++;
	}

	public int install(T elem)
	{
		int old_index = index_of(elem);
		if (old_index != -1) return old_index;
		ensure_capacity();
		elems[n_elems] = elem;
		return n_elems++;
	}

	public void swap_elems(int index1, int index2)
	{
		T buffer = elems[index1];
		elems[index1] = elems[index2];
		elems[index2] = buffer;
		return;
	}

	public void remove_at(int index)
	{
		int j = index;
		while (j < n_elems - 1)
		{
			elems[j] = elems[j + 1];
			j++;
		}
		n_elems--;
	}

	public void reverse()
	{
		for (int i = 0; i < (this.n_elems / 2); i++)
		{
			this.swap_elems(i, this.n_elems - 1 - i);
		}
		return;
	}

	public void remove_at_and_allow_resort(int index)
	{
		n_elems--;
		elems[index] = elems[n_elems];
	}

	public void remove_allow_resort(T elem)
	{
		int index = this.index_of(elem);
		n_elems--;
		elems[index] = elems[n_elems];
	}

	public void remove(T elem)
	{
		int index = this.index_of(elem);
		n_elems--;
		while (index < n_elems)
		{
			elems[index] = elems[index + 1];
			index++;
		}
	}

	public T element_at(int index)
	{
		return elems[index];
	}
}

public struct IVP_U_Vector_Enumerator<T>
{
	private int index;

	public IVP_U_Vector_Enumerator(IVP_U_Vector<T> vec)
	{
		index = 0;
	}

	public T get_next_element(IVP_U_Vector<T> vec)
	{
		if (index >= vec.n_elems) return default;
		return vec.element_at(index--);
	}
}

public unsafe class IVP_U_Vector_Ptr<T> : IVP_U_Vector<nint> where T : unmanaged
{
	protected IVP_U_Vector_Ptr(int size, bool preallocated) : base(size, preallocated) { }
	public IVP_U_Vector_Ptr(int size = 0) : base(size) { }

	public int index_of(T* elem) => index_of((nint)elem);
	public int add(T* elem) => add((nint)elem);
	public int install(T* elem) => install((nint)elem);
	public void remove_allow_resort(T* elem) => remove_allow_resort((nint)elem);
	public void remove(T* elem) => remove((nint)elem);
	public new T* element_at(int index) => (T*)base.element_at(index);
}

public class IVP_Vector_of_Cores_2 : IVP_U_Vector<IVP_Core>
{
	public IVP_Vector_of_Cores_2() : base(2, true) { }
}
