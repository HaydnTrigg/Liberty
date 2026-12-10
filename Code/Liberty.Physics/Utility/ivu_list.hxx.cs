namespace Liberty.Physics;

public interface P_List_Elem<T> where T : class
{
	T next { get; set; }
	T prev { get; set; }
}

public class P_List<T> where T : class, P_List_Elem<T>
{
	public T first;
	public int len;

	public void insert(T elem)
	{
		elem.next = this.first;
		if (first != null)
		{
			first.prev = elem;
		}
		elem.prev = null;
		first = elem;
		len++;
	}

	public void remove(T elem)
	{
		T e = elem;
		T h;
		if ((h = e.prev) != null)
		{
			h.next = e.next;
		}
		else
		{
			first = e.next;
		}
		if ((h = e.next) != null)
		{
			h.prev = e.prev;
		}
		e.next = null;
		len--;
	}

	public P_List()
	{
		first = null;
		len = 0;
	}
}
