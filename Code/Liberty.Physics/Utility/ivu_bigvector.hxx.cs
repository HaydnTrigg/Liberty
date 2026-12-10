using System.Collections.Generic;

namespace Liberty.Physics;

public class IVP_U_BigVector<T>
{
	public int memsize;
	public int n_elems;
	public T[] elems;

	public void increment_mem()
	{
		int i;
		T[] new_elems = new T[2 * (memsize + 1)];
		memsize = memsize * 2 + 1;
		for (i = 0; i < n_elems; i++)
		{
			new_elems[i] = elems[i];
		}
		elems = new_elems;
	}

	private void ensure_capacity()
	{
		if (n_elems >= memsize)
		{
			this.increment_mem();
		}
	}

	public IVP_U_BigVector(int size = 0)
	{
		memsize = size;
		n_elems = 0;
		elems = size != 0 ? new T[size] : null;
	}

	public int len()
	{
		return n_elems;
	}

	public int add(T elem)
	{
		ensure_capacity();
		elems[n_elems] = elem;
		return n_elems++;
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

	public T element_at(int index)
	{
		return elems[index];
	}
}

public unsafe class IVP_U_BigVector_Ptr<T> : IVP_U_BigVector<nint> where T : unmanaged
{
	public IVP_U_BigVector_Ptr(int size = 0) : base(size) { }

	public int add(T* elem) => add((nint)elem);
	public new T* element_at(int index) => (T*)base.element_at(index);
}
