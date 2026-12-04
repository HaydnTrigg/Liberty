#include "RendComp.h"

#include <map>

#include "VMeshData.h"
#include "VMeshBufferGroup.h"

/*
 * VMeshData.cpp
 *
 * rendcomp.dll - the meshes of the VMesh library.
 *
 * Ported from the shipped rendcomp.dll, 0x6C2DD20 - 0x6C2ECF0 (dalibs
 * Src/RendComp/VMesh/VMeshData.cpp). The registry of the loaded meshes was a
 * VC6 map keyed by name CRC and still is one.
 */

#define VMESHDATA_FILE			"VMeshData"

// The memory log entry of the mesh files and the third LogEvent argument the
// shipped DLL logs it with.
#define VMESHDATA_LOG_NAME		"Memory_VMeshData"
#define VMESHDATA_LOG_ARG		0x610

//--------------------------------------------------------------------------//
// Vertex elements
//--------------------------------------------------------------------------//

namespace
{
	struct VertexElement
	{
		IM_ELEMENT	element;
		U32			vertex_format_mask;		// the vertex format bits that stand for the element
		U32			size;					// in bytes
	};

	// In the order the elements are taken to follow each other in a vertex.
	// The diffuse color comes last although Direct3D stores it in front of
	// the texture coordinates, so the offsets worked out for a format that
	// has both do not fit its vertices. Kept as shipped.
	const VertexElement vertex_elements[] =
	{
		{ IM_E_POINTS,			D3DFVF_POSITION_MASK,	12 },
		{ VMESH_E_UNKNOWN800,	D3DFVF_XYZB4,			48 },
		{ IM_E_NORMALS,			D3DFVF_NORMAL,			12 },
		{ IM_E_UV0S,			D3DFVF_TEX1,			8 },
		{ IM_E_UV1S,			D3DFVF_TEX2,			8 },
		{ IM_E_COLOR0S,			D3DFVF_DIFFUSE,			4 },
	};
}

bool VMeshHasElement(U32 vertex_format, IM_ELEMENT element)
{
	for (const VertexElement& entry : vertex_elements)
	{
		if (entry.element != element)
		{
			continue;
		}

		if (entry.vertex_format_mask & D3DFVF_TEXCOUNT_MASK)
		{
			// A texture coordinate set. The number of sets needed is taken
			// from the element bit itself, which works out for the two sets
			// there are: any for IM_E_UV0S, two for IM_E_UV1S.
			U32 num_texcoords = (vertex_format & D3DFVF_TEXCOUNT_MASK) >> D3DFVF_TEXCOUNT_SHIFT;
			return num_texcoords != 0 && num_texcoords >= element - 2;
		}

		return (entry.vertex_format_mask & vertex_format) != 0;
	}

	return false;
}

/*
 * The sum of the sizes of the elements the format has in front of this one.
 */
U32 VMeshElementOffset(U32 vertex_format, IM_ELEMENT element)
{
	U32 offset = 0;

	if (VMeshHasElement(vertex_format, element))
	{
		for (const VertexElement& entry : vertex_elements)
		{
			if (entry.element == element)
			{
				break;
			}
			if (VMeshHasElement(vertex_format, entry.element))
			{
				offset += entry.size;
			}
		}
	}

	return offset;
}

U32 VMeshElementSize(IM_ELEMENT element)
{
	for (const VertexElement& entry : vertex_elements)
	{
		if (entry.element == element)
		{
			return entry.size;
		}
	}

	return 0;
}

U32 VMeshVertexSize(U32 vertex_format)
{
	U32 size = 0;

	if ((vertex_format & D3DFVF_XYZB4) == D3DFVF_XYZB4)
	{
		size = 28;
	}
	else if ((vertex_format & D3DFVF_XYZRHW) == D3DFVF_XYZRHW)
	{
		size = 16;
	}
	else if ((vertex_format & D3DFVF_XYZ) == D3DFVF_XYZ)
	{
		size = 12;
	}

	if (vertex_format & D3DFVF_NORMAL)
	{
		size += 12;
	}
	if (vertex_format & D3DFVF_DIFFUSE)
	{
		size += 4;
	}
	if (vertex_format & D3DFVF_SPECULAR)
	{
		size += 4;
	}

	U32 num_texcoords = (vertex_format & D3DFVF_TEXCOUNT_MASK) >> D3DFVF_TEXCOUNT_SHIFT;
	for (U32 i = 0; i < num_texcoords; ++i)
	{
		// The shift count wraps at 32 as it does on x86; only formats with
		// more texture coordinate sets than Direct3D has get that far.
		switch ((vertex_format >> ((16 + i * 2) & 31)) & 3)
		{
		case D3DFVF_TEXTUREFORMAT2:
			size += 8;
			break;
		case D3DFVF_TEXTUREFORMAT3:
			size += 12;
			break;
		case D3DFVF_TEXTUREFORMAT4:
			size += 16;
			break;
		case D3DFVF_TEXTUREFORMAT1:
			size += 4;
			break;
		}
	}

	return size;
}

//--------------------------------------------------------------------------//
// File reading
//--------------------------------------------------------------------------//

