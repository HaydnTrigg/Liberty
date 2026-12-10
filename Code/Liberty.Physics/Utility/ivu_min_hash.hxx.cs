namespace Liberty.Physics;

public class IVP_U_Min_Hash_Elem
{
	public IVP_U_Min_Hash_Elem next;
	public IVP_DOUBLE value;
	public int cmp_index;
	public object elem;
}

public partial class IVP_U_Min_Hash
{
	internal uint size;
	private IVP_U_Min_Hash_Elem[] stadel;
	internal IVP_U_Min_Hash_Elem[] elems;

	public int counter;

	public object find_min_elem() { if (stadel[1] == null) return null; else return stadel[1].elem; }
	public IVP_DOUBLE find_min_value() { return stadel[1].value; }
}
