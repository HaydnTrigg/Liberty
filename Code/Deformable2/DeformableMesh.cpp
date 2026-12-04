#include "DeformableMesh.h"

#include <map>

#include "DeformablePartArchetype.h"
#include "RigidMesh.h"

/*
 * DeformableMesh.cpp
 *
 * deformable2.dll - the cache of the meshes of deformable parts.
 */

// Every mesh that is loaded, by the CRC of its name.
typedef std::map<U32, DeformableMesh*> MeshMap;
static MeshMap meshes;

DeformableMesh* DeformableMesh::create(SkeletonInstance* skeleton, IFileSystem* file, const char* name, bool dynamic)
{
	DeformableMesh* result = NULL;

	U32 id = DACOM_CRC::GetCRC32(name);
	MeshMap::iterator found = meshes.find(id);
	if (found != meshes.end())
	{
		DeformableMesh* mesh = found->second;
		mesh->add_ref();
		return mesh;
	}

	DeformablePartArchetype* arch = new DeformablePartArchetype(name);
	if (arch->load(skeleton, file))
	{
		result = arch;
		arch->dynamic = dynamic;
	}
	else
	{
		delete arch;

		// Not a skinned mesh: something rendcomp's VMesh can draw?
		ARCHETYPE_INDEX arch_index = ENG->create_archetype(name, file);
		if (arch_index != INVALID_ARCHETYPE_INDEX)
		{
			// A VMesh archetype answers to the name of the mesh library with its
			// own interface (see IVMesh.h).
			COMPTR<IVMeshPart> part;
			if (FAILED(ENG->query_archetype_interface(arch_index, IID_IVMeshLibrary, (IDAComponent**)(void**)part)))
			{
				ENG->release_archetype(arch_index);
			}
			else
			{
				result = new RigidMesh(name, arch_index, part);
			}
		}
	}

	if (result == NULL)
	{
		GENERAL_WARNING(TEMPSTR("Deformable: Could not load mesh %s", name));
		return NULL;
	}

	meshes[id] = result;
	return result;
}

S32 DeformableMesh::add_ref(void)
{
	return ++ref_cnt;
}

S32 DeformableMesh::release(void)
{
	S32 result = --ref_cnt;
	if (result <= 0)
	{
		meshes.erase(id);
		delete this;
	}
	return result;
}
