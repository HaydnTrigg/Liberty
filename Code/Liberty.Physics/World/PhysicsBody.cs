using System;
using Liberty.Engine.Mathematics;
using static Liberty.Physics.PhysicsMath;

namespace Liberty.Physics;

public sealed unsafe class PhysicsBody
{
	internal readonly IVP_Real_Object @object;

	private PhysicsBody(IVP_Real_Object @object)
	{
		this.@object = @object;
	}


	private static void SetupTemplate(IVP_Template_Real_Object templ, in PhysicsBodyParms parms)
	{
		if (!string.IsNullOrEmpty(parms.Group))
		{
			templ.set_nocoll_group_ident(parms.Group);
		}
		templ.mass = parms.Mass;
		templ.speed_damp_factor = parms.LinearDamping;
		templ.rot_speed_damp_factor = new IVP_U_Point(parms.AngularDamping.X, parms.AngularDamping.Y, parms.AngularDamping.Z);
		templ.physical_unmoveable = parms.Unmoveable ? IVP_TRUE : IVP_FALSE;
		if (parms.HasInertia)
		{
			templ.rot_inertia_is_factor = IVP_FALSE;
			templ.rot_inertia.set(parms.Inertia.X, parms.Inertia.Y, parms.Inertia.Z);
			templ.auto_check_rot_inertia = 0.0f;
		}
	}

	public static PhysicsBody CreatePolygon(PhysicsWorld world, PhysicsShape shape, in PhysicsBodyParms parms, in Vector position,
		in Quaternion orientation, object? user)
	{
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);
		IVP_U_Matrix mass_center = default;
		if (parms.MassCenterIdentity)
		{
			mass_center.init();
			templ.mass_center_override = &mass_center;
		}

