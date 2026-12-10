namespace Liberty.Physics;

public interface IVP_Serial
{
	int ivp_serial { get; }
}

public struct IVP_U_Set_Enumerator<T> where T : class
{
	private int index;

	public IVP_U_Set_Enumerator(IVP_VHash vec)
	{
		this.index = vec.len() - 1;
	}

	public T get_next_element(IVP_VHash vec)
	{
		while (true)
		{
			if (this.index < 0) return null;
			T res = (T)vec.element_at(this.index--);
			if (res != null) return res;
		}
	}
}

public class IVP_U_Set<T> : IVP_VHash where T : class, IVP_Serial
{
	protected override IVP_BOOL compare(object elem0, object elem1) { return (elem0 == elem1) ? IVP_TRUE : IVP_FALSE; }
	protected int elem_to_index(T elem) { return fast_hash_index(elem.ivp_serial); }

	public void add_element(T elem)
	{
		base.add_elem(elem, elem_to_index(elem));
	}

	public void remove_element(T elem)
	{
		base.remove_elem(elem, (uint)elem_to_index(elem));
	}

	public T find_element(T elem)
	{
		return (T)base.find_elem(elem, (uint)elem_to_index(elem));
	}

	public void install_element(T elem)
	{
		int index = elem_to_index(elem);
		T hit = (T)base.find_elem(elem, (uint)index);
		if (hit != null) return;

		base.add_elem(elem, index);
	}

	public IVP_U_Set(int init_size) : base(init_size) { }
}

public interface IVP_Listener_Set_Active<T> where T : class, IVP_Serial
{
	void element_added(IVP_U_Set_Active<T> set, T elem);
	void element_removed(IVP_U_Set_Active<T> set, T elem);
	void pset_is_going_to_be_deleted(IVP_U_Set_Active<T> set);
}

public class IVP_U_Set_Active<T> : IVP_U_Set<T> where T : class, IVP_Serial
{
	protected IVP_U_Vector<IVP_Listener_Set_Active<T>> listeners = new IVP_U_Vector<IVP_Listener_Set_Active<T>>();

	public new void add_element(T elem)
	{
		base.add_element(elem);
		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Set_Active<T> l = listeners.element_at(i);
			l.element_added(this, elem);
		}
	}

	public new void install_element(T elem)
	{
		int index = elem_to_index(elem);
		T hit = (T)find_elem(elem, (uint)index);
		if (hit != null) return;

		base.add_element(elem);
		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Set_Active<T> l = listeners.element_at(i);
			l.element_added(this, elem);
		}
	}

	public new void remove_element(T elem)
	{
		base.remove_element(elem);
		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Set_Active<T> l = listeners.element_at(i);
			l.element_removed(this, elem);
		}
	}

	protected override void Destruct()
	{
		for (int i = listeners.len() - 1; i >= 0; i--)
		{
			IVP_Listener_Set_Active<T> l = listeners.element_at(i);
			l.pset_is_going_to_be_deleted(this);
		}
		base.Destruct();
	}

	public IVP_U_Set_Active(int init_size) : base(init_size) { }

	public void add_listener_set_active(IVP_Listener_Set_Active<T> lis)
	{
		listeners.add(lis);
	}

	public void remove_listener_set_active(IVP_Listener_Set_Active<T> lis)
	{
		listeners.remove(lis);
	}
}
