namespace Liberty.Physics;

public interface IVP_U_FVector_Elem
{
	int get_fvector_index(int pos);
	void set_fvector_index(int old_index, int new_index);
}

public class IVP_U_FVector<T> : IVP_U_Vector_Base<T> where T : class, IVP_U_FVector_Elem
{
	private void ensure_capacity()
	{
		if (n_elems >= memsize)
		{
			this.increment_mem();
		}
	}

	protected IVP_U_FVector(int size, bool preallocated) : base(size, preallocated) { }

	public IVP_U_FVector(int size = 0) : base(size, false) { }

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
		int i0 = elem.get_fvector_index(0);
		if (i0 >= 0 && i0 < n_elems && element_at(i0) == elem) return i0;
		return elem.get_fvector_index(1);
	}

	public int add(T elem)
	{
		ensure_capacity();
		elems[n_elems] = elem;
		elem.set_fvector_index(-1, n_elems);
		return n_elems++;
	}

	public void swap_elems(int index1, int index2)
	{
		T a = elems[index1];
		T b = elems[index2];
		elems[index1] = b;
		elems[index2] = a;
		a.set_fvector_index(index1, index2);
		b.set_fvector_index(index2, index1);
		return;
	}

	public void remove_allow_resort(T elem)
	{
		int index = this.index_of(elem);
		n_elems--;
		if (n_elems > index)
		{
			T e = elems[n_elems];
			elems[index] = e;
			e.set_fvector_index(n_elems, index);
		}
		elem.set_fvector_index(index, -1);
	}

	public T element_at(int index)
	{
		return elems[index];
	}
}
