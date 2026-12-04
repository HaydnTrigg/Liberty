#pragma once

#ifndef FLAPPEARANCE_H
#define FLAPPEARANCE_H

#include "IFLAppearance.h"
#include "FLCameraProxy.h"

#include <EngBase/IEngineComponent.h>
#include <EngBase/SysConsumerDesc.h>
#include <RendComp/IRenderer.h>
#include <RP9/VertexBufferManager.h>
#include <Shading/ITextureLibrary.h>

/*
 * FLAppearance.h
 *
 * The DACOM "FLAppearance" component: IFLAppearance for the game and
 * IEngineComponent for the engine that aggregates it (it is listed in the
 * [Engine] section of the DACOM profile). As an engine component it has no
 * archetypes and no instances of its own; it forgets an instance's value when
 * the instance goes.
 *
 * Initialize makes the override materials (get_material) and tells the
 * materials of the library which engine they draw for (GetAppearanceEngine,
 * FLMaterials.h). The values set_value gives the instances are kept for the
 * whole library (GetRootInstanceValue).
 *
 * An aggregate DACOM component; the registration hooks are
 * Register_/Shutdown_FLAppearance in FLAppearance.cpp.
 */

#define CLSID_FLAppearance "FLAppearance"

struct IMaterialLibrary;

struct FLAppearance : public IFLAppearance, public IEngineComponent
{
	BEGIN_DACOM_MAP_INBOUND(FLAppearance)
	DACOM_INTERFACE_ENTRY2(IID_IFLAppearance, IFLAppearance)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	DACOM_INTERFACE_ENTRY2(IID_IEngineComponent, IEngineComponent)
	END_DACOM_MAP()

	FLAppearance(void) = default;
	~FLAppearance(void);

	FLAppearance(const FLAppearance&) = delete;
	FLAppearance& operator=(const FLAppearance&) = delete;

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(SYSCONSUMERDESC* desc);

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

	// *** IEngineComponent methods ***

	DEFMETHOD_(BOOL32, create_archetype)(ARCHETYPE_INDEX arch_index, IFileSystem* filesys) override;
	DEFMETHOD_(void, duplicate_archetype)(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index) override;
	DEFMETHOD_(void, destroy_archetype)(ARCHETYPE_INDEX arch_index) override;
	DEFMETHOD(query_archetype_interface)(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif) override;
	DEFMETHOD_(BOOL32, create_instance)(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index) override;
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index) override;
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, SINGLE dt) override;
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif) override;
	DEFMETHOD_(void, update)(SINGLE dt) override;

	// *** IFLAppearance methods ***

	DEFMETHOD(set_value)(INSTANCE_INDEX instance, uintptr_t value) override;
	DEFMETHOD(get_value)(INSTANCE_INDEX instance, uintptr_t* value) override;
	DEFMETHOD(restore)(INSTANCE_INDEX instance) override;
	DEFMETHOD(set_glare_direction)(const Vector& direction, const Vector& color) override;
	DEFMETHOD(set_glare)(bool enable) override;
	DEFMETHOD(get_material)(int type, IMaterial** material) override;
	DEFMETHOD(render_backdrop)(ICamera* camera, INSTANCE_INDEX instance) override;
	DEFMETHOD(render_starsphere)(ICamera* camera, INSTANCE_INDEX instance) override;
	DEFMETHOD(render_object_shadows)(ICamera* camera, const AppearanceInstance* instances, int count, int unused) override;
	DEFMETHOD(render_character_shadows)(ICamera* camera, const AppearanceInstance* instances, int count, int unused) override;
	DEFMETHOD(count_visible)(ICamera* camera, INSTANCE_INDEX instance, U32* counts) override;

protected:

	// Makes the override materials.
	void create_materials(IMaterialLibrary* material_library);

	// The shadows under the instances: the size of the archetype's bounding
	// box or a small default one (use_bounds), standing on the floor or raised
	// by the box's bottom (lift), growing (grow) and fading (fade) with the
	// height above the floor.
	GENRESULT draw_shadows(ICamera* camera, const AppearanceInstance* instances, int count, bool use_bounds, bool lift, bool grow, bool fade);

	// The engine's and the system's components, held without a reference.
	IEngine*				engine = nullptr;
	IDAComponent*			system = nullptr;
	IRenderer*				renderer = nullptr;
	IRenderPipeline8B*		render_pipeline = nullptr;
	IVertexBufferManager*	vbuffer_manager = nullptr;
	ITextureLibraryA*		texture_library = nullptr;

	DAComponent<FLCameraProxy>*	camera_proxy = nullptr;
	IMaterial*					materials[APPEARANCE_MATERIAL_COUNT] = {};	// the override materials (AppearanceMaterial)
};

extern "C"
{
	FLMATERIALS_DEC void Register_FLAppearance();
	FLMATERIALS_DEC void Shutdown_FLAppearance();
}

#endif // FLAPPEARANCE_H
