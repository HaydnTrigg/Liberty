using System;
using Liberty.Platform;

namespace Liberty.Physics;

public sealed class PhysicsCollisionState : IVP_Listener_Phantom
{
	private int intruders;
	private float intrudedTime;
	private readonly bool phantomPhysics;

	public PhysicsCollisionState(bool phantomPhysics)
	{
		this.phantomPhysics = phantomPhysics;
	}


	public void mindist_entered_volume(IVP_Controller_Phantom phantom, IVP_Mindist_Base mindist)
	{
		if (Counts(phantom, mindist))
		{
			intruders++;
		}
	}

	public void mindist_left_volume(IVP_Controller_Phantom phantom, IVP_Mindist_Base mindist)
	{
		if (Counts(phantom, mindist))
		{
			if (--intruders < 0)
			{
				Log.Error("Negative intruder count!");
			}
		}
	}

	public void phantom_is_going_to_be_deleted_event(IVP_Controller_Phantom phantom)
	{
	}

	private static IVP_Real_Object GetOtherObject(IVP_Real_Object body, IVP_Mindist_Base mindist)
	{
		IVP_Real_Object[] objects = new IVP_Real_Object[2];
		mindist.get_objects(objects);
		return Equals(body.client_data, objects[0].client_data) ? objects[1] : objects[0];
	}

	private static bool Counts(IVP_Controller_Phantom phantom, IVP_Mindist_Base mindist)
	{
		IVP_Real_Object other = GetOtherObject(phantom.get_object(), mindist);
		if (other.client_data == null)
		{
			return false;
		}
		IVP_Movement_Type other_state = other.get_movement_state();
		return phantom.get_object().get_movement_state() != IVP_MT_STATIC_PHANTOM ||
			(other_state != IVP_MT_STATIC && other_state != IVP_MT_STATIC_PHANTOM);
	}

	public void Destroy(PhysicsBody? body)
	{
		if (body != null && body.@object.get_controller_phantom() != null)
		{
			body.@object.get_controller_phantom().remove_listener_phantom(this);
		}
	}

	public void Enable(PhysicsBody body, bool enable, bool force)
	{
		IVP_Real_Object physical = body.@object;
		bool enabled = physical.is_collision_detection_enabled() == IVP_TRUE;
		if (!enable)
		{
			if (enabled)
			{
				physical.enable_collision_detection(IVP_FALSE);
				intruders = 0;
				intrudedTime = 0.0f;
			}
			return;
		}

		if (!force && !phantomPhysics)
		{
			if (physical.get_controller_phantom() != null)
			{
				physical.convert_phantom_to_object();
				intruders = 0;
				intrudedTime = 0.0f;
			}
			if (!enabled)
			{
				physical.enable_collision_detection(IVP_TRUE);
			}
		}
		else if (!enabled)
		{
			if (physical.get_controller_phantom() == null)
			{
				IVP_Template_Phantom templ = new();
				templ.full_collision = IVP_TRUE;
				physical.convert_to_phantom(templ);
				physical.get_controller_phantom().add_listener_phantom(this);
			}
			physical.enable_collision_detection(IVP_TRUE);

			if (physical.get_controller_phantom() != null && !phantomPhysics && physical.is_collision_detection_enabled() == IVP_TRUE &&
				intruders == 0)
			{
				physical.convert_phantom_to_object();
				intrudedTime = 0.0f;
			}
		}
	}

	public bool Desired(PhysicsBody body)
	{
		return body.@object.is_collision_detection_enabled() == IVP_TRUE;
	}

	public bool Actual(PhysicsBody body)
	{
		IVP_Real_Object physical = body.@object;
		return physical.is_collision_detection_enabled() == IVP_TRUE && physical.get_controller_phantom() == null;
	}

	public void Update(PhysicsBody body, float delta)
	{
		IVP_Real_Object physical = body.@object;
		if (physical.get_controller_phantom() != null && !phantomPhysics && physical.is_collision_detection_enabled() == IVP_TRUE)
		{
			if (intruders == 0)
			{
				physical.convert_phantom_to_object();
				intrudedTime = 0.0f;
			}
			else
			{
				intrudedTime += delta;
			}
		}
	}

	public int Intruders(PhysicsBody body, Span<object?> users)
	{
		IVP_Real_Object physical = body.@object;
		int count = 0;
		if (physical.get_controller_phantom() != null)
		{
			IVP_U_Set_Active<IVP_Mindist_Base> mindists = physical.get_controller_phantom().get_intruding_mindists();
			for (int i = 0; i < mindists.len(); i++)
			{
				if (mindists.element_at(i) is IVP_Mindist_Base mindist)
				{
					object? user = GetOtherObject(physical, mindist).client_data;
					if (user != null)
					{
						if (count < users.Length)
						{
							users[count] = user;
						}
						count++;
					}
				}
			}
		}
		return count;
	}
}
