#include <DACOM.h>
#include <IMaterial.h>

#include "Material.h"

#include <windows.h>

#include <ReadFile/FileSys.h>				// IFileSystem, DAFILEDESC
#include <x86math/3dMath.h>					// I3DMathEngine, Transform, Vector
#include <Core/TempStr.h>					// TEMPSTR

/*
 * Material.cpp
 *
 * shading.dll - the DACOM "BatchedMaterial" component.
 *
 * Ported from the shipped shading.dll (dalibs Src/Shading/Materials/
 * BatchedMaterial.cpp).
 */

#define BATCHED_MATERIAL_BIN_FILE	"Bin"
#define BATCHED_MATERIAL_NO_BIN		0xFFFFFFFF

I3DMathEngine* GetMathEngine(void)
{
	static I3DMathEngine* engine = nullptr;
	if (engine == nullptr)
	{
		DA3DMATHDESC desc("3DMathEngine");
		DACOM_Acquire()->CreateInstance(&desc, (void**)&engine);
	}
	return engine;
}

BatchedMaterial::BatchedMaterial() :
	bin(BATCHED_MATERIAL_NO_BIN),
	super_inner(nullptr),
	super(nullptr),
	batcher(nullptr)
{
}

BatchedMaterial::~BatchedMaterial()
{
	if (super_inner != nullptr)
	{
		super_inner->Release();
		super_inner = nullptr;
	}
	super = nullptr;
}

/*
 * One-time initialization, driven by the DACOM factory.
 */
GENRESULT BatchedMaterial::init(AGGDESC* info)
{
	super_inner = nullptr;
	super = nullptr;
	bin = BATCHED_MATERIAL_NO_BIN;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterial
//--------------------------------------------------------------------------//

GENRESULT BatchedMaterial::initialize(IDAComponent* system_container)
{
	if (system_container->QueryInterface(IID_IMaterialBatcher, (void**)&batcher) < GR_OK)
	{
		GENERAL_ERROR("BatchedMaterial: initialize: unable to acquire IID_IMaterialBatcher");
		return GR_GENERIC;
	}
	batcher->Release();

	if (super == nullptr)
	{
		return GR_GENERIC;
	}
	return super->initialize(system_container);
}

/*
 * The bin is stored next to the wrapped material's own options; without a
 * "Bin" file verify picks it.
 */
GENRESULT BatchedMaterial::load_from_filesystem(IFileSystem* IFS)
{
	if (super == nullptr)
	{
		return GR_GENERIC;
	}

	bool loaded = false;

	DAFILEDESC desc(BATCHED_MATERIAL_BIN_FILE);
	HANDLE file = IFS->OpenChild(&desc);
	if (file != INVALID_HANDLE_VALUE)
	{
		U32 value;
		DWORD bytes_read = 0;
		if (IFS->ReadFile(file, &value, sizeof(value), &bytes_read, 0) && bytes_read == sizeof(value))
		{
			loaded = true;
			bin = value;
		}
		IFS->CloseHandle(file);
	}

	if (!loaded)
	{
		bin = BATCHED_MATERIAL_NO_BIN;
	}

	return super->load_from_filesystem(IFS);
}

GENRESULT BatchedMaterial::write_to_filesystem(IFileSystem* IFS)
{
	if (super == nullptr)
	{
		return GR_GENERIC;
	}

	bool written = false;

	DAFILEDESC desc(BATCHED_MATERIAL_BIN_FILE);
	desc.lpImplementation = "UTF";
	desc.dwDesiredAccess = GENERIC_READ | GENERIC_WRITE;
	desc.dwCreationDistribution = CREATE_ALWAYS;

	HANDLE file = IFS->OpenChild(&desc);
	if (file != INVALID_HANDLE_VALUE)
	{
		DWORD bytes_written = 0;
		written = IFS->WriteFile(file, &bin, sizeof(bin), &bytes_written, 0) && bytes_written == sizeof(bin);
		IFS->CloseHandle(file);
	}

	// As shipped: a failed write also forgets the bin.
	if (!written)
	{
		bin = BATCHED_MATERIAL_NO_BIN;
	}

	return super->write_to_filesystem(IFS);
}

/*
 * A material without a bin goes into bin 1 when it is translucent and into
 * bin 0 otherwise.
 */
GENRESULT BatchedMaterial::verify(U32 max_num_passes, float max_detail_level)
{
	if (super == nullptr)
	{
		return GR_GENERIC;
	}

	const GENRESULT result = super->verify(max_num_passes, max_detail_level);
	if (bin == BATCHED_MATERIAL_NO_BIN && result >= GR_OK)
	{
		U32 flags = 0;
		super->get_flags(&flags);
		bin = (flags & IMF_TRANSLUCENT) != 0;
	}

	return result;
}

GENRESULT BatchedMaterial::update(float dt)
{
	return (super != nullptr) ? super->update(dt) : GR_GENERIC;
}

GENRESULT BatchedMaterial::apply(MaterialContext* context)
{
	return GR_OK;
}

GENRESULT BatchedMaterial::unapply(MaterialContext* context)
{
	return GR_OK;
}

/*
 * Queues the primitive in the material's bin. A sorted primitive carries the
 * view-space depth of its object's origin.
 */
GENRESULT BatchedMaterial::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if (super == nullptr)
	{
		return GR_GENERIC;
	}

	batcher->set_current_bin(bin);

	float depth = 0.0f;
	if ((im_rf_flags & IM_RF_SORTED) != 0)
	{
		im_rf_flags |= IM_RF_HAS_DEPTH;

		Vector view_position;
		GetMathEngine()->transform(view_position, *context->world_to_view, context->object_to_world->translation);
		depth = -view_position.z;
	}

	return batcher->queue_primitive(super, context, type, start_vertex, num_vertices, start_index, num_indices, depth, im_rf_flags);
}

