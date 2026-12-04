#include <Core/Immortal.h>
#include "gf/ScriptCamera.h"
#include "supt/BaseCamera.h"

/*
 * gf/ScriptCamera.cpp
 *
 * The camera entities of a script and the scripts' camera table: up to 256
 * room cameras, each with the frame, field of view and planes the scripts
 * give it, a priority and whether it may be the active one. Only the active
 * camera (the one of the highest priority) passes the scripts' changes on to
 * its room camera. A Thorn_Camera holds an entry of the table and converts
 * between the script's space and the room's; a camera reference forwards to
 * the camera entity of its name.
 */

namespace
{
	constexpr int MAX_SCRIPT_CAMERAS = 256;
	constexpr int LOWEST_CAMERA_PRIORITY = -256;

	// An entry of the camera table.
	struct ScriptCameraSlot
	{
		void reset()
		{
			camera = nullptr;
			position = Vector(0.0f, 0.0f, 0.0f);
			orientation.set_identity();
			fov = 35.0f;
			znear = 0.25f;
			zfar = 1000000.0f;
		}

		BaseCamera*		camera;
		Vector			position;
		Matrix			orientation;
		float			fov;
		float			znear;
		float			zfar;
	};

	struct ScriptCameras
	{
		ScriptCameras()
		{
			for (int i = 0; i < MAX_SCRIPT_CAMERAS; i++)
			{
				slot[i].reset();
				priority[i] = -1;
				active[i] = false;
				used[i] = false;
			}
			current = -1;
		}

		// A free entry for the room camera (-1: the table is full). It
		// becomes the active one if it may and its priority is higher.
		int add(int camera_priority, BaseCamera* base_camera, bool may_be_active)
		{
			int i = 0;
			while (i < MAX_SCRIPT_CAMERAS && used[i])
			{
				i++;
			}
			if (i == MAX_SCRIPT_CAMERAS)
			{
				return -1;
			}

			slot[i].reset();
			slot[i].camera = base_camera;
			priority[i] = camera_priority;
			active[i] = may_be_active;
			used[i] = true;

			const int highest = current != -1 ? priority[current] : LOWEST_CAMERA_PRIORITY;
			if (may_be_active && camera_priority > highest)
			{
				current = i;
			}
			return i;
		}

		// If the entry was the active one, the one of the highest priority
		// becomes active and its room camera gets its values.
		void remove(int index)
		{
			const bool was_current = index == current;

			slot[index].reset();
			priority[index] = -1;
			active[index] = false;
			used[index] = false;

			if (!was_current)
			{
				return;
			}

			int highest = LOWEST_CAMERA_PRIORITY;
			int next = -1;
			for (int i = 0; i < MAX_SCRIPT_CAMERAS; i++)
			{
				if (used[i] && active[i] && priority[i] > highest)
				{
					highest = priority[i];
					next = i;
				}
			}

			current = next;
			if (next != -1)
			{
				const ScriptCameraSlot& c = slot[next];
				BaseCamera_SetPosition(c.camera, c.position);
				BaseCamera_SetOrientation(c.camera, c.orientation);
				BaseCamera_SetFov(c.camera, c.fov);
				BaseCamera_SetZNear(c.camera, c.znear);
				BaseCamera_SetZFar(c.camera, c.zfar);
			}
		}

		void set_position(int i, const Vector& position)
		{
			slot[i].position = position;
			if (i == current)
			{
				BaseCamera_SetPosition(slot[i].camera, position);
			}
		}

		void set_orientation(int i, const Matrix& orientation)
		{
			slot[i].orientation = orientation;
			if (i == current)
			{
				BaseCamera_SetOrientation(slot[i].camera, orientation);
			}
		}

		void set_fov(int i, float fov)
		{
			slot[i].fov = fov;
			if (i == current)
			{
				BaseCamera_SetFov(slot[i].camera, fov);
			}
		}

		void set_znear(int i, float znear)
		{
			slot[i].znear = znear;
			if (i == current)
			{
				BaseCamera_SetZNear(slot[i].camera, znear);
			}
		}

		void set_zfar(int i, float zfar)
		{
			slot[i].zfar = zfar;
			if (i == current)
			{
				BaseCamera_SetZFar(slot[i].camera, zfar);
			}
		}

		ScriptCameraSlot	slot[MAX_SCRIPT_CAMERAS];
		int					priority[MAX_SCRIPT_CAMERAS];	// -1: free
		bool				active[MAX_SCRIPT_CAMERAS];		// may be the active one
		bool				used[MAX_SCRIPT_CAMERAS];
		int					current;						// the active one (-1: none)
	};

	// The table, made on its first use.
	ScriptCameras& Cameras()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<ScriptCameras> camerasStorage;
		static ScriptCameras& cameras = camerasStorage;
		return cameras;
	}

	void ReportInvalidReference(const char* label)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Using invalid camera reference %s\n", __FILE__, __LINE__, label);
	}
}

