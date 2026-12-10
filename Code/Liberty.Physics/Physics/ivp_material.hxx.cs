namespace Liberty.Physics;

public abstract partial class IVP_Material
{
	public abstract IVP_DOUBLE get_friction_factor();
	public abstract IVP_DOUBLE get_elasticity();
}

public partial class IVP_Material_Simple : IVP_Material
{
	public IVP_DOUBLE friction_value;
	public IVP_DOUBLE elasticity;

}

public partial class IVP_Material_Manager
{
	public virtual void environment_will_be_deleted()
	{
	}
}
