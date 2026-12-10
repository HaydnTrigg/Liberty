global using static Liberty.Physics.IVP_OBJECT_TYPE;

namespace Liberty.Physics;

public enum IVP_OBJECT_TYPE
{
	IVP_NONE,
	IVP_CLUSTER,
	IVP_POLYGON,
	IVP_BALL,
	IVP_OBJECT,
}

public partial class IVP_Object
{
	internal IVP_OBJECT_TYPE object_type;

	internal IVP_Object next_in_cluster;
	internal IVP_Object prev_in_cluster;
	internal IVP_Cluster father_cluster;
	internal string name;

	protected void set_type(IVP_OBJECT_TYPE type_in) { object_type = type_in; }

	public IVP_Environment environment;
	public IVP_OBJECT_TYPE get_type() { return object_type; }
	public string get_name() { return name; }
	public IVP_Environment get_environment() { return environment; }
	public IVP_Polygon to_poly() { return (IVP_Polygon)this; }
	public IVP_Cluster to_cluster() { return (IVP_Cluster)this; }
	public IVP_Real_Object to_real() { return (IVP_Real_Object)this; }
	public IVP_Ball to_ball() { return (IVP_Ball)this; }
}

public partial class IVP_Cluster : IVP_Object
{
	internal IVP_Object objects;

	public IVP_Object get_first_object_of_cluster() { return objects; }
	public IVP_Object get_next_object_in_cluster(IVP_Object @object) { return @object.next_in_cluster; }
}
