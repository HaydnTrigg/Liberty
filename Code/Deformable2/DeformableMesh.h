#pragma once

#ifndef DEFORMABLEMESH_H
#define DEFORMABLEMESH_H

#include <string>

#include "Deformable2.h"
#include "IDeformable.h"	// DeformableStatistics

/*
 * DeformableMesh.h
 *
 * A mesh of a deformable part (one level of detail), shared between all the
 * parts that were created from the same file. Two kinds exist: the skinned
 * mesh of a .dfm (DeformablePartArchetype) and a rigid one that rendcomp's
 * VMesh draws (RigidMesh).
 */

struct ICamera;
struct SkeletonInstance;
struct DeformablePart;

//--------------------------------------------------------------------------//
// The buffers of a part
//--------------------------------------------------------------------------//

// The vertex buffer a part skins its mesh into.
struct DeformableVertexBuffer : public MaterialContextVB
{
	U32	num_vertices;	// the size the buffer is created with: enough for every mesh of the part

	DeformableVertexBuffer(void)
	{
		handle = 0;
		unknown4 = 0;
		base_vertex = 0;
		num_vertices = 0;
	}

	void destroy(IRPVertexBuffer* vb)
	{
		vb->destroy_vb(handle);
		num_vertices = 0;
	}

	// Makes sure that the buffer exists.
	bool validate(IRPVertexBuffer* vb, U32 format)
	{
		unknown4 = format;		// the vertex format of the buffer
		base_vertex = 0;

		bool result = vb->is_vb_valid(handle) != 0;
		if (!result)
		{
			vb->destroy_vb(handle);
			result = SUCCEEDED(vb->create_vb(format, num_vertices, &handle, 0));
		}
		return result;
	}

	bool lock(IRPVertexBuffer* vb, U32 format, U32 count, void*& data)
	{
		bool result = validate(vb, format);
		if (result)
		{
			base_vertex = 0;
			result = SUCCEEDED(vb->lock_vb(handle, &base_vertex, data, count));
		}
		return result;
	}

	void unlock(IRPVertexBuffer* vb)
	{
		vb->unlock_vb(handle);
	}
};

// ... and the index buffer of the mesh in use.
struct DeformableIndexBuffer : public MaterialContextIB
{
	U32	num_indices;	// the size the buffer is created with

	DeformableIndexBuffer(void)
	{
		num_indices = 0;
		handle = 0;
		base_index = 0;
	}

	void destroy(IRPIndexBuffer* ib)
	{
		num_indices = 0;
		ib->destroy_index_buffer(&handle);
	}

	// Makes sure that the buffer exists.
	bool validate(IRPIndexBuffer* ib)
	{
		bool result = ib->is_ib_valid(handle) != 0;
		if (!result)
		{
			ib->destroy_index_buffer(&handle);
			result = SUCCEEDED(ib->create_index_buffer(num_indices, &handle, 0));
		}
		return result;
	}

	bool lock(IRPIndexBuffer* ib, U32 count, void*& data)
	{
		bool result = validate(ib);
		if (result)
		{
			base_index = 0;
			result = SUCCEEDED(ib->lock_ib(handle, &base_index, data, count));
		}
		return result;
	}
};

//--------------------------------------------------------------------------//
// DeformableMesh
//--------------------------------------------------------------------------//

struct DeformableMesh
{
	S32			ref_cnt;
	U32			id;		// CRC of the name; the key in the cache
	std::string	name;

	DeformableMesh(const char* _name) : ref_cnt(1), name(_name)
	{
		id = DACOM_CRC::GetCRC32(_name);
	}

	virtual ~DeformableMesh(void)
	{
	}

	virtual U32 get_num_indices(void) const
	{
		return 0;
	}

	virtual U32 get_num_vertices(void) const
	{
		return 0;
	}

	virtual bool fill_indices(DeformableIndexBuffer* ib)
	{
		return false;
	}

	// 'all': every vertex has to be written, not just what the bones that
	// moved have changed.
	virtual bool fill_vertices(SkeletonInstance* skeleton, DeformableVertexBuffer* vb, bool all)
	{
		return false;
	}

	// In the space of the root bone. Returns false when the mesh has none.
	virtual bool get_bounding_sphere(float* radius, Vector* center)
	{
		return false;
	}

	// Adds what the mesh has to tell to the statistics of its deformable.
	virtual void add_statistics(DeformableStatistics* stats) const
	{
	}

	virtual bool render(ICamera* camera, DeformablePart* part) = 0;

	S32 add_ref(void);
	S32 release(void);		// the last reference takes the mesh out of the cache

	// Returns the mesh 'name' in 'file', loading it when no part uses it yet.
	// 'dynamic': the mesh follows the bones (otherwise it stays in the pose it
	// was loaded in). NULL when there is no mesh that can be drawn.
	static DeformableMesh* create(SkeletonInstance* skeleton, IFileSystem* file, const char* name, bool dynamic);
};

#endif // DEFORMABLEMESH_H
