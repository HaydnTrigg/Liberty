#include "RendComp.h"

#include <list>

#include "VMeshLibrary.h"
#include "VMeshData.h"
#include "VMeshBufferGroup.h"

/*
 * VMeshLibrary.cpp
 *
 * rendcomp.dll - the DACOM "VMeshLibrary" component.
 *
 * Ported from the shipped rendcomp.dll, 0x6C2ECF0 - 0x6C2F490 (dalibs
 * Src/RendComp/VMesh/VMeshLibrary.cpp). A library handle is a list of
 * references to the meshes the load_library call loaded, as in the original.
 */

#define VMESHLIBRARY_DIRECTORY	"VMeshLibrary"
#define VMESH_LOD_TAG			".lod"		// followed by the level digit in a mesh name

// What a VMESHLIBRARY handle points at.
typedef std::list<VMeshDataPtr> VMeshList;

//--------------------------------------------------------------------------//
// VMeshLibrary
//--------------------------------------------------------------------------//

GENRESULT VMeshLibrary::init(AGGDESC* info)
{
	unused(info);

	return GR_OK;
}

GENRESULT VMeshLibrary::Initialize(void)
{
	return GR_OK;
}

/*
 * Every directory under "VMeshLibrary" is a mesh, named like the directory.
 * The meshes are put into vertex / index buffer groups as they come: a mesh
 * goes into the group of the one before it unless its vertex format differs,
 * in which case a new group is started.
 *
 * As in the shipped DLL the find handle is not closed.
 */
VMESHLIBRARY VMeshLibrary::load_library(IFileSystem* filesys, S32 min_lod)
{
	VMeshList* library = NULL;
	VMeshBufferGroup* group = NULL;

	if (!filesys->SetCurrentDirectory(VMESHLIBRARY_DIRECTORY))
	{
		return NULL;
	}

	WIN32_FIND_DATA find_data;
	HANDLE find = filesys->FindFirstFile("*.*", &find_data);

	if (find != INVALID_HANDLE_VALUE)
	{
		do
		{
			const char* name = find_data.cFileName;

			if (!(find_data.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) || name[0] == '.')
			{
				continue;
			}

			if (min_lod >= 0)
			{
				const char* lod = strstr(name, VMESH_LOD_TAG);
				if (lod != NULL && lod[sizeof(VMESH_LOD_TAG) - 1] - '0' < min_lod)
				{
					continue;
				}
			}

			DAFILEDESC desc(name);
			desc.hFindFirst = find;

			COMPTR<IFileSystem> mesh_filesys;
			if (FAILED(filesys->CreateInstance(&desc, mesh_filesys)))
			{
				continue;
			}

			VMeshData* mesh = VMeshData::load(mesh_filesys, name);
			if (mesh == NULL)
			{
				GENERAL_WARNING(TEMPSTR("couldnt load %s", name));
				continue;
			}

			if (library == NULL)
			{
				library = new VMeshList;
			}
			library->push_back(mesh);

			if (group == NULL)
			{
				group = new VMeshBufferGroup;
			}

			if (!group->add(mesh))
			{
				// Another vertex format. The group so far stays with its
				// meshes; an empty one is of no use to anybody.
				if (group->is_empty())
				{
					group->free_buffers();
					delete group;
				}

				group = new VMeshBufferGroup;

				if (!group->add(mesh))
				{
					GENERAL_WARNING(TEMPSTR("couldnt add vmesh to vmeshlibrary? %s", name));
				}
			}

			// The library holds the mesh now.
			mesh->release();
		}
		while (filesys->FindNextFile(find, &find_data));
	}

	filesys->SetCurrentDirectory("..");

	if (library != NULL && library->empty())
	{
		delete library;
		library = NULL;
	}

	if (group != NULL && group->is_empty())
	{
		group->free_buffers();
		delete group;
	}

	return library;
}

void VMeshLibrary::free_library(VMESHLIBRARY library)
{
	delete static_cast<VMeshList*>(library);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* g_vmeshLibraryFactory = nullptr;

void RegisterVMeshLibrary(void)
{
	g_vmeshLibraryFactory = RegisterComponentFactory<DAComponentAggregate<VMeshLibrary>>(DACOM_LIBRARY_NAME, CLSID_VMeshLibrary, DACOM_NORMAL_PRIORITY);
}

void ShutdownVMeshLibrary(void)
{
	if (g_vmeshLibraryFactory != nullptr)
	{
		UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_vmeshLibraryFactory, CLSID_VMeshLibrary);
		g_vmeshLibraryFactory = nullptr;
	}
}
