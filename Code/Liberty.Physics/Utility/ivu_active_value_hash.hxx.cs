namespace Liberty.Physics;

public partial class IVP_Active_Value_Hash : IVP_VHash
{
	public void add_active_value(IVP_U_Active_Value av)
	{
		add_elem(av, object_to_index(av));
		av.add_reference();
	}

	public IVP_U_Active_Value remove_active_value(IVP_U_Active_Value av)
	{
		IVP_U_Active_Value av_out = (IVP_U_Active_Value)remove_elem(av, (uint)object_to_index(av));
		av_out.remove_reference();
		return av_out;
	}

	public IVP_U_Active_Value find_active_value(IVP_U_Active_Value av)
	{
		return (IVP_U_Active_Value)find_elem(av, (uint)object_to_index(av));
	}

	public IVP_Active_Value_Hash(int init_size) : base(init_size) { }
}
