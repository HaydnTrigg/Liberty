namespace Liberty.Physics;

public partial class IVP_Ball : IVP_Real_Object
{
	public IVP_FLOAT get_radius()
	{
		return get_extra_radius();
	}
}
