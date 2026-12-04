#pragma once

#ifndef IENGINECOMPONENT_H
#define IENGINECOMPONENT_H

#include <DACOM.h>

#include "IEngine.h"		// ARCHETYPE_INDEX, INSTANCE_INDEX

/*
 * IEngineComponent.h
 *
 * The interface the engine (engbase.dll) drives its aggregated components
 * through. A component named in the [Engine] section of the DACOM profile
 * that answers to it is told about every archetype and every instance of the
 * engine: the Hardpoint component of engbase.dll itself, the RenderManager
 * and VMeshWire of rendcomp.dll, the components of deformable2.dll and
 * flmaterials.dll.
 *
 * Conquest's <EngComp.h>. Against the Conquest interface render_instance is
 * gone: ten methods follow IDAComponent, IAggregateComponent::Initialize
 * first.
 */

struct IFileSystem;

#define IID_IEngineComponent DACOM_MAKE_IID("IEngineComponent")
DACOM_INTERFACE(IEngineComponent, IID_IEngineComponent);

//
// Note that IEngineComponent is derived from IAggregateComponent, so every engine
// component is first initialised through IAggregateComponent::Initialize().
//
struct DACOM_NO_VTABLE IEngineComponent : public IAggregateComponent
{
	// create_archetype
	//
	// Create an archetype in the component's database.  This
	// call is the result of a call to IEngine::create_archetype().
	//
	// Returns FALSE when the component has nothing to do with the archetype.
	//
	DEFMETHOD_(BOOL32, create_archetype)(ARCHETYPE_INDEX arch_index, IFileSystem* filesys) = 0;

	// duplicate_archetype
	//
	// Copy an archetype to an archetype with a new index.
	//
	DEFMETHOD_(void, duplicate_archetype)(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index) = 0;

	// destroy_archetype
	//
	// Remove the archetype from the component's database.
	//
	DEFMETHOD_(void, destroy_archetype)(ARCHETYPE_INDEX arch_index) = 0;

	// query_archetype_interface
	//
	DEFMETHOD(query_archetype_interface)(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif) = 0;

	// create_instance
	//
	// Create an instance of the given archetype.
	//
	DEFMETHOD_(BOOL32, create_instance)(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index) = 0;

	// destroy_instance
	//
	DEFMETHOD_(void, destroy_instance)(INSTANCE_INDEX inst_index) = 0;

	// update_instance
	//
	DEFMETHOD_(void, update_instance)(INSTANCE_INDEX inst_index, SINGLE dt) = 0;

	// query_instance_interface
	//
	DEFMETHOD(query_instance_interface)(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif) = 0;

	// update
	//
	DEFMETHOD_(void, update)(SINGLE dt) = 0;
};

#endif // IENGINECOMPONENT_H
