#include "RendComp.h"

#include <algorithm>

#include "VMeshBufferGroup.h"
#include "VMeshData.h"

/*
 * VMeshBufferGroup.cpp
 *
 * rendcomp.dll - the vertex / index buffers shared by the meshes of a VMesh
 * library.
 *
 * Ported from the shipped rendcomp.dll, 0x6C2D330 - 0x6C2D710. The original
 * chained the meshes of a group through links in the meshes themselves; here
 * the group keeps them in a vector, in the same order.
 */

//--------------------------------------------------------------------------//
// VMeshBufferGroup
//--------------------------------------------------------------------------//

VMeshBufferGroup::VMeshBufferGroup(void) :
	num_vertices(0),
	num_indices(0),
	vertex_format(0),
	vertex_buffer(0),
	index_buffer(0)
{
}

bool VMeshBufferGroup::add(VMeshData* mesh)
{
	if (mesh->group == this)
	{
		return true;
	}

	const VMeshDataHeader* header = mesh->header;

	if (vertex_format == 0)
	{
		vertex_format = header->vertex_format;
	}
	if (vertex_format != header->vertex_format)
	{
		return false;
	}

	num_vertices += header->num_vertices;
	num_indices += header->num_indices;

	if (mesh->group != NULL)
	{
		mesh->group->remove(mesh);
	}

	mesh->group = this;
	meshes.push_back(mesh);

	return true;
}

/*
 * As in the shipped DLL, buffers that exist already are left as they are; the
 * meshes that stay keep their place in them.
 */
S32 VMeshBufferGroup::remove(VMeshData* mesh)
{
	if (mesh->group != this)
	{
		return -1;
	}

	const VMeshDataHeader* header = mesh->header;

	num_vertices -= header->num_vertices;
	num_indices -= header->num_indices;

	std::vector<VMeshData*>::iterator it = std::find(meshes.begin(), meshes.end(), mesh);
	if (it == meshes.end())
	{
		return -1;
	}

	mesh->group = NULL;
	meshes.erase(it);

	S32 num_left = static_cast<S32>(meshes.size());
	if (num_left == 0)
	{
		free_buffers();
		delete this;
	}

	return num_left;
}

bool VMeshBufferGroup::is_empty(void) const
{
	return meshes.empty();
}

void VMeshBufferGroup::free_buffers(void)
{
	vertex_format = 0;

	destroy_vertex_buffer();
	destroy_index_buffer();
}

void VMeshBufferGroup::destroy_vertex_buffer(void)
{
	g_rpvertexbuffer->destroy_vb(vertex_buffer);
}

void VMeshBufferGroup::destroy_index_buffer(void)
{
	g_rpindexbuffer->destroy_index_buffer(&index_buffer);
}

GENRESULT VMeshBufferGroup::select_vertex_buffer(void)
{
	GENRESULT result = g_rpvertexbuffer->select_vb(vertex_buffer);
	if (SUCCEEDED(result))
	{
		return result;
	}

	// The pipeline does not know the buffer (any more): build it.
	g_rpvertexbuffer->destroy_vb(vertex_buffer);

	result = g_rpvertexbuffer->create_vb(vertex_format, num_vertices, &vertex_buffer, 0);
	if (FAILED(result))
	{
		return result;
	}

	U32 lock_start = 0;
	void* lock_data = NULL;

	if (SUCCEEDED(g_rpvertexbuffer->lock_vb(vertex_buffer, &lock_start, lock_data, num_vertices)))
	{
		U32 offset = 0;

		for (VMeshData* mesh : meshes)
		{
			VertexBufferDesc desc;
			mesh->get_vertex_buffer_desc(0, mesh->header->num_vertices, &desc);

			U32 base_vertex = offset;
			if (FAILED(g_rpvertexbuffer->copy_vertices(vertex_buffer, &base_vertex, &desc, 0, desc.num_vertices)))
			{
				break;
			}

			mesh->vertex_buffer.handle = vertex_buffer;
			mesh->vertex_buffer.unknown4 = vertex_format;
			mesh->vertex_buffer.base_vertex = base_vertex;

			offset += mesh->header->num_vertices;
		}

		g_rpvertexbuffer->unlock_vb(vertex_buffer);
	}

	return g_rpvertexbuffer->select_vb(vertex_buffer);
}

GENRESULT VMeshBufferGroup::select_index_buffer(U32 base_vertex)
{
	GENRESULT result = g_rpindexbuffer->select_ib(index_buffer, base_vertex, 0, 0);
	if (SUCCEEDED(result))
	{
		return result;
	}

	// The pipeline does not know the buffer (any more): build it.
	g_rpindexbuffer->destroy_index_buffer(&index_buffer);

	result = g_rpindexbuffer->create_index_buffer(num_indices, &index_buffer, 0);
	if (FAILED(result))
	{
		return result;
	}

	U32 lock_start = 0;
	void* lock_data = NULL;

	if (SUCCEEDED(g_rpindexbuffer->lock_ib(index_buffer, &lock_start, lock_data, num_indices)))
	{
		U16* dst = static_cast<U16*>(lock_data);
		U32 base_index = 0;

		for (VMeshData* mesh : meshes)
		{
			const VMeshDataHeader* header = mesh->header;
			const U16* src = mesh->get_indices();

			if (header->flags & VMD_F_GROUP_INDICES)
			{
				// Make the indices of each group count from the first vertex
				// of the part instead of the first vertex of the group.
				const VMeshGroup* groups = mesh->get_groups();

				for (U32 group_num = 0; group_num < header->num_groups; ++group_num)
				{
					const VMeshGroup& group = groups[group_num];

					for (U32 i = 0; i < group.num_indices; ++i)
					{
						*dst++ = static_cast<U16>(*src++ + group.start_vertex);
					}
				}
			}
			else
			{
				memcpy(dst, src, header->num_indices * sizeof(U16));
				dst += header->num_indices;
			}

			mesh->index_buffer.handle = index_buffer;
			mesh->index_buffer.base_index = base_index;

			base_index += header->num_indices;
		}

		g_rpindexbuffer->unlock_ib(index_buffer);
	}

	return g_rpindexbuffer->select_ib(index_buffer, base_vertex, 0, 0);
}
