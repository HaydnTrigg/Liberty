#pragma once

#ifndef MATERIAL_H
#define MATERIAL_H

#include "IMaterial.h"
#include "IBatchedMaterial.h"
#include "IMaterialBatcher.h"

/*
 * Material.h
 *
 * The DACOM "BatchedMaterial" component, implementing IMaterial and
 * IBatchedMaterial, plus the DECLARE_MATERIAL registration macros every
 * material uses.
 *
 * A batched material wraps another material (its "super type", aggregated into
 * it) and forwards IMaterial to it, except that render queues the primitive
 * with the MaterialBatcher instead of drawing. MaterialBatcher creates one for
 * every material its batch maps select. The shipped component exposes
 * IMaterial at +0 and IBatchedMaterial at +4.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL( BatchedMaterial, IS_AGGREGATE ) in Material.cpp.
 */
#define CLSID_BatchedMaterial "BatchedMaterial"
struct BatchedMaterial : public IMaterial, public IBatchedMaterial
{
	BEGIN_DACOM_MAP_INBOUND(BatchedMaterial)
		DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
		DACOM_INTERFACE_ENTRY2(IID_IBatchedMaterial, IBatchedMaterial)
		END_DACOM_MAP()

	BatchedMaterial();
	~BatchedMaterial();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// *** IMaterial methods ***

	DEFMETHOD(initialize)(IDAComponent* system_container) override;
	DEFMETHOD(load_from_filesystem)(IFileSystem* IFS) override;
	DEFMETHOD(write_to_filesystem)(IFileSystem* IFS) override;
	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(set_name)(const char* new_name) override;
	DEFMETHOD(get_name)(char* out_name, U32 max_name_len) override;
	DEFMETHOD(get_type)(char* out_type, U32 max_type_len) override;
	DEFMETHOD(get_num_passes)(U32* out_num_passes) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	DEFMETHOD(get_num_material_options)(U32* out_num_options) override;
	DEFMETHOD(get_material_option)(U32 option_index, MATERIAL_OPTION* out_option) override;
	DEFMETHOD(get_material_option_value)(U32 option_index, MATERIAL_OPTION_VALUE* out_value) override;
	DEFMETHOD(set_material_option_value)(U32 option_index, const MATERIAL_OPTION_VALUE* value) override;
	const char* get_type_name(void) override;

	// *** IBatchedMaterial methods ***

	DEFMETHOD(set_super_type)(const char* super_type) override;
	DEFMETHOD(set_bin)(U32 bin) override;
	DEFMETHOD(get_bin)(U32* out_bin) override;
	DEFMETHOD(super_apply)(MaterialContext* context) override;
	DEFMETHOD(super_unapply)(MaterialContext* context) override;
	DEFMETHOD(super_render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;

protected:

	U32					bin;			// batcher bin, 0xFFFFFFFF until chosen
	IDAComponent*		super_inner;	// the aggregated wrapped material (owned)
	IMaterial*			super;			// its IMaterial, held without a reference
	IMaterialBatcher*	batcher;		// held without a reference
};

// The 3D math engine the shading code works out its transforms with, created
// on first use.
struct I3DMathEngine;
I3DMathEngine* GetMathEngine(void);

//
// Type macros used by DECLARE_MATERIAL
//
#define IS_AGGREGATE(cls) DAComponentFactory2< DAComponentAggregate<cls>, AGGDESC >
#define IS_SIMPLE(cls) DAComponentFactory< DAComponent<cls>, DACOMDESC >


// DECLARE_MATERIAL
//
// Use this macro to declare the code to register this material.
// See the standard materials for examples of how to use this macro.
//
// The Register_/Shutdown_ pair behaves like the hand-written registration
// hooks it replaces: Register_ creates the component factory and registers it
// with DACOM, retaining the factory pointer so Shutdown_ can later unregister
// it.
//
#define DECLARE_MATERIAL(comp,type) \
static IComponentFactory *s ## comp = nullptr;	\
bool Register_ ## comp( void ) \
{\
	s ## comp = new type(comp)( CLSID_ ## comp );\
	if( s ## comp == NULL ) {\
		return false;\
	}\
	DACOM_Acquire()->RegisterComponent( s ## comp, CLSID_ ## comp, DACOM_NORMAL_PRIORITY );	\
	s ## comp ->Release();	\
	return true; \
}\
void Shutdown_ ## comp( void ) \
{\
	if( s ## comp != NULL ) {\
		DACOM_Acquire()->UnregisterComponent( s ## comp, CLSID_ ## comp );\
		s ## comp = nullptr;\
	}\
}

// DECLARE_MATERIAL_WITH_IMPL
//
// Use this macro to declare the code to register this material.
// See the standard materials for examples of how to use this macro.
//
#define DECLARE_MATERIAL_WITH_IMPL(mtl,impl,type) \
static IComponentFactory *s ## mtl = nullptr;	\
bool Register_ ## mtl( void ) \
{\
	s ## mtl = new type(impl)( CLSID_ ## mtl );\
	if( s ## mtl == NULL ) {\
		return false;\
	}\
	DACOM_Acquire()->RegisterComponent( s ## mtl, CLSID_ ## mtl, DACOM_NORMAL_PRIORITY );	\
	s ## mtl ->Release();	\
	return true; \
}\
void Shutdown_ ## mtl( void ) \
{\
	if( s ## mtl != NULL ) {\
		DACOM_Acquire()->UnregisterComponent( s ## mtl, CLSID_ ## mtl );\
		s ## mtl = nullptr;\
	}\
}

// REGISTER_MATERIAL
//
// Place a call to this macro in the DllMain in Materials.cpp
// to register a material component.  See DllMain() for more information.
//
#define REGISTER_MATERIAL(comp) \
extern bool Register_ ## comp( void );	\
	Register_ ## comp();

// SHUTDOWN_MATERIAL
//
// Place a call to this macro in the DllMain in Materials.cpp to unregister a
// material component previously registered with REGISTER_MATERIAL.
//
#define SHUTDOWN_MATERIAL(comp) \
extern void Shutdown_ ## comp( void );	\
	Shutdown_ ## comp();

#endif // MATERIAL_H
