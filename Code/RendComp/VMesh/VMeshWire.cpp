#include "RendComp.h"
#include <EngBase/SysConsumerDesc.h>	// the descriptor the engine creates its components with

#include "VMeshWire.h"
#include "VMeshData.h"
#include "VMeshBufferGroup.h"

/*
 * VMeshWire.cpp
 *
 * rendcomp.dll - the DACOM "VMeshWire" engine component.
 *
 * Ported from the shipped rendcomp.dll, 0x6C2F490 - 0x6C308C0 (dalibs
 * Src/RendComp/VMesh/VMeshWire.cpp). The archetype table was a VC6 map keyed
 * by archetype index and still is one.
 */

#define VMESHWIRE_DIRECTORY		"VMeshWire"
#define VWIREDATA_FILE			"VWireData"

//--------------------------------------------------------------------------//
// VMeshWireArch
//--------------------------------------------------------------------------//

// The wireframe of an archetype. Shared by the archetypes duplicated from it
// and by whoever queried it.
struct VMeshWireArch : public IVMeshWire
{
	BEGIN_DACOM_MAP_INBOUND(VMeshWireArch)
		DACOM_INTERFACE_ENTRY2(IID_IVMeshWire, IVMeshWire)
		END_DACOM_MAP()

	VMeshWireArch(void);
	~VMeshWireArch(void);

	// *** IVMeshWire methods ***

	const VWireData* get_wire_data(void) override;
	GENRESULT draw(void) override;
	const VMeshDataHeader* get_mesh_data(void) override;

	VWireData* wire_data;	// the "VWireData" file, a block from operator new
};

VMeshWireArch::VMeshWireArch(void) :
	wire_data(NULL)
{
}

VMeshWireArch::~VMeshWireArch(void)
{
	::operator delete(wire_data);
}

const VWireData* VMeshWireArch::get_wire_data(void)
{
	return wire_data;
}

/*
 * The vertices come from the vertex buffer the mesh shares with its group;
 * the indices go through the dynamic index buffer of the render pipeline.
 */
GENRESULT VMeshWireArch::draw(void)
{
	VMeshData* mesh = VMeshData::find(wire_data->mesh_crc);
	if (mesh == NULL)
	{
		return GR_DATA_NOT_FOUND;
	}

	if (mesh->group == NULL || FAILED(mesh->group->select_vertex_buffer()))
	{
		return GR_GENERIC;
	}

	const U32 base_vertex = mesh->vertex_buffer.base_vertex;
	U32 start_index = 0;

	g_rpindexbuffer->copy_indices(IRP_INVALID_IB_HANDLE, &start_index, wire_data->get_indices(), wire_data->num_indices);
	g_rpindexbuffer->select_ib(IRP_INVALID_IB_HANDLE, base_vertex + wire_data->start_vertex, 0, 0);

	return static_cast<GENRESULT>(g_rpdraw->draw_indexed_primitive(D3DPT_LINELIST, 0, wire_data->vertex_range, start_index, wire_data->num_indices));
}

const VMeshDataHeader* VMeshWireArch::get_mesh_data(void)
{
	VMeshData* mesh = VMeshData::find(wire_data->mesh_crc);
	if (mesh == NULL)
	{
		return NULL;
	}

	return mesh->header;
}

//--------------------------------------------------------------------------//
// VMeshWire
//--------------------------------------------------------------------------//

GENRESULT VMeshWire::init(AGGDESC* info)
{
	unused(info);

	return GR_OK;
}

GENRESULT VMeshWire::Initialize(void)
{
	return GR_OK;
}

BOOL32 VMeshWire::create_archetype(ARCHETYPE_INDEX arch_index, IFileSystem* filesys)
{
	BOOL32 result = filesys->SetCurrentDirectory(VMESHWIRE_DIRECTORY);
	if (!result)
	{
		return FALSE;
	}

	VWireData* wire_data = static_cast<VWireData*>(VMeshReadFile(filesys, VWIREDATA_FILE, NULL));
	if (wire_data == NULL)
	{
		// As in the shipped DLL the file system is left in the "VMeshWire"
		// directory on this path.
		GENERAL_ERROR("couldnt load vmeshwire persistant wire_data; bad version?");
		return FALSE;
	}

	DAComponent<VMeshWireArch>* wire = new DAComponent<VMeshWireArch>;
	wire->wire_data = wire_data;

	if (result >= 0)
	{
		archetypes[arch_index] = wire;
	}

	wire->Release();

	filesys->SetCurrentDirectory("..");

	return result;
}

void VMeshWire::duplicate_archetype(ARCHETYPE_INDEX new_arch_index, ARCHETYPE_INDEX old_arch_index)
{
	ARCHETYPE_MAP::iterator old_arch = archetypes.find(old_arch_index);
	if (old_arch != archetypes.end())
	{
		archetypes[new_arch_index] = old_arch->second;
	}
}

void VMeshWire::destroy_archetype(ARCHETYPE_INDEX arch_index)
{
	archetypes.erase(arch_index);
}

GENRESULT VMeshWire::query_archetype_interface(ARCHETYPE_INDEX arch_index, const char* iid, IDAComponent** out_iif)
{
	if (strcmp(iid, IID_IVMeshWire) != 0)
	{
		return GR_GENERIC;
	}

	ARCHETYPE_MAP::iterator arch = archetypes.find(arch_index);
	if (arch == archetypes.end())
	{
		return GR_GENERIC;
	}

	arch->second->AddRef();
	*out_iif = arch->second;

	return GR_OK;
}

BOOL32 VMeshWire::create_instance(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index)
{
	unused(inst_index);
	unused(arch_index);

	return FALSE;
}

void VMeshWire::destroy_instance(INSTANCE_INDEX inst_index)
{
	unused(inst_index);
}

void VMeshWire::update_instance(INSTANCE_INDEX inst_index, SINGLE dt)
{
	unused(inst_index);
	unused(dt);
}

GENRESULT VMeshWire::query_instance_interface(INSTANCE_INDEX inst_index, const char* iid, IDAComponent** out_iif)
{
	// get_instance_archetype holds the archetype for the caller.
	ARCHETYPE_INDEX arch_index = g_engine->get_instance_archetype(inst_index);
	if (arch_index == INVALID_ARCHETYPE_INDEX)
	{
		return GR_GENERIC;
	}

	g_engine->release_archetype(arch_index);

	return query_archetype_interface(arch_index, iid, out_iif);
}

void VMeshWire::update(SINGLE dt)
{
	unused(dt);
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

static IComponentFactory* g_vmeshWireFactory = nullptr;

void RegisterVMeshWire(void)
{
	g_vmeshWireFactory = RegisterComponentFactory<DAComponentAggregate<VMeshWire>, SYSCONSUMERDESC>(DACOM_LIBRARY_NAME, CLSID_VMeshWire, DACOM_NORMAL_PRIORITY);
}

void ShutdownVMeshWire(void)
{
	if (g_vmeshWireFactory != nullptr)
	{
		UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_vmeshWireFactory, CLSID_VMeshWire);
		g_vmeshWireFactory = nullptr;
	}
}
