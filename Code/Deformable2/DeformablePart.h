#pragma once

#ifndef DEFORMABLEPART_H
#define DEFORMABLEPART_H

#include "Skeleton.h"
#include "DeformableMesh.h"

/*
 * DeformablePart.h
 *
 * A part of a deformable (the body, the head, a hand): one skeleton instance
 * and the levels of detail of its mesh. The part owns the vertex and the
 * index buffer the level in use is drawn from.
 */

struct ICamera;
struct IMaterial;

struct DeformablePart
{
	RefPtr<SkeletonInstance>	skeleton;
	DeformableMesh*				mesh;			// the level of detail in use, NULL: the part is not drawn
	RefPtr<DeformableMesh>*		meshes;
	int							num_meshes;
	int							mesh_index;

	DeformableVertexBuffer		vertices;
	DeformableIndexBuffer		indices;

	bool						mesh_changed;	// the buffers hold another mesh
	bool						pose_changed;	// the vertices have to be skinned again

	DeformablePart(void);
	~DeformablePart(void);

	// Takes a reference on the skeleton and takes over those of the meshes.
	bool create(SkeletonInstance* _skeleton, DeformableMesh** _meshes, int _num_meshes);

	// The sphere of the most detailed mesh, moved to where the root bone is.
	bool get_bounding_sphere(float* radius, Vector* center) const;

	// Selects the level of detail. Returns true when that changes the mesh.
	bool set_mesh(int index);

	bool deform(float dt);
	bool render(ICamera* camera, IMaterial* material);
};

#endif // DEFORMABLEPART_H
