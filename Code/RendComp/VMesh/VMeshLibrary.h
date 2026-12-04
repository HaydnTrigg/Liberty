#pragma once

#ifndef VMESHLIBRARY_H
#define VMESHLIBRARY_H

#include "RendComp.h"
#include "IVMesh.h"

/*
 * VMeshLibrary.h
 *
 * The DACOM "VMeshLibrary" component, implementing IVMeshLibrary and
 * IAggregateComponent. It loads the meshes of a model file; the VMesh parts
 * and wireframes of the file then find them by name CRC (see VMeshData.h).
 * The IDAComponent / aggregation plumbing is supplied by the
 * DAComponentAggregate<> wrapper.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/VMesh/
 * VMeshLibrary.cpp).
 */

#define CLSID_VMeshLibrary "VMeshLibrary"

struct VMeshLibrary : public IAggregateComponent, public IVMeshLibrary
{
	BEGIN_DACOM_MAP_INBOUND(VMeshLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IVMeshLibrary, IVMeshLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
		END_DACOM_MAP()

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

	// *** IVMeshLibrary methods ***

	VMESHLIBRARY load_library(IFileSystem* filesys, S32 min_lod) override;
	void free_library(VMESHLIBRARY library) override;
};

// Register / unregister the component factory (called by Register_VMesh /
// Shutdown_VMesh).
void RegisterVMeshLibrary(void);
void ShutdownVMeshLibrary(void);

#endif // VMESHLIBRARY_H
