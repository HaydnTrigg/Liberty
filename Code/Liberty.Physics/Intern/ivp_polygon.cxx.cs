
namespace Liberty.Physics;

public partial class IVP_Polygon
{
	internal IVP_Polygon(IVP_Cluster cluster, IVP_SurfaceManager surface_manager_, IVP_Template_Real_Object templ, in IVP_U_Quat q_world_f_obj, in IVP_U_Point position)
		: base(cluster, surface_manager_, templ, in q_world_f_obj, in position)
	{
		this.set_type(IVP_POLYGON);
		this.extra_radius = templ.extra_radius;
		this.init_object_core(cluster.get_environment(), templ);

		{
			IVP_Event_Object event_created = new IVP_Event_Object();
			event_created.real_object = this;
			event_created.environment = physical_core.environment;
			physical_core.environment.fire_event_object_created(event_created);
		}
	}
}
