#include "RigidMesh.h"

#include "DeformablePart.h"

#include <RendComp/ICamera.h>
#include <Shading/Materials/IMaterialImpl.h>	// ScopedRenderState

/*
 * RigidMesh.cpp
 *
 * deformable2.dll - a mesh of a deformable part that rendcomp's VMesh draws.
 */

RigidMesh::RigidMesh(const char* name, ARCHETYPE_INDEX _arch_index, IVMeshPart* _part) :
	DeformableMesh(name),
	arch_index(_arch_index),
	part(_part)
{
}

RigidMesh::~RigidMesh(void)
{
	if (arch_index != INVALID_ARCHETYPE_INDEX)
	{
		ENG->release_archetype(arch_index);
	}
}

bool RigidMesh::render(ICamera* camera, DeformablePart* owner)
{
	SkeletonInstance* skeleton = owner->skeleton;
	const Transform& world_to_view = camera->get_inverse_transform();

	U32 viewspace = 1;
	PIPE->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace);

	if (part)
	{
		// World matrix 0 is the one of the instance; the bones follow.
		for (int i = 0; i < skeleton->next_bone; i++)
		{
			BoneInstance& bone = skeleton->bones[i];

			if (viewspace)
			{
				Transform t = world_to_view * bone.skin;
				PIPE->set_world_n((UNKNOWN)(i + 1), &t);
			}
			else
			{
				PIPE->set_world_n((UNKNOWN)(i + 1), &bone.skin);
			}
		}

		ScopedRenderState software(PIPE, D3DRS_SOFTWAREVERTEXPROCESSING, TRUE);
		ScopedRenderState indexed(PIPE, D3DRS_INDEXEDVERTEXBLENDENABLE, TRUE);
		ScopedRenderState blend(PIPE, D3DRS_VERTEXBLEND, D3DVBF_3WEIGHTS);

		part->render(camera, skeleton->bones[0].index, 0, NULL, NULL);
	}

	return true;
}
