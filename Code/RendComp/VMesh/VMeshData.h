#pragma once

#ifndef VMESHDATA_H
#define VMESHDATA_H

#include "RendComp.h"
#include "IMesh.h"		// IM_ELEMENT
#include "IVMesh.h"

/*
 * VMeshData.h
 *
 * A mesh of a VMeshLibrary: the contents of its "VMeshData" file, the
 * materials of its groups and its place in the vertex / index buffers it
 * shares with other meshes. Meshes are reference counted and registered by
 * the CRC of their name, which is how the VMesh parts and the wireframes find
 * them.
 *
 * Ported from the shipped rendcomp.dll (dalibs Src/RendComp/VMesh/
 * VMeshData.cpp).
 */

struct VMeshBufferGroup;

//--------------------------------------------------------------------------//
// Vertex elements
//--------------------------------------------------------------------------//

// An element between the points and the normals of a vertex, 48 bytes, that
// vertex formats with bits of D3DFVF_XYZB4 are taken to have. Nothing in the
// DLL asks for it.
const IM_ELEMENT VMESH_E_UNKNOWN800 = (1<<11);

// Whether vertices of the given format have the element (one IM_E_* bit).
bool VMeshHasElement(U32 vertex_format, IM_ELEMENT element);

// Offset of the element in a vertex of the given format, 0 when the format
// does not have it.
U32 VMeshElementOffset(U32 vertex_format, IM_ELEMENT element);

// Size in bytes of the element, 0 when it is not a vertex element.
U32 VMeshElementSize(IM_ELEMENT element);

// Size in bytes of a vertex of the given format.
U32 VMeshVertexSize(U32 vertex_format);

//--------------------------------------------------------------------------//
// File reading
//--------------------------------------------------------------------------//

// Reads the whole file 'name' of the current directory of filesys into a block
// allocated with operator new. Returns NULL when the file cannot be opened or
// read. out_size may be NULL.
void* VMeshReadFile(IFileSystem* filesys, const char* name, U32* out_size);

//--------------------------------------------------------------------------//
// VMeshData
//--------------------------------------------------------------------------//

struct VMeshData
{
	// Returns the mesh called 'name', with a reference for the caller: the
	// registered one when there is one, else a new one read from the
	// "VMeshData" file in filesys. NULL when the file cannot be read or is in
	// the old format.
	static VMeshData* load(IFileSystem* filesys, const char* name);

	// Looks a mesh up by the CRC of its name. No reference is added.
	static VMeshData* find(U32 name_crc);

	S32 add_ref(void);
	S32 release(void);

	// The parts of the file after the header.
	const VMeshGroup* get_groups(void) const;
	const U16* get_indices(void) const;
	const U8* get_vertices(void) const;

	// Describes one element of num_vertices vertices from start_vertex on.
	// Returns false, leaving out_item alone, when the mesh does not have the
	// element.
	bool get_element_desc(IM_ELEMENT element, U32 start_vertex, U32 num_vertices, VertexBufferItemDesc* out_item) const;

	// Describes num_vertices vertices from start_vertex on.
	void get_vertex_buffer_desc(U32 start_vertex, U32 num_vertices, VertexBufferDesc* out_desc) const;

	U32					name_crc;
	char*				name;
	IMaterial**			materials;		// one per group, hooked up and released by the parts
	MaterialContextVB	vertex_buffer;	// where the vertices are once the group has filled its buffer
	MaterialContextIB	index_buffer;	// same for the indices
	VMeshBufferGroup*	group;			// the buffers the mesh is in, NULL for none
	S32					ref_count;
	SINGLE				size_kb;		// size of the file
	VMeshDataHeader*	header;			// the file

private:

	VMeshData(const char* name, U32 size, VMeshDataHeader* header);
	~VMeshData(void);
};

//--------------------------------------------------------------------------//
// VMeshDataPtr
//--------------------------------------------------------------------------//

// Holds a reference on a mesh (what COMPTR is to a component).
class VMeshDataPtr
{
public:

	VMeshData* ptr;

	VMeshDataPtr(void)
	{
		ptr = NULL;
	}

	VMeshDataPtr(VMeshData* mesh)
	{
		if ((ptr = mesh) != NULL)
		{
			ptr->add_ref();
		}
	}

	VMeshDataPtr(const VMeshDataPtr& other)
	{
		if ((ptr = other.ptr) != NULL)
		{
			ptr->add_ref();
		}
	}

	~VMeshDataPtr(void)
	{
		free();
	}

	void free(void)
	{
		if (ptr != NULL)
		{
			ptr->release();
			ptr = NULL;
		}
	}

	VMeshData* operator = (VMeshData* mesh)
	{
		if (ptr != mesh)
		{
			free();
			if ((ptr = mesh) != NULL)
			{
				ptr->add_ref();
			}
		}
		return ptr;
	}

	const VMeshDataPtr& operator = (const VMeshDataPtr& other)
	{
		*this = other.ptr;
		return *this;
	}

	operator VMeshData* (void) const
	{
		return ptr;
	}

	VMeshData* operator -> (void) const
	{
		return ptr;
	}
};

#endif // VMESHDATA_H
