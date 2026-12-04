#pragma once

#ifndef VMESHWIRE_H
#define VMESHWIRE_H

#include <map>

#include "RendComp.h"
#include <EngBase/IEngineComponent.h>
#include "IVMesh.h"

/*
 * VMeshWire.h
 *
 * The DACOM "VMeshWire" engine component: it keeps the wireframe ("VMeshWire"
 * / "VWireData") of the archetypes that have one and hands it out as an
 * IVMeshWire. The instances have no data of their own; an instance answers
 * with the wireframe of its archetype. The IDAComponent / aggregation plumbing
 * is supplied by the DAComponentAggregate<> wrapper.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/VMesh/
 * VMeshWire.cpp).
 */

#define CLSID_VMeshWire "VMeshWire"

struct VMeshWire : public IEngineComponent
{
	BEGIN_DACOM_MAP_INBOUND(VMeshWire)
		DACOM_INTERFACE_ENTRY2(IID_IEngineComponent, IEngineComponent)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
		END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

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

protected:

	typedef std::map<ARCHETYPE_INDEX, COMPTR<IVMeshWire>> ARCHETYPE_MAP;

	ARCHETYPE_MAP archetypes;
};

// Register / unregister the component factory (called by Register_VMesh /
// Shutdown_VMesh).
void RegisterVMeshWire(void);
void ShutdownVMeshWire(void);

#endif // VMESHWIRE_H