void* VMeshReadFile(IFileSystem* filesys, const char* name, U32* out_size)
{
	DAFILEDESC desc(name);

	HANDLE file = filesys->OpenChild(&desc);
	if (file == INVALID_HANDLE_VALUE)
	{
		return NULL;
	}

	DWORD size = filesys->GetFileSize(file, NULL);
	void* data = ::operator new(size);

	DWORD bytes_read;
	if (filesys->ReadFile(file, data, size, &bytes_read, NULL))
	{
		if (out_size != NULL)
		{
			*out_size = size;
		}
	}
	else
	{
		::operator delete(data);
		data = NULL;
	}

	filesys->CloseHandle(file);

	return data;
}

//--------------------------------------------------------------------------//
// VMeshData
//--------------------------------------------------------------------------//

// The loaded meshes by name CRC. A mesh is in here from its construction to
// its destruction; the map does not hold a reference.
static std::map<U32, VMeshData*> g_meshes;

VMeshData* VMeshData::load(IFileSystem* filesys, const char* name)
{
	VMeshData* mesh = find(DACOM_CRC::GetCRC32(name));
	if (mesh != NULL)
	{
		mesh->add_ref();
		return mesh;
	}

	U32 size = 0;
	VMeshDataHeader* header = static_cast<VMeshDataHeader*>(VMeshReadFile(filesys, VMESHDATA_FILE, &size));
	if (header == NULL)
	{
		GENERAL_ERROR("couldnt load vmesh persistant data; bad version?");
		return NULL;
	}

	mesh = new VMeshData(name, size, header);

	if (!(header->flags & VMD_F_GROUP_INDICES))
	{
		GENERAL_WARNING(TEMPSTR("mesh in old format: %s", name));
		delete mesh;
		return NULL;
	}

	mesh->materials = new IMaterial*[header->num_groups]();

	return mesh;
}

VMeshData* VMeshData::find(U32 name_crc)
{
	std::map<U32, VMeshData*>::iterator it = g_meshes.find(name_crc);
	if (it == g_meshes.end())
	{
		return NULL;
	}

	return it->second;
}

/*
 * Takes over the file block. A mesh of the same name that is registered
 * already (load never lets that happen) loses its place in the registry.
 */
VMeshData::VMeshData(const char* _name, U32 size, VMeshDataHeader* _header) :
	name_crc(0),
	name(NULL),
	materials(NULL),
	group(NULL),
	ref_count(1),
	size_kb(static_cast<SINGLE>(static_cast<S32>(size) * 0.0009765625)),
	header(_header)
{
	vertex_buffer.handle = 0;
	vertex_buffer.unknown4 = 0;
	vertex_buffer.base_vertex = 0;
	index_buffer.handle = 0;
	index_buffer.base_index = 0;

	name = _strdup(_name);
	name_crc = DACOM_CRC::GetCRC32(name);

	g_meshes[name_crc] = this;

	LogStream::LogEvent(VMESHDATA_LOG_NAME, size_kb, VMESHDATA_LOG_ARG);
}

/*
 * The materials are not released here: each part releases the ones of its
 * own groups when it goes away.
 */
VMeshData::~VMeshData(void)
{
	g_meshes.erase(name_crc);

	if (group != NULL)
	{
		group->remove(this);
	}

	if (name != NULL)
	{
		::free(name);
	}
	::operator delete(header);
	delete[] materials;

	LogStream::LogEvent(VMESHDATA_LOG_NAME, -size_kb, VMESHDATA_LOG_ARG);
}

S32 VMeshData::add_ref(void)
{
	return ++ref_count;
}

S32 VMeshData::release(void)
{
	S32 count = --ref_count;
	if (count <= 0)
	{
		delete this;
	}

	return count;
}

const VMeshGroup* VMeshData::get_groups(void) const
{
	return reinterpret_cast<const VMeshGroup*>(header + 1);
}

const U16* VMeshData::get_indices(void) const
{
	return reinterpret_cast<const U16*>(get_groups() + header->num_groups);
}

const U8* VMeshData::get_vertices(void) const
{
	return reinterpret_cast<const U8*>(get_indices() + header->num_indices);
}

bool VMeshData::get_element_desc(IM_ELEMENT element, U32 start_vertex, U32 num_vertices, VertexBufferItemDesc* out_item) const
{
	const U32 vertex_format = header->vertex_format;

	if (!VMeshHasElement(vertex_format, element))
	{
		return false;
	}

	const U32 vertex_size = VMeshVertexSize(vertex_format);

	out_item->data = const_cast<U8*>(get_vertices()) + vertex_size * start_vertex + VMeshElementOffset(vertex_format, element);
	out_item->size = VMeshElementSize(element);
	out_item->stride = vertex_size;
	out_item->count = num_vertices;

	return true;
}

void VMeshData::get_vertex_buffer_desc(U32 start_vertex, U32 num_vertices, VertexBufferDesc* out_desc) const
{
	memset(out_desc, 0, sizeof(*out_desc));

	get_element_desc(IM_E_POINTS, start_vertex, num_vertices, &out_desc->Ps);
	get_element_desc(IM_E_NORMALS, start_vertex, num_vertices, &out_desc->Ns);
	get_element_desc(IM_E_UV0S, start_vertex, num_vertices, &out_desc->MCs[0]);
	get_element_desc(IM_E_UV1S, start_vertex, num_vertices, &out_desc->MCs[1]);
	get_element_desc(IM_E_COLOR0S, start_vertex, num_vertices, &out_desc->C0s);

	out_desc->flags = VBD_F_AOS;
	out_desc->vertex_format = header->vertex_format;
	out_desc->num_vertices = num_vertices;
}
