namespace Liberty.Physics;

public partial class IVP_Friction_Hash : IVP_VHash_Store<IVP_Friction_Info_For_Core>
{
	public void add_friction_info(IVP_Friction_Info_For_Core fs_info)
	{
		add_elem(fs_info.l_friction_system, fs_info);
	}

	public IVP_Friction_Info_For_Core remove_friction_info(IVP_Friction_Info_For_Core fs_info)
	{
		return remove_elem(fs_info.l_friction_system);
	}

	public IVP_Friction_Info_For_Core find_friction_info(IVP_Friction_System fs)
	{
		return find_elem(fs);
	}

	public int friction_hash_len() { return size; }

	public IVP_Friction_Hash(int size_) : base(size_) { }
}