GENRESULT BatchedMaterial::set_name(const char* new_name)
{
	return (super != nullptr) ? super->set_name(new_name) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_name(char* out_name, U32 max_name_len)
{
	return (super != nullptr) ? super->get_name(out_name, max_name_len) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_type(char* out_type, U32 max_type_len)
{
	return (super != nullptr) ? super->get_type(out_type, max_type_len) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_num_passes(U32* out_num_passes)
{
	return (super != nullptr) ? super->get_num_passes(out_num_passes) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_flags(U32* out_flags)
{
	if (super == nullptr)
	{
		return GR_GENERIC;
	}

	U32 flags;
	if (super->get_flags(&flags) < GR_OK)
	{
		return GR_GENERIC;
	}

	*out_flags = flags | IMF_BATCHED;
	return GR_OK;
}

GENRESULT BatchedMaterial::get_num_material_options(U32* out_num_options)
{
	return (super != nullptr) ? super->get_num_material_options(out_num_options) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_material_option(U32 option_index, MATERIAL_OPTION* out_option)
{
	return (super != nullptr) ? super->get_material_option(option_index, out_option) : GR_GENERIC;
}

GENRESULT BatchedMaterial::get_material_option_value(U32 option_index, MATERIAL_OPTION_VALUE* out_value)
{
	return (super != nullptr) ? super->get_material_option_value(option_index, out_value) : GR_GENERIC;
}

GENRESULT BatchedMaterial::set_material_option_value(U32 option_index, const MATERIAL_OPTION_VALUE* value)
{
	return (super != nullptr) ? super->set_material_option_value(option_index, value) : GR_GENERIC;
}

const char* BatchedMaterial::get_type_name(void)
{
	return (super != nullptr) ? super->get_type_name() : CLSID_BatchedMaterial;
}

//--------------------------------------------------------------------------//
// IBatchedMaterial
//--------------------------------------------------------------------------//

/*
 * The wrapped material is created as an aggregate of this component, so its
 * IMaterial shares this component's reference count; the pointer kept here is
 * therefore released straight away.
 */
GENRESULT BatchedMaterial::set_super_type(const char* super_type)
{
	if (super != nullptr)
	{
		super->Release();
		super = nullptr;
	}

	AGGDESC desc(super_type);
	desc.outer = static_cast<IBatchedMaterial*>(this);
	desc.inner = &super_inner;

	IDAComponent* component = nullptr;
	if (DACOM_Acquire()->CreateInstance(&desc, (void**)&component) < GR_OK)
	{
		GENERAL_NOTICE(TEMPSTR("Batched material references invalid super type (%s)\n", super_type));
		return GR_OK;
	}

	if (super_inner->QueryInterface(IID_IMaterial, (void**)&super) >= GR_OK)
	{
		super->Release();
	}
	else if (component != nullptr)
	{
		component->Release();
	}

	return GR_OK;
}

GENRESULT BatchedMaterial::set_bin(U32 new_bin)
{
	bin = new_bin;
	return GR_OK;
}

GENRESULT BatchedMaterial::get_bin(U32* out_bin)
{
	*out_bin = bin;
	return GR_OK;
}

GENRESULT BatchedMaterial::super_apply(MaterialContext* context)
{
	return (super != nullptr) ? super->apply(context) : GR_GENERIC;
}

GENRESULT BatchedMaterial::super_unapply(MaterialContext* context)
{
	return (super != nullptr) ? super->unapply(context) : GR_GENERIC;
}

GENRESULT BatchedMaterial::super_render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return (super != nullptr) ? super->render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags) : GR_GENERIC;
}

DECLARE_MATERIAL( BatchedMaterial, IS_AGGREGATE );
