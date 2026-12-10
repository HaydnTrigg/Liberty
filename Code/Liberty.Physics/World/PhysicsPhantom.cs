using System;
using Liberty.Engine.Mathematics;
using Liberty.Platform;
using static Liberty.Physics.PhysicsMath;

namespace Liberty.Physics;

public sealed unsafe class PhysicsPhantom : IVP_Listener_Set_Active<IVP_Real_Object>
{
	private IVP_Real_Object? @object;
	private PhysicsSurface? surface;
	private object? user;

	private PhysicsPhantom(object? user)
	{
		this.user = user;
	}


	public void element_added(IVP_U_Set_Active<IVP_Real_Object> set, IVP_Real_Object elem)
	{
		if (user != null && elem.client_data != null)
		{
			PhysicsCallbacks.PhantomEvent(user, elem.client_data, true);
		}
	}

	public void element_removed(IVP_U_Set_Active<IVP_Real_Object> set, IVP_Real_Object elem)
	{
		if (user != null && elem.client_data != null)
		{
			PhysicsCallbacks.PhantomEvent(user, elem.client_data, false);
		}
	}

	public void pset_is_going_to_be_deleted(IVP_U_Set_Active<IVP_Real_Object> set)
	{
		user = null;
	}

	private static void SetupTemplate(IVP_Template_Real_Object templ, in PhysicsPhantomParms parms)
	{
		templ.set_nocoll_group_ident(parms.Group);
		templ.physical_unmoveable = parms.Unmoveable ? IVP_TRUE : IVP_FALSE;
	}

	private void ConvertToPhantom(in PhysicsPhantomParms parms)
	{
		IVP_Template_Phantom templ = new();
		templ.manage_intruding_objects = IVP_TRUE;
		templ.full_collision = parms.FullCollision ? IVP_TRUE : IVP_FALSE;
		@object!.convert_to_phantom(templ);
		if (user != null)
		{
			@object.get_controller_phantom().get_intruding_objects().add_listener_set_active(this);
		}
	}

	public static PhysicsPhantom CreateBox(PhysicsWorld world, in PhysicsPhantomParms parms, in Vector extents, object? user)
	{
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);

