global using static Liberty.Physics.P_MATERIAL_TYPE;

namespace Liberty.Physics;

public enum P_MATERIAL_TYPE
{
	P_MATERIAL_TYPE_TERMINAL,
	P_MATERIAL_TYPE_LAST,
}

public abstract partial class IVP_Material
{
	public P_MATERIAL_TYPE material_type;
	public IVP_BOOL second_friction_x_enabled;

	public abstract IVP_DOUBLE get_friction_factor();
	public abstract IVP_DOUBLE get_second_friction_factor();
	public abstract IVP_DOUBLE get_elasticity();
	public abstract IVP_DOUBLE get_adhesion();
	public abstract string get_name();

	public IVP_Material() { second_friction_x_enabled = IVP_FALSE; }
}

public partial class IVP_Material_Simple : IVP_Material
{
	public IVP_DOUBLE friction_value;
	public IVP_DOUBLE second_friction_x;
	public IVP_DOUBLE elasticity;
	public IVP_DOUBLE adhesion;

	public override IVP_DOUBLE get_second_friction_factor() { return second_friction_x; }
}

public partial class IVP_Material_Manager
{
	internal IVP_BOOL delete_on_env_delete;

	public virtual void environment_will_be_deleted(IVP_Environment env)
	{
		if (delete_on_env_delete != IVP_FALSE)
		{
		}
	}
}