Thorn_Camera::Thorn_Camera(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	index = -1;
}

void Thorn_Camera::create(BaseCamera* camera, int priority, bool may_be_active)
{
	index = Cameras().add(priority, camera, may_be_active);
}

// A camera that found no free entry (index -1) has nothing to remove, set
// or get.
void Thorn_Camera::stop()
{
	if (index != -1)
	{
		Cameras().remove(index);
	}
}

GENRESULT Thorn_Camera::set_position(const Vector& position)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_position(index, csys.trans_from_frame(position));
	return GR_OK;
}

GENRESULT Thorn_Camera::set_orientation(const Matrix& orientation)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_orientation(index, csys.trans_from_frame(orientation));
	return GR_OK;
}

GENRESULT Thorn_Camera::set_transform(const Transform& transform)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_position(index, csys.trans_from_frame(transform.translation));
	Cameras().set_orientation(index, csys.trans_from_frame(static_cast<const Matrix&>(transform)));
	return GR_OK;
}

GENRESULT Thorn_Camera::get_position(Vector& position)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	position = csys.trans_to_frame(Cameras().slot[index].position);
	return GR_OK;
}

GENRESULT Thorn_Camera::get_orientation(Matrix& orientation)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	orientation = csys.trans_to_frame(Cameras().slot[index].orientation);
	return GR_OK;
}

GENRESULT Thorn_Camera::get_transform(Transform& transform)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	const ScriptCameraSlot& slot = Cameras().slot[index];
	transform.translation = csys.trans_to_frame(slot.position);
	static_cast<Matrix&>(transform) = csys.trans_to_frame(slot.orientation);
	return GR_OK;
}

GENRESULT Thorn_Camera::set_h_fov(SINGLE fov)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_fov(index, fov);
	return GR_OK;
}

GENRESULT Thorn_Camera::set_near_plane_distance(SINGLE nearDist)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_znear(index, nearDist);
	return GR_OK;
}

GENRESULT Thorn_Camera::set_far_plane_distance(SINGLE farDist)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	Cameras().set_zfar(index, farDist);
	return GR_OK;
}

GENRESULT Thorn_Camera::get_h_fov(SINGLE& fov)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	fov = Cameras().slot[index].fov;
	return GR_OK;
}

GENRESULT Thorn_Camera::get_near_plane_distance(SINGLE& nearDist)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	nearDist = Cameras().slot[index].znear;
	return GR_OK;
}

GENRESULT Thorn_Camera::get_far_plane_distance(SINGLE& farDist)
{
	if (index == -1)
	{
		return GR_GENERIC;
	}
	farDist = Cameras().slot[index].zfar;
	return GR_OK;
}

Thorn_CameraReference::Thorn_CameraReference(const Csys& csys, ThornScript* script, const ThornEntity& entity)
	: Thorn_Component(csys, script, entity)
{
	reference = nullptr;
}

INSTANCE_INDEX Thorn_CameraReference::get_instance()
{
	if (reference != nullptr)
	{
		return reference->get_instance();
	}
	ReportInvalidReference(label);
	return -1;
}

GENRESULT Thorn_CameraReference::set_position(const Vector& position)
{
	if (reference != nullptr)
	{
		return reference->set_position(position);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::set_orientation(const Matrix& orientation)
{
	if (reference != nullptr)
	{
		return reference->set_orientation(orientation);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::set_transform(const Transform& transform)
{
	if (reference != nullptr)
	{
		return reference->set_transform(transform);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_position(Vector& position)
{
	if (reference != nullptr)
	{
		return reference->get_position(position);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_orientation(Matrix& orientation)
{
	if (reference != nullptr)
	{
		return reference->get_orientation(orientation);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_transform(Transform& transform)
{
	if (reference != nullptr)
	{
		return reference->get_transform(transform);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::set_h_fov(SINGLE fov)
{
	if (reference != nullptr)
	{
		return reference->set_h_fov(fov);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::set_near_plane_distance(SINGLE nearDist)
{
	if (reference != nullptr)
	{
		return reference->set_near_plane_distance(nearDist);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::set_far_plane_distance(SINGLE farDist)
{
	if (reference != nullptr)
	{
		return reference->set_far_plane_distance(farDist);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_h_fov(SINGLE& fov)
{
	if (reference != nullptr)
	{
		return reference->get_h_fov(fov);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_near_plane_distance(SINGLE& nearDist)
{
	if (reference != nullptr)
	{
		return reference->get_near_plane_distance(nearDist);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}

GENRESULT Thorn_CameraReference::get_far_plane_distance(SINGLE& farDist)
{
	if (reference != nullptr)
	{
		return reference->get_far_plane_distance(farDist);
	}
	ReportInvalidReference(label);
	return GR_GENERIC;
}