		PhysicsPhantom phantom = new(user);
		Vector[] corners = new Vector[8];
		corners[0] = new Vector(extents.X, extents.Y, extents.Z);
		corners[2] = new Vector(-extents.X, extents.Y, extents.Z);
		corners[4] = new Vector(extents.X, -extents.Y, extents.Z);
		corners[6] = new Vector(extents.X, extents.Y, -extents.Z);
		for (int i = 0; i < 8; i += 2)
		{
			corners[i + 1] = new Vector(-corners[i].X, -corners[i].Y, -corners[i].Z);
		}
		phantom.surface = PhysicsSurface.FromConvexPoints(corners);
		IVP_SurfaceManager_Polygon surfaceManager = new(phantom.surface.compact);
		phantom.@object = world.CreatePolygon(surfaceManager, templ, parms.Position, parms.Orientation);
		phantom.ConvertToPhantom(parms);
		return phantom;
	}

	public static PhysicsPhantom CreateBall(PhysicsWorld world, in PhysicsPhantomParms parms, float radius, object? user)
	{
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);

		PhysicsPhantom phantom = new(user);
		phantom.@object = world.CreateBall(radius, templ, parms.Position, parms.Orientation);
		phantom.ConvertToPhantom(parms);
		return phantom;
	}

	public static PhysicsPhantom CreateShape(PhysicsWorld world, in PhysicsPhantomParms parms, PhysicsSurface surface, object? user)
	{
		PhysicsPhantom phantom = new(user);
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);
		surface.AddRef();
		phantom.surface = surface;
		IVP_SurfaceManager_Polygon surfaceManager = new(surface.compact);
		phantom.@object = world.CreatePolygon(surfaceManager, templ, parms.Position, parms.Orientation);
		phantom.ConvertToPhantom(parms);
		return phantom;
	}

	public void Destroy()
	{
		@object!.get_controller_phantom().get_intruding_objects().remove_listener_set_active(this);
		if (@object != null)
		{
			@object.delete_silently();
		}
		if (surface != null)
		{
			surface.Release();
		}
	}

	public void Attach(PhysicsBody body, float distance)
	{
		IVP_Object_Attach.attach_object(body.@object, @object!, distance);
	}

	public void Detach(string group)
	{
		IVP_Template_Real_Object templ = new();
		templ.set_nocoll_group_ident(group);
		templ.physical_unmoveable = IVP_TRUE;
		templ.material = PhysicsWorld.material;
		IVP_Object_Attach.detach_object(@object!, templ);
	}

	public Vector GetPosition()
	{
		IVP_U_Quat orientation = default;
		IVP_U_Point point = default;
		@object!.get_quat_world_f_object_AT(ref orientation, ref point);
		return ToVector(point);
	}

	public void SetPosition(in Vector position)
	{
		IVP_U_Point point = default;
		ToIvp(ref point, position);
		IVP_U_Quat orientation = default;
		IVP_U_Point old_position = default;
		@object!.get_quat_world_f_object_AT(ref orientation, ref old_position);
		@object.beam_object_to_new_position(in orientation, in point, IVP_FALSE);
	}

	public bool GetCollision()
	{
		return @object!.is_collision_detection_enabled() != IVP_FALSE;
	}

	public void SetCollision(bool enable)
	{
		@object!.enable_collision_detection(enable ? IVP_TRUE : IVP_FALSE);
	}

	public int Intruders(Span<PhysicsIntruder> intruders)
	{
		IVP_Real_Object @object = this.@object!;
		if (@object.get_type() != IVP_BALL)
		{
			return 0;
		}

		IVP_U_Point center = default;
		@object.get_geom_center_world_space(ref center);
		IVP_U_Set_Active<IVP_Mindist_Base> mindists = @object.get_controller_phantom().get_intruding_mindists();
		int count = 0;
		IVP_U_Set_Enumerator<IVP_Mindist_Base> it = new(mindists);
		IVP_Mindist_Base? mindist;
		while ((mindist = it.get_next_element(mindists)) != null)
		{
			IVP_Synapse_Real synapse = GetSynapse(mindist, GetSynapse(mindist, 0).get_object() == @object ? 1 : 0);
			IVP_Real_Object other = synapse.get_object();
			if (other.get_controller_phantom() != null)
			{
				continue;
			}

			if (count < intruders.Length)
			{
				IVP_U_Point point = default;
				CalcClosestPointOnSynapse(in center, synapse, ref point);
				IVP_U_Float_Point d = default;
				d.subtract(in point, in center);

				ref PhysicsIntruder intruder = ref intruders[count];
				intruder = default;
				intruder.User = other.client_data;
				intruder.Closest = ToVector(point);
				intruder.QuadDistance = d.quad_length();
			}
			count++;
		}
		return count;
	}

	private static IVP_Synapse_Real GetSynapse(IVP_Mindist_Base mindist, int i)
	{
		return (IVP_Synapse_Real)mindist.get_mindist_synapse(i);
	}

	private static void CalcClosestPointOnSynapse(in IVP_U_Point point, IVP_Synapse_Real synapse, ref IVP_U_Point closest)
	{
		IVP_Cache_Object cache = synapse.get_object().get_cache_object();

		switch (synapse.get_status())
		{
		case IVP_ST_POINT:
			cache.transform_position_to_world_coords(in *synapse.get_edge()->get_start_point(synapse.get_ledge()), ref closest);
			break;

		case IVP_ST_EDGE:
		{
			IVP_Compact_Edge* edge = synapse.get_edge();
			IVP_U_Point w0 = default, w1 = default;
			cache.transform_position_to_world_coords(in *edge->get_start_point(synapse.get_ledge()), ref w0);
			cache.transform_position_to_world_coords(in *edge->get_opposite()->get_start_point(synapse.get_ledge()), ref w1);
			ShortestDistanceUtil.PointToEdge(in point, in w0, in w1, ref closest);
			break;
		}

		case IVP_ST_TRIANGLE:
		{
			IVP_Compact_Ledge* ledge = synapse.get_ledge();
			IVP_Compact_Triangle* triangle = synapse.get_edge()->get_triangle();
			IVP_U_Point w0 = default, w1 = default, w2 = default;
			cache.transform_position_to_world_coords(in *triangle->get_edge(0)->get_start_point(ledge), ref w0);
			cache.transform_position_to_world_coords(in *triangle->get_edge(1)->get_start_point(ledge), ref w1);
			cache.transform_position_to_world_coords(in *triangle->get_edge(2)->get_start_point(ledge), ref w2);
			ShortestDistanceUtil.PointToTriangle(in point, in w0, in w1, in w2, ref closest);
			break;
		}

		case IVP_ST_BALL:
		{
			IVP_Real_Object ball = synapse.get_object();
			closest.set(in ball.get_core().get_m_world_f_core_PSI().vv);
			IVP_U_Float_Point direction = default;
			direction.subtract(in closest, in point);
			direction.normize();
			closest.add_multiple(in closest, in direction, -ball.get_geom_radius());
			break;
		}

		default:
			Log.Error($"PhySys::CalcClosestPointOnSynapse(): Unknown IVP_Synapse type ({(int)synapse.get_status()}).");
			closest.set_to_zero();
			break;
		}
		cache.remove_reference();
	}
}