		IVP_Polygon polygon = world.CreatePolygon(shape.manager, templ, position, orientation);
		polygon.client_data = user;
		return new PhysicsBody(polygon);
	}

	public static PhysicsBody CreateBall(PhysicsWorld world, float radius, in PhysicsBodyParms parms, in Vector position,
		in Quaternion orientation, object? user)
	{
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);
		IVP_Ball ball = world.CreateBall(radius, templ, position, orientation);
		ball.client_data = user;
		return new PhysicsBody(ball);
	}

	public void Destroy()
	{
		@object.delete_silently();
	}

	public void GetTransform(out Vector position, out Quaternion orientation)
	{
		IVP_U_Quat rotation = default;
		IVP_U_Point point = default;
		@object.get_quat_world_f_object_AT(ref rotation, ref point);
		position = ToVector(point);
		orientation = ToQuaternion(rotation);
	}

	public void Beam(in Vector position, in Quaternion orientation, bool optimize)
	{
		IVP_U_Point point = default;
		ToIvp(ref point, position);
		IVP_U_Quat rotation = default;
		ToIvp(ref rotation, orientation);
		@object.beam_object_to_new_position(in rotation, in point, optimize ? IVP_TRUE : IVP_FALSE);
	}

	public float GetMass()
	{
		return @object.get_core().get_mass();
	}

	public void SetMass(float mass)
	{
		IVP_Real_Object obj = @object;
		IVP_U_Float_Point inertia = obj.get_core().get_rot_inertia();
		inertia.hesse_val = mass;
		obj.change_mass(mass);
		obj.get_core().set_rotation_inertia(in inertia);
	}

	public Vector GetInertia()
	{
		return ToVector(@object.get_core().get_rot_inertia());
	}

	public void SetInertia(in Vector inertia)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, inertia);
		p.hesse_val = @object.get_core().get_mass();
		@object.get_core().set_rotation_inertia(in p);
	}

	public void GetDamping(out float linear, out Vector angular)
	{
		IVP_Core core = @object.get_core();
		linear = core.speed_damp_factor;
		angular = ToVector(core.rot_speed_damp_factor);
	}

	public void SetDamping(float linear, in Vector angular)
	{
		IVP_Core core = @object.get_core();
		core.speed_damp_factor = linear;
		IVP_U_Float_Point p = default;
		ToIvp(ref p, angular);
		core.rot_speed_damp_factor = p;
	}

	public string GetGroup()
	{
		return GroupText(@object.nocoll_group_ident);
	}

	public void SetGroup(string group)
	{
		IVP_Real_Object obj = @object;
		CopyGroup(obj.nocoll_group_ident, GroupBytes(group));
		obj.nocoll_group_ident[IVP_NO_COLL_GROUP_STRING_LEN - 1] = 0;
		obj.recheck_collision_filter();
	}

	public float GeomRadius()
	{
		return @object.get_geom_radius();
	}

	public bool OwnRadius(PhysicsShape? shape, out float radius)
	{
		IVP_Real_Object obj = @object;
		radius = 0.0f;
		if (obj.get_controller_phantom() != null)
		{
			return false;
		}

		IVP_FLOAT rad = 0.0f;
		IVP_FLOAT rad_dev = 0.0f;
		switch (obj.get_type())
		{
		case IVP_POLYGON:
		{
			IVP_U_Point center = default;
			shape!.manager.get_mass_center(ref center);
			shape.manager.get_radius_and_radius_dev_to_given_center(in center, ref rad, ref rad_dev);
			break;
		}

		case IVP_BALL:
			rad = obj.get_shift_core_f_object().real_length();
			break;

		default:
			throw ivp_fatal_error();
		}

		radius = rad + obj.get_extra_radius();
		return true;
	}

	public int RayHits(in Vector start, in Vector direction, float length, Span<PhysicsRayHit> hits)
	{
		IVP_Ray_Solver_Template templ = new();
		PhysicsWorld.SetupRay(templ, start, direction, length);
		IVP_Ray_Solver_Min_Hash solver = new(templ);
		solver.check_ray_against_object(@object);
		return PhysicsWorld.CollectRayHits(solver.get_result_min_hash(), hits);
	}

	public Vector CenterOfMass(PhysicsShape? shape)
	{
		IVP_U_Matrix m_world_f_object = default;
		@object.get_m_world_f_object_AT(ref m_world_f_object);

		IVP_U_Point center_ws = default;
		if (shape != null)
		{
			IVP_U_Point center_os = default;
			shape.manager.get_mass_center(ref center_os);
			m_world_f_object.inline_vmult4(in center_os, ref center_ws);
		}
		else
		{
			center_ws.set(in m_world_f_object.get_position());
		}
		return ToVector(center_ws);
	}

	public Vector GetVelocity()
	{
		return ToVector(@object.get_core().speed);
	}

	public Vector GetRotSpeedCS()
	{
		return ToVector(@object.get_core().rot_speed);
	}

	public void AddCoreVelocity(in Vector velocity)
	{
		ref IVP_U_Float_Point speed = ref @object.physical_core.speed;
		speed.k[0] += velocity.X;
		speed.k[1] += velocity.Y;
		speed.k[2] += velocity.Z;
	}

	public void AddVelocity(in Vector velocity)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, velocity);
		@object.async_add_speed_object_ws(in p);
	}

	public void AddRotSpeedCS(in Vector speed)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, speed);
		@object.async_add_rot_speed_object_cs(in p);
	}

	public void PushAtPoint(in Vector impulse, in Vector point)
	{
		IVP_U_Float_Point impulse_ws = default;
		ToIvp(ref impulse_ws, impulse);
		IVP_U_Point point_ws = default;
		ToIvp(ref point_ws, point);
		@object.async_push_object_ws(in point_ws, in impulse_ws);
	}

	public void CenterPush(in Vector impulse, float factor)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, impulse);
		@object.get_core().async_center_push_core_multiple_ws(in p, factor);
	}

	public void RotPush(in Vector impulse, float factor, bool coreSpace)
	{
		IVP_U_Float_Point p = default;
		ToIvp(ref p, impulse);
		if (coreSpace)
		{
			@object.get_core().async_rot_push_core_multiple_cs(in p, factor);
		}
		else
		{
			@object.get_core().async_rot_push_core_multiple_ws(in p, factor);
		}
	}

	public void EnsureInSimulation()
	{
		@object.ensure_in_simulation();
	}

	public void DisableSimulation()
	{
		@object.disable_simulation();
	}

	public void Attach(PhysicsBody child, float distance, bool copyGroup)
	{
		if (copyGroup)
		{
			CopyGroup(child.@object.nocoll_group_ident, @object.nocoll_group_ident);
		}
		IVP_Object_Attach.attach_object(@object, child.@object, distance);
	}

	public void Detach(in PhysicsBodyParms parms)
	{
		IVP_Real_Object obj = @object;
		IVP_Template_Real_Object templ = new();
		SetupTemplate(templ, parms);
		templ.physical_unmoveable = IVP_FALSE;
		templ.material = PhysicsWorld.material;
		if (obj.get_type() == IVP_BALL)
		{
			templ.extra_radius = obj.extra_radius;
		}
		IVP_Object_Attach.detach_object(obj, templ);
	}

	public void RepositionAttached(in Vector position, in Quaternion orientation)
	{
		IVP_U_Point point = default;
		ToIvp(ref point, position);
		IVP_U_Quat rotation = default;
		ToIvp(ref rotation, orientation);
		IVP_Object_Attach.reposition_object_Ros(null, @object, in rotation, in point, IVP_FALSE);
	}

	public PhysicsBodyState DebugState()
	{
		IVP_Core core = @object.get_core();
		PhysicsBodyState state = default;
		state.Position = ToVector(core.pos_world_f_core_last_psi);
		state.Speed = ToVector(core.speed);
		state.RotSpeed = ToVector(core.rot_speed);
		state.Orientation = ToQuaternion(core.q_world_f_core_last_psi);
		state.Moving = IVP_MTIS_SIMULATED(core.movement_state);
		return state;
	}
}
