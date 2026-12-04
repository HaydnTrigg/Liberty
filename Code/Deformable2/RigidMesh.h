#pragma once

#ifndef RIGIDMESH_H
#define RIGIDMESH_H

#include "DeformableMesh.h"

#include <RendComp/VMesh/IVMesh.h>

/*
 * RigidMesh.h
 *
 * A mesh of a deformable part that is not skinned by this library: an engine
 * archetype that rendcomp's VMesh draws, attached to the root bone of the
 * part's skeleton. The bones of the skeleton are handed to the render
 * pipeline as the world matrices 1.. for vertex blending.
 */

struct RigidMesh : public DeformableMesh
{
	ARCHETYPE_INDEX		arch_index;
	COMPTR<IVMeshPart>	part;

	// Takes over the reference on the archetype.
	RigidMesh(const char* name, ARCHETYPE_INDEX _arch_index, IVMeshPart* _part);
	~RigidMesh(void);

	// *** DeformableMesh methods ***

	bool render(ICamera* camera, DeformablePart* owner) override;
};

#endif // RIGIDMESH_H
