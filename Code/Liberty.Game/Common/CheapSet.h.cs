
namespace Liberty.Game.Common;

public partial class CheapSet<T, Compare>
{
    public StdVector<T>.Iterator end()
    {
        return elems.end();
    }

    public StdVector<T>.Iterator find(T value)
    {
        for (StdVector<T>.Iterator it = elems.begin(); it != elems.end(); ++it)
        {
            if (StdEqual<T>.Default.Equals(it.Value, value))
            {
                return it;
            }
        }
        return elems.end();
    }

    public bool contains(T value)
    {
        return find(value) != end();
    }

    public void clear()
    {
        elems.clear();
    }

    public void insert(T value)
    {
        if (find(value) == elems.end())
        {
            elems.push_back(value);
        }
    }

    public StdVector<T> elems = new();
}
