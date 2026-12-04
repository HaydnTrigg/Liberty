#include "Deformable.h"

#include <IProfileParser_Utility.h>		// opt_get_u32

#include <EngBase/IChannel.h>

#include "DeformableObject.h"
#include "EyeMaterial.h"

/*
 * Deformable.cpp
 *
 * deformable2.dll - the DACOM "Deformable" component.
 */

namespace Deform
{
	IDAComponent*		SYSTEM;
	IMaterialLibrary*	MATLIB;
	IRenderPipeline8B*	PIPE;
	IEngine*			ENG;
	IAnimation2*		ANIM;
	IChannel*			CHANNEL;
	IRenderer*			RENDERER;
	IRPVertexBuffer*	VB;
	IRPIndexBuffer*		IB;

	float				deform_period;

	static CreateInstanceCallback	create_instance_callback;
	static void*					create_instance_context;
}

void Deform::set_create_instance_callback(CreateInstanceCallback callback, void* context)
{
	create_instance_callback = callback;
	create_instance_context = context;
}

//--------------------------------------------------------------------------//
// Deformable
//--------------------------------------------------------------------------//

Deformable::Deformable(void)
{
	SYSTEM		= NULL;
	MATLIB		= NULL;
	PIPE		= NULL;
	ENG			= NULL;
	ANIM		= NULL;
	CHANNEL		= NULL;
	RENDERER	= NULL;
	VB			= NULL;
	IB			= NULL;
}

Deformable::~Deformable(void)
{
	close();

	if (SYSTEM)
	{
		SYSTEM->Release();
		SYSTEM = NULL;
	}
}

