#pragma once

#ifndef MATERIALANIMATION_H
#define MATERIALANIMATION_H

#include <map>

#include "IMaterialAnimation.h"

/*
 * MaterialAnimation.h
 *
 * The DACOM "MaterialAnimation" component, implementing IMatAnimLibrary and
 * IAggregateComponent. A plain DACOM component (the IDAComponent / aggregation
 * plumbing is supplied by the DAComponentAggregate<> wrapper); the registration
 * hooks are the hand-written Register_/Shutdown_MaterialAnimation in
 * MaterialAnimation.cpp.
 */
#define CLSID_MaterialAnimation "MaterialAnimation"
struct MaterialAnimation : public IMatAnimLibrary, public IAggregateComponent
{
	BEGIN_DACOM_MAP_INBOUND(MaterialAnimation)
		DACOM_INTERFACE_ENTRY2(IID_IMatAnimLibrary, IMatAnimLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
		END_DACOM_MAP()

	~MaterialAnimation();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// *** IMatAnimLibrary methods ***

	HMATANIMLIBRARY load_library(IFileSystem* IFS) override;
	void free_library(HMATANIMLIBRARY library) override;
	GENRESULT create_instance(HMATANIMLIBRARY library, const CRCString* name, IMAInstance** out_instance) override;
	GENRESULT update(HMATANIMLIBRARY library, float dt) override;

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

protected:

	// Every loaded animation by name CRC; each entry holds a reference.
	std::map<U32, IMAData*> animations;
};

/*
 * Component registration hooks, invoked from shading.dll's entry point
 * (DllMain.cpp). SHADING_DEC is the host module's export/import decoration.
 */
extern "C"
{
	SHADING_DEC void Register_MaterialAnimation();
	SHADING_DEC void Shutdown_MaterialAnimation();
}

#endif // MATERIALANIMATION_H
