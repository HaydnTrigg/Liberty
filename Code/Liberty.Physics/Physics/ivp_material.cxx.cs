
namespace Liberty.Physics;

public partial class IVP_Material_Manager
{
	public virtual IVP_DOUBLE get_friction_factor(IVP_Contact_Situation sit)
	{
		return sit.materials[0].get_friction_factor() *
			sit.materials[1].get_friction_factor();
	}

	public virtual IVP_DOUBLE get_elasticity(IVP_Contact_Situation sit)
	{
		return sit.materials[0].get_elasticity() *
			sit.materials[1].get_elasticity();
	}

	public virtual IVP_DOUBLE get_adhesion(IVP_Contact_Situation sit)
	{
		return sit.materials[0].get_adhesion() +
			sit.materials[1].get_adhesion();
	}

	public IVP_Material_Manager(IVP_BOOL delete_on_env_delete_in)
	{
		delete_on_env_delete = delete_on_env_delete_in;
	}

	public virtual IVP_Material get_material_by_index(in IVP_U_Point world_position, int index)
	{
		ivp_material_cxx.simple ??= new IVP_Material_Simple(0.5f, 0.5f);
		return ivp_material_cxx.simple;
	}
}

internal static class ivp_material_cxx
{
	internal static IVP_Material_Simple simple;
}

public partial class IVP_Material_Simple
{
	public override IVP_DOUBLE get_friction_factor()
	{
		return friction_value;
	}

	public override IVP_DOUBLE get_elasticity()
	{
		return elasticity;
	}

	public override IVP_DOUBLE get_adhesion()
	{
		return adhesion;
	}

	public IVP_Material_Simple(IVP_DOUBLE friction, IVP_DOUBLE elas)
	{
		friction_value = friction;
		second_friction_x = 0.0f;
		elasticity = elas;
		adhesion = 0.0f;
	}

	public override string get_name()
	{
		return "Simple material";
	}
}