GENRESULT Deformable::init(SYSCONSUMERDESC* desc)
{
	// we are an engine aggregate
	//

	if ((SYSTEM = desc->system) == NULL)
	{
		return GR_GENERIC;
	}
	SYSTEM->AddRef();

	ICOManager* DACOM = DACOM_Acquire();
	COMPTR<IProfileParser> parser;

	if (SUCCEEDED(DACOM->QueryInterface(IID_IProfileParser, parser)))
	{
		U32 rate;

		opt_get_u32(DACOM, parser, CLSID_Deformable, "DeformRate", 0, &rate);

		if (rate == 0)
		{
			deform_period = 0;
		}
		else
		{
			deform_period = 1.0f / rate;
		}
	}

	if (FAILED(static_cast<IDeformable*>(this)->QueryInterface(IID_IEngine, (void**)&ENG)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IEngine, unable to continue.");
		SYSTEM->Release();
		SYSTEM = NULL;
		return GR_GENERIC;
	}
	ENG->Release();		// release peer reference

	// don't call Initialize as it will be called for us
	// after we are aggregated.

	return GR_OK;
}

void Deformable::close(void)
{
	if (PIPE)
	{
		PIPE->Release();
		PIPE = NULL;
	}

	if (MATLIB)
	{
		MATLIB->Release();
		MATLIB = NULL;
	}

	if (IB)
	{
		IB->Release();
		IB = NULL;
	}

	if (VB)
	{
		VB->Release();
		VB = NULL;
	}
}

//--------------------------------------------------------------------------//
// IAggregateComponent
//--------------------------------------------------------------------------//

/*
 * Called by the engine after it has aggregated all of its components:
 * acquires what the library needs of the system and of the engine, and
 * registers the material of the eyes.
 */
GENRESULT Deformable::Initialize(void)
{
	close();

	// get system interfaces
	//
	if (FAILED(SYSTEM->QueryInterface(IID_IRenderPipeline8B, (void**)&PIPE)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IRenderPipeline, unable to continue.");
		close();
		return GR_GENERIC;
	}

	if (FAILED(SYSTEM->QueryInterface(IID_IMaterialLibrary, (void**)&MATLIB)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IMaterialLibrary, unable to continue.");
		close();
		return GR_GENERIC;
	}

	if (FAILED(SYSTEM->QueryInterface(IID_IRPVertexBuffer, (void**)&VB)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IVertexBufferManager, unable to continue.");
		close();
		return GR_GENERIC;
	}

	if (FAILED(SYSTEM->QueryInterface(IID_IRPIndexBuffer, (void**)&IB)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IIndexBufferManager, unable to continue.");
		close();
		return GR_GENERIC;
	}

	// get engine interfaces

	if (FAILED(ENG->QueryInterface(IID_IAnimation2, (void**)&ANIM)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IAnimation2, unable to continue");
		close();
		return GR_GENERIC;
	}
	ANIM->Release();	// release peer reference

	if (FAILED(ENG->QueryInterface(IID_IChannel, (void**)&CHANNEL)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IChannel, unable to continue");
		close();
		return GR_GENERIC;
	}
	CHANNEL->Release();	// release peer reference

	if (FAILED(ENG->QueryInterface(IID_IRenderer, (void**)&RENDERER)))
	{
		GENERAL_ERROR("Deform: Initialize: Unable to acquire IID_IRenderer, unable to continue");
		close();
		return GR_GENERIC;
	}
	RENDERER->Release();	// release peer reference

	RegisterEyeMaterial(MATLIB);

	return GR_OK;
}

//--------------------------------------------------------------------------//
// IEngineComponent
//--------------------------------------------------------------------------//

BOOL32 Deformable::create_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	return FALSE;
}

void Deformable::duplicate_archetype(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index)
{
}

void Deformable::destroy_archetype(ARCHETYPE_INDEX arch_index)
{
}

GENRESULT Deformable::query_archetype_interface(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif)
{
	return GR_GENERIC;
}

// The instances of a skeleton that is being made are its bones.
BOOL32 Deformable::create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index)
{
	BOOL32 result = FALSE;

	if (create_instance_callback)
	{
		result = create_instance_callback(inst_index, arch_index, create_instance_context);
	}

	return result;
}

void Deformable::destroy_instance(INSTANCE_INDEX inst_index)
{
}

void Deformable::update_instance(INSTANCE_INDEX inst_index, SINGLE dt)
{
}

GENRESULT Deformable::query_instance_interface(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif)
{
	return GR_GENERIC;
}

void Deformable::update(SINGLE dt)
{
}

//--------------------------------------------------------------------------//
// IDeformable
//--------------------------------------------------------------------------//

GENRESULT Deformable::create(HANDLE& dh, const DeformDesc& desc, Animation::IEventHandler* callback, void* user_data, IEngineInstance* user_instance)
{
	return create(dh, const_cast<DeformDesc&>(desc), callback, user_data, user_instance);
}

GENRESULT Deformable::create(HANDLE& dh, IFileSystem* mesh_parent, const char* mesh_name, IFileSystem* skeleton_parent, Animation::IEventHandler* callback, void* user_data, IEngineInstance* user_instance)
{
	return GR_GENERIC;
}

GENRESULT Deformable::create(HANDLE& dh, DeformDesc& desc, Animation::IEventHandler* callback, void* user_data, IEngineInstance* user_instance)
{
	if (desc.num_parts <= 0)
	{
		return GR_INVALID_PARMS;
	}

	DeformableObject* d = new DeformableObject;
	if (d)
	{
		if (d->create(desc, callback, user_data, user_instance))
		{
			dh = d;
			return GR_OK;
		}

		delete d;
		dh = NULL;
	}

	return GR_GENERIC;
}

GENRESULT Deformable::destroy(HANDLE dh)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->destroy();
		delete d;
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::start_motion(	HANDLE dh, SCRIPT_INST& inst, SCRIPT_SET_ARCH script_set, const char* script_name,
									float start_time, float transition_duration, float time_scale, float weight,
									unsigned int flags, float heading, void* user_data)
{
	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;

		inst = d->start_motion(script_set, script_name, start_time, transition_duration, time_scale, weight, flags, heading, user_data);
		if (inst != INVALID_SCRIPT_INST)
		{
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT Deformable::start_motion_locked(	HANDLE dh, SCRIPT_INST& inst, SCRIPT_SET_ARCH set, const char* script_name,
											float start_time, float transition_duration, float time_scale, float weight,
											unsigned int flags, float heading, INSTANCE_INDEX locked_bone)
{
	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;

		inst = d->start_motion_locked(set, script_name, start_time, transition_duration, time_scale, weight, flags, heading, locked_bone);
		if (inst != INVALID_SCRIPT_INST)
		{
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT Deformable::stop_motion(HANDLE dh)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->stop_motion();
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::stop_single_motion(HANDLE dh, const SCRIPT_INST inst)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->stop_single_motion(inst);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::start_aim(HANDLE dh, HANDLE& aim_handle, const AimDesc& desc, float transition_duration)
{
	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;

		aim_handle = d->start_aim(desc, transition_duration);
		if (aim_handle != INVALID_HANDLE_VALUE)
		{
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

GENRESULT Deformable::end_aim(HANDLE dh, HANDLE aim_handle)
{
	GENRESULT result;

	if (dh && aim_handle)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->end_aim(aim_handle);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::pause(HANDLE dh)
{
	return GR_GENERIC;
}

GENRESULT Deformable::resume(HANDLE dh)
{
	return GR_GENERIC;
}

GENRESULT Deformable::update(HANDLE dh, float dt, const int* mesh_index)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->deform(mesh_index, dt);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::render(HANDLE dh, struct ICamera* camera, const int* mesh_index, struct IMaterial* material, vis_state& vis, U32 flags)
{
	if (dh == NULL)
	{
		vis = VS_UNKNOWN;
		return GR_GENERIC;
	}

	DeformableObject* d = (DeformableObject*)dh;
	d->render(mesh_index, camera, vis, material, flags);

	return GR_OK;
}

GENRESULT Deformable::render_alpha(HANDLE dh, struct ICamera* camera, const int* mesh_index, U8 alpha)
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_root(HANDLE dh, INSTANCE_INDEX& index) const
{
	GENRESULT result;

	if (dh)
	{
		const DeformableObject* d = (const DeformableObject*)dh;
		index = d->get_root();
		result = GR_OK;
	}
	else
	{
		index = INVALID_INSTANCE_INDEX;
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::set_position(HANDLE dh, const Vector& p)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->set_position(p);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::set_orientation(HANDLE dh, const Matrix& R)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->set_orientation(R);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::set_heading_axis(HANDLE dh, Axis ax)
{
	return GR_GENERIC;
}

GENRESULT Deformable::set_up_axis(HANDLE dh, Axis ax)
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_heading_quat(HANDLE dh, Quaternion& q) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::set_floor_height(HANDLE dh, float height)
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->set_floor_height(height);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::visible_rect(HANDLE dh, BOOL32& vis, RECT& rect, struct ICamera* camera)
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_num_active_scripts(HANDLE dh, U32& num_active_scripts) const
{
	GENRESULT result;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		num_active_scripts = d->get_num_active_scripts();
		result = GR_OK;
	}
	else
	{
		num_active_scripts = 0;
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::describe_active_scripts(HANDLE dh, ActiveScriptDesc* desc) const
{
	GENRESULT result;

	if (dh && desc)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->describe_active_scripts(desc);
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::get_num_bones(HANDLE dh, U32& num_bones) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::intersect_ray(HANDLE dh, BOOL32& hit, Vector& intersection, Vector& normal, const Vector& origin, const Vector& direction, int& num_bones_hit, INSTANCE_INDEX* bones_hit, const int* mesh_index) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_DeformableObject(HANDLE dh, const DeformableObject*& do_ptr) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_num_hardpoints(HANDLE dh, U32& num_hardpoints) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_hardpoints(HANDLE dh, const HardpointDesc*& hardpoints) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_bone_indices(HANDLE dh, INSTANCE_INDEX* bone_indices, int array_length) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_face_vertex_counts(HANDLE dh, const int* mesh_index, int** faces, int** vertices) const
{
	return GR_GENERIC;
}

GENRESULT Deformable::get_floor_height(HANDLE dh, float& height) const
{
	GENRESULT result;

	if (dh)
	{
		const DeformableObject* d = (const DeformableObject*)dh;
		height = d->floor_height;
		result = GR_OK;
	}
	else
	{
		result = GR_GENERIC;
	}

	return result;
}

GENRESULT Deformable::enumerate_hardpoints(HANDLE dh, DEFORM_HARDPOINT_CALLBACK callback, void* context)
{
	GENRESULT result = GR_GENERIC;

	if (dh)
	{
		DeformableObject* d = (DeformableObject*)dh;
		d->enumerate_hardpoints(callback, context);
		result = GR_OK;
	}

	return result;
}

GENRESULT Deformable::get_statistics(HANDLE dh, DeformableStatistics* stats) const
{
	GENRESULT result = GR_GENERIC;

	if (dh)
	{
		const DeformableObject* d = (const DeformableObject*)dh;
		if (d->get_statistics(stats))
		{
			result = GR_OK;
		}
	}

	return result;
}

GENRESULT Deformable::get_bounding_sphere(HANDLE dh, float* radius, Vector* center) const
{
	GENRESULT result = GR_GENERIC;

	if (dh)
	{
		const DeformableObject* d = (const DeformableObject*)dh;
		if (d->get_bounding_sphere(radius, center))
		{
			result = GR_OK;
		}
	}

	return result;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_deformableFactory = nullptr;

extern "C"
{
	/*
	 * Registers the Deformable component factory with the component manager.
	 * The material of the eyes is registered later, when the engine
	 * initializes the component.
	 */
	void Register_Deformable()
	{
		g_deformableFactory = RegisterComponentFactory<DAComponentAggregate<Deformable>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_Deformable, DACOM_NORMAL_PRIORITY);
	}

	/*
	 * Unregisters the component factories of the library.
	 */
	void Shutdown_Deformable()
	{
		Shutdown_EyeMaterial();

		if (g_deformableFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_deformableFactory, CLSID_Deformable);
			g_deformableFactory = nullptr;
		}
	}
}
