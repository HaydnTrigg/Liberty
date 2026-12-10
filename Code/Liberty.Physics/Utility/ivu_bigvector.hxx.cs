using System.Collections.Generic;

namespace Liberty.Physics;

public class IVP_U_BigVector<T>
{
	public int memsize;
	public int n_elems;
	public T[] elems;
	protected bool elems_preallocated;

	public void increment_mem()
	{
		int i;
		T[] new_elems = new T[2 * (memsize + 1)];
		memsize = memsize * 2 + 1;
		for (i = 0; i < n_elems; i++)
		{
			new_elems[i] = elems[i];
		}
		elems_preallocated = false;
		elems = new_elems;
	}

	private void ensure_capacity()
	{
		if (n_elems >= memsize)
		{
			this.increment_mem();
		}
	}

	protected IVP_U_BigVector(int size, bool preallocated)
	{
		memsize = size;
		n_elems = 0;
		elems = size != 0 ? new T[size] : null;
		elems_preallocated = preallocated;
	}

	public IVP_U_BigVector(int size = 0) : this(size, false) { }

	public void clear()
	{
		if (!elems_preallocated)
		{
			elems = null;
			memsize = 0;
		}
		n_elems = 0;
	}

	public void exchange_vector_elems(int first, int second)
	{
		T temp;
		temp = elems[first];
		elems[first] = elems[second];
		elems[second] = temp;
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
			if (EqualityComparer<T>.Default.Equals(elems[i], elem)) break;
		}
		return i;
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

	public int install(T elem)
	{
		int position = index_of(elem);
		if (position >= 0) return position;
		ensure_capacity();
		elems[n_elems] = elem;
		return n_elems++;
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

public unsafe class IVP_U_BigVector_Ptr<T> : IVP_U_BigVector<nint> where T : unmanaged
{
	protected IVP_U_BigVector_Ptr(int size, bool preallocated) : base(size, preallocated) { }
	public IVP_U_BigVector_Ptr(int size = 0) : base(size) { }

	public int index_of(T* elem) => index_of((nint)elem);
	public int add(T* elem) => add((nint)elem);
	public int install(T* elem) => install((nint)elem);
	public void remove(T* elem) => remove((nint)elem);
	public new T* element_at(int index) => (T*)base.element_at(index);
}
