#pragma once

#ifndef RENDERMGR_H
#define RENDERMGR_H

#include <list>
#include <map>

#include "RendComp.h"
#include <EngBase/IEngineComponent.h>
#include "IRenderer.h"
#include <EngBase/SysConsumerDesc.h>
#include "RenderArchetype.h"

/*
 * RenderMgr.h
 *
 * The DACOM "RenderManager" component, implementing IEngineComponent and
 * IRenderer2 (and thus IRenderer). The engine aggregates it (the IDAComponent
 * / aggregation plumbing is supplied by the DAComponentAggregate<> wrapper);
 * the registration hooks are the hand-written Register_/Shutdown_RenderManager
 * in RenderMgr.cpp.
 *
 * The manager owns the render components listed in the [RenderManager]
 * section of the DACOM profile. For every engine archetype it lets them create
 * render archetypes, one per level of detail, and it renders an instance by
 * choosing a level and handing the instance to the component of that level.
 */
#define CLSID_RenderManager "RenderManager"

struct RenderMgr : public IEngineComponent, public IRenderer2
{
	BEGIN_DACOM_MAP_INBOUND(RenderMgr)
	DACOM_INTERFACE_ENTRY2(IID_IRenderer2, IRenderer2)
	DACOM_INTERFACE_ENTRY2(IID_IRenderer, IRenderer)
	DACOM_INTERFACE_ENTRY2(IID_IEngineComponent, IEngineComponent)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	END_DACOM_MAP()

	RenderMgr();
	~RenderMgr();

	DA_HEAP_DEFINE_NEW_OPERATOR(RenderMgr);

	// Called by the DACOM factory immediately after construction. Any failure
	// makes the factory delete the object again.
	GENRESULT init(SYSCONSUMERDESC* info);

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

	// *** IRenderer methods ***

	DEFMETHOD_(BOOL32, get_archetype_statistics)(ARCHETYPE_INDEX arch_index, float lod_fraction, StatType statistic, DACOM_VARIANT out_value) override;
	DEFMETHOD_(BOOL32, get_archetype_bounding_box)(ARCHETYPE_INDEX arch_index, float lod_fraction, SINGLE* out_box) override;
	DEFMETHOD_(BOOL32, get_archetype_centroid)(ARCHETYPE_INDEX arch_index, float lod_fraction, Vector& out_centroid) override;
	DEFMETHOD_(BOOL32, split_archetype)(ARCHETYPE_INDEX arch_index, const Vector& normal, float d, ARCHETYPE_INDEX r0, ARCHETYPE_INDEX r1, U32 sa_flags, INSTANCE_INDEX inst_index) override;
	DEFMETHOD_(vis_state, render_instance)(ICamera* camera, INSTANCE_INDEX inst_index, float lod_fraction, U32 flags, const Transform* tr, IMaterial* material) override;

	// *** IRenderer2 methods ***

	DEFMETHOD(get_instance_num_lods)(INSTANCE_INDEX inst_index, S32* out_num_lods) override;
	DEFMETHOD(get_instance_lod)(INSTANCE_INDEX inst_index, S32* out_lod) override;
	DEFMETHOD(set_instance_lod)(INSTANCE_INDEX inst_index, S32 lod) override;
	DEFMETHOD(get_archetype_num_lods)(ARCHETYPE_INDEX arch_index, S32* out_num_lods) override;
	DEFMETHOD(get_archetype_lod)(ARCHETYPE_INDEX arch_index, S32* out_lod) override;
	DEFMETHOD(set_archetype_lod)(ARCHETYPE_INDEX arch_index, S32 lod) override;
	DEFMETHOD(get_archetype_lod_range)(ARCHETYPE_INDEX arch_index, S32 lod, float* out_min_distance, float* out_max_distance) override;
	DEFMETHOD(set_archetype_lod_range)(ARCHETYPE_INDEX arch_index, S32 lod, float min_distance, float max_distance) override;
	DEFMETHOD(get_instance_lod_range)(INSTANCE_INDEX inst_index, S32 lod, float* out_min_distance, float* out_max_distance) override;
	DEFMETHOD(set_instance_lod_range)(INSTANCE_INDEX inst_index, S32 lod, float min_distance, float max_distance) override;
	DEFMETHOD_(BOOL32, get_archetype_lod_statistics)(ARCHETYPE_INDEX arch_index, S32 lod, StatType statistic, DACOM_VARIANT out_value) override;
	DEFMETHOD(set_archetype_flags)(ARCHETYPE_INDEX arch_index, U32 unknown, U32 flags) override;
	DEFMETHOD(set_instance_flags)(INSTANCE_INDEX inst_index, U32 unknown, U32 flags) override;
	DEFMETHOD(get_archetype_flags)(ARCHETYPE_INDEX arch_index, U32 unknown, U32* out_flags) override;
	DEFMETHOD(get_instance_flags)(INSTANCE_INDEX inst_index, U32 unknown, U32* out_flags) override;

protected:

	typedef std::map<ARCHETYPE_INDEX, RenderArchetype>	APPR_ARCH_MAP;
	typedef std::list<IRenderComponent*>				COMPONENT_LIST;

	// Creates the render components the [RenderManager] section of the DACOM
	// profile lists / releases them again.
	GENRESULT load_render_components(void);
	GENRESULT unload_render_components(void);

	// The two kinds of render archetype: one level of detail per "LevelN"
	// directory of the "MultiLevel" directory of the file system, or a single
	// level made from the file system itself.
	GENRESULT create_multilevel_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys);
	GENRESULT create_simple_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys);

	// The render data of an engine archetype, NULL if there is none.
	RenderArchetype* find_archetype(ARCHETYPE_INDEX arch_index);

	// An entry exists for every engine archetype a render component could
	// make something of.
	APPR_ARCH_MAP	archetypes;

	// The render components, in the order of the profile.
	COMPONENT_LIST	components;

	// The system container, handed to the render components.
	IDAComponent*	system;

	bool			render_components_loaded;
};

#endif // RENDERMGR_H
