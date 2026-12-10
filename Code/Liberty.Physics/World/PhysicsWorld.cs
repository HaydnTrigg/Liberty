using System;
using System.Collections.Generic;
using Liberty.Engine.Mathematics;
using Liberty.Platform;
using static Liberty.Physics.PhysicsMath;

namespace Liberty.Physics;

public sealed unsafe class PhysicsWorld : IVP_Collision_Filter_Coll_Group_Ident, IVP_Collision_Filter, IVP_Listener_Object,
	IVP_Listener_Collision
{
	internal static IVP_Material? material;

	private static int worlds;

	internal IVP_Environment? environment;
	private readonly object? user;
	private readonly double minTimeBetweenCollisions;
	private readonly int enabled_callbacks = (int)IVP_LISTENER_COLLISION_CALLBACK_POST_COLLISION;

	private PhysicsWorld(object? user, double minTimeBetweenCollisions) : base(IVP_FALSE)
	{
		this.user = user;
		this.minTimeBetweenCollisions = minTimeBetweenCollisions;
	}


	public static int RandomSeed
	{
		get => ivp_srand_read();
		set => ivp_srand(value);
	}

	public void event_object_deleted(IVP_Event_Object e)
	{
		PhysicsCallbacks.ObjectEvent(user, e.real_object.client_data, PhysicsObjectEvent.Deleted);
	}

	public void event_object_created(IVP_Event_Object e)
	{
	}

	public void event_object_revived(IVP_Event_Object e)
	{
		PhysicsCallbacks.ObjectEvent(user, e.real_object.client_data, PhysicsObjectEvent.Revived);
	}

	public void event_object_frozen(IVP_Event_Object e)
	{
		PhysicsCallbacks.ObjectEvent(user, e.real_object.client_data, PhysicsObjectEvent.Frozen);
	}

	public int get_enabled_callbacks() => enabled_callbacks;

	public void event_post_collision(IVP_Event_Collision e)
	{
		if (e.d_time_since_last_collision <= minTimeBetweenCollisions)
		{
			return;
		}

		IVP_Contact_Situation situation = e.contact_situation;
		PhysicsCollision collision = default;
		collision.UserA = situation.objects[0].client_data;
		collision.UserB = situation.objects[1].client_data;
		if (collision.UserA != null && collision.UserB != null)
		{
			IVP_Compact_Edge* edge = situation.compact_edges[0];
			collision.PartA = edge->get_start_point(edge->get_compact_ledge())->get_client_data();
			edge = situation.compact_edges[1];
			collision.PartB = edge->get_start_point(edge->get_compact_ledge())->get_client_data();
			collision.Position = ToVector(situation.contact_point_ws);
			collision.Normal = ToVector(situation.surf_normal);
			collision.Speed = ToVector(situation.speed);
		}
		PhysicsCallbacks.Collision(user, in collision);
	}

	public new IVP_BOOL check_objects_for_collision_detection(IVP_Real_Object object0, IVP_Real_Object object1)
	{
		IVP_BOOL result = base.check_objects_for_collision_detection(object0, object1);
		if (result == IVP_TRUE)
		{
			return PhysicsCallbacks.Filter(object0.client_data, object1.client_data) ? IVP_TRUE : IVP_FALSE;
		}
		return result;
	}

	public override void environment_will_be_deleted(IVP_Environment environment)
	{
		this.environment = null;
	}

	public static PhysicsWorld Create(PhysicsWorldParms parms, object? user)
	{
		if (material == null)
		{
			material = new IVP_Material_Simple((IVP_DOUBLE)parms.Friction, (IVP_DOUBLE)parms.Elasticity);
		}

		PhysicsWorld world = new(user, parms.MinTimeBetweenCollisions);
		IVP_Application_Environment appl_env = new();
		appl_env.collision_filter = world;
		IVP_Environment environment = IVP_Environment_Manager.get_environment_manager().create_environment(appl_env, "digitalanvil", 0x11C2DE34);
		world.environment = environment;
		ivp_mindist_settings.max_spawned_mindist_count = parms.MaxSpawnedMindists;
		environment.set_delta_PSI_time(1.0f / parms.SimRate);

		IVP_Range_Manager range_manager = environment.get_range_manager();
		range_manager.look_ahead_time_world = parms.LookAheadWorld[0];
		range_manager.look_ahead_max_radius_world = parms.LookAheadWorld[1];
		range_manager.look_ahead_min_distance_world = parms.LookAheadWorld[2];
		range_manager.look_ahead_max_distance_world = parms.LookAheadWorld[3];
		range_manager.look_ahead_min_seconds_world = parms.LookAheadWorld[4];
		range_manager.look_ahead_time_intra = parms.LookAheadIntra[0];
		range_manager.look_ahead_max_radius_intra = parms.LookAheadIntra[1];
		range_manager.look_ahead_min_distance_intra = parms.LookAheadIntra[2];
		range_manager.look_ahead_max_distance_intra = parms.LookAheadIntra[3];
		range_manager.look_ahead_min_seconds_intra = parms.LookAheadIntra[4];

		IVP_U_Point gravity = new IVP_U_Point(0.0f, 0.0f, 0.0f);
		environment.set_gravity(ref gravity);
		environment.add_listener_object_global(world);
		environment.add_listener_collision_global(world);

		IVP_Anomaly_Limits limits = environment.get_anomaly_limits();
		limits.max_velocity = parms.MaxVelocity;
		limits.max_angular_velocity_per_psi = parms.MaxAngularVelocityPerPsi;

		worlds++;
		return world;
	}

	public void Destroy()
	{
		environment!.Delete();
		if (--worlds == 0)
		{
			material = null;
			IVP_SurfaceBuilder_Pointsoup.cleanup();
		}
	}

	public void Simulate(float delta)
	{
		environment!.simulate_variable_time_step(delta);
	}

	public double Time => environment!.get_current_time().get_time();

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		IVP_Ray_Solver_Template templ = new();
		SetupRay(templ, start, direction, length);
		IVP_Ray_Solver_Min_Hash solver = new(templ);
		solver.check_ray_against_all_objects_in_sim(environment!);
		return CollectRayHits(solver.get_result_min_hash(), hits);
	}

	public bool BeamHit(in Vector start, in Vector direction, float length, string group, out PhysicsBeamHit hit)
	{
		hit = default;

		IVP_Ray_Solver_Template templ = new();
		SetupRay(templ, start, direction, length);
		IVP_Ray_Solver_Min_Hash solver = new(templ);
		solver.check_ray_against_all_objects_in_sim(environment!);
		IVP_U_Min_Hash hits = solver.get_result_min_hash();
		if (hits.counter <= 0)
		{
			return false;
		}

		IVP_Ray_Hit? ray_hit;
		while ((ray_hit = (IVP_Ray_Hit?)hits.find_min_elem()) != null)
		{
			IVP_Real_Object @object = ray_hit.hit_real_object;
			if ((@object.nocoll_group_ident[0] == 0 || group.Length == 0 || CompareGroups(@object.nocoll_group_ident, group) != 0)
				&& @object.client_data != null)
			{
				float distance = hits.find_min_value();
				hit.User = @object.client_data;
				hit.Part = ray_hit.hit_compact_ledge != null ? (uint)ray_hit.hit_compact_ledge->get_client_data() : 0;
				hit.Distance = distance;

				IVP_U_Float_Point normal = default;
				IVP_Cache_Object cache = @object.get_cache_object();
				cache.transform_vector_to_world_coords(in ray_hit.hit_surface_direction_os, ref normal);
				cache.remove_reference();
				hit.NormalWS = ToVector(normal);

				IVP_U_Point point = default;
				point.set(start.X + direction.X * distance, start.Y + direction.Y * distance, start.Z + direction.Z * distance);
				IVP_U_Float_Point speed = default;
				@object.get_core().get_surface_speed_ws(in point, ref speed);
				hit.SurfaceSpeedWS = ToVector(speed);
				return true;
			}
			hits.remove_min();
		}
		return false;
	}

	public int Sphere(in Vector center, float radius, Span<object?> users)
	{
		IVP_Sphere_Solver_Template templ = default;
		ToIvp(ref templ.center, center);
		templ.radius = radius;
		templ.max_traversal_depth = 4;
		IVP_Sphere_Solver solver = new();
		solver.check_sphere_against_environment(in templ, environment!);
		int count = 0;
		for (int i = 0; i < solver.m_intruding_objects.len() && count < users.Length; i++)
		{
			object? user = solver.m_intruding_objects.element_at(i).client_data;
			if (user != null)
			{
				users[count++] = user;
			}
		}
		return count;
	}

	internal IVP_Ball CreateBall(float radius, IVP_Template_Real_Object templ, in Vector position, in Quaternion orientation)
	{
		IVP_U_Point ivp_position = default;
		ToIvp(ref ivp_position, position);
		IVP_U_Quat rotation = default;
		ToIvp(ref rotation, orientation);
		if (templ.material == null)
		{
			templ.material = material;
		}
		IVP_Template_Ball ball_templ = new();
		ball_templ.radius = radius;
		return environment!.create_ball(ball_templ, templ, in rotation, in ivp_position);
	}

	internal IVP_Polygon CreatePolygon(IVP_SurfaceManager surface_manager, IVP_Template_Real_Object templ, in Vector position,
		in Quaternion orientation)
	{
		IVP_U_Point ivp_position = default;
		ToIvp(ref ivp_position, position);
		IVP_U_Quat rotation = default;
		ToIvp(ref rotation, orientation);
		if (templ.material == null)
		{
			templ.material = material;
		}
		return environment!.create_polygon(surface_manager, templ, in rotation, in ivp_position);
	}

	internal static void SetupRay(IVP_Ray_Solver_Template templ, in Vector start, in Vector direction, float length)
	{
		templ.ray_flags = IVP_RAY_SOLVER_ALL;
		templ.ray_length = length;
		ToIvp(ref templ.ray_start_point, start);
		templ.ray_normized_direction.set(direction.X, direction.Y, direction.Z);
	}

	internal static int CollectRayHits(IVP_U_Min_Hash result, Span<PhysicsRayHit> hits)
	{
		int count = 0;
		IVP_Ray_Hit? hit;
		while ((hit = (IVP_Ray_Hit?)result.find_min_elem()) != null && count < hits.Length)
		{
			object? user = hit.hit_real_object.client_data;
			if (user != null)
			{
				ref PhysicsRayHit output = ref hits[count++];
				output = default;
				output.User = user;
				output.Distance = hit.hit_distance;
				output.NormalOS = ToVector(hit.hit_surface_direction_os);
				output.Part = hit.hit_compact_ledge != null ? (uint)hit.hit_compact_ledge->get_client_data() : 0;
			}
			result.remove(hit);
		}
		return count;
	}
}
