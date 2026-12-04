#pragma once

#ifndef VMESHBUFFERGROUP_H
#define VMESHBUFFERGROUP_H

#include <vector>

#include "RendComp.h"

/*
 * VMeshBufferGroup.h
 *
 * The vertex buffer and the index buffer a run of meshes of one vertex format
 * share. The buffers are created and filled when a mesh of the group is drawn
 * and the render pipeline does not have them (any more).
 *
 * A group belongs to its meshes: taking the last mesh out destroys it. A group
 * that never got a mesh has to be destroyed by whoever created it
 * (free_buffers, then delete).
 *
 * Ported from the shipped rendcomp.dll.
 */

struct VMeshData;

struct VMeshBufferGroup
{
	VMeshBufferGroup(void);

	// Appends the mesh, taking it out of the group it is in. The first mesh
	// sets the vertex format of the group; a mesh of another format is refused
	// (false). Adding a mesh that is in the group already does nothing.
	bool add(VMeshData* mesh);

	// Takes the mesh out and returns the number of meshes left, -1 when the
	// mesh was not in the group. When none is left the buffers are freed and
	// the group deletes itself.
	S32 remove(VMeshData* mesh);

	bool is_empty(void) const;

	// Destroys both buffers and forgets the vertex format.
	void free_buffers(void);

	void destroy_vertex_buffer(void);
	void destroy_index_buffer(void);

	// Select the buffers into the render pipeline, creating and filling them
	// first when needed (which also tells each mesh where its data starts).
	// base_vertex is the vertex index 0 stands for.
	GENRESULT select_vertex_buffer(void);
	GENRESULT select_index_buffer(U32 base_vertex);

protected:

	U32						num_vertices;	// of all meshes
	U32						num_indices;
	U32						vertex_format;	// 0 until the first mesh is added
	IRP_VERTEXBUFFERHANDLE	vertex_buffer;	// 0 until created
	IRP_INDEXBUFFERHANDLE	index_buffer;
	std::vector<VMeshData*>	meshes;			// in the order they are in the buffers
};

#endif // VMESHBUFFERGROUP_H
