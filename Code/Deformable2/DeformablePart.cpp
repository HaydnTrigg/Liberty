#include "DeformablePart.h"

/*
 * DeformablePart.cpp
 *
 * deformable2.dll - a part of a deformable.
 */

DeformablePart::DeformablePart(void) :
	mesh(NULL),
	meshes(NULL),
	num_meshes(0),
	mesh_index(0),
	mesh_changed(true),
	pose_changed(false)
{
}

DeformablePart::~DeformablePart(void)
{
	vertices.destroy(VB);
	indices.destroy(IB);

	delete [] meshes;
}

bool DeformablePart::create(SkeletonInstance* _skeleton, DeformableMesh** _meshes, int _num_meshes)
{
	skeleton = _skeleton;

	num_meshes = _num_meshes;
	meshes = new RefPtr<DeformableMesh>[_num_meshes];

	// The buffers have to hold the largest of the meshes.
	int max_vertices = 0;
	int max_indices = 0;

	for (int i = 0; i < num_meshes; i++)
	{
		meshes[i].ptr = _meshes[i];

		int count = meshes[i]->get_num_vertices();
		if (count > max_vertices)
		{
			max_vertices = count;
		}

		count = meshes[i]->get_num_indices();
		if (count > max_indices)
		{
			max_indices = count;
		}
	}

	if (max_vertices > 0)
	{
		vertices.num_vertices = max_vertices;
	}

	if (max_indices > 0)
	{
		indices.num_indices = max_indices;
	}

	return true;
}

bool DeformablePart::get_bounding_sphere(float* radius, Vector* center) const
{
	// (The shipped code asks the first mesh of a part that has none.)
	if (num_meshes <= 0)
	{
		return false;
	}

	bool result = meshes[0]->get_bounding_sphere(radius, center);
	if (result)
	{
		*center = skeleton->bones[0].transform * *center;
	}
	return result;
}

bool DeformablePart::set_mesh(int index)
{
	DeformableMesh* old_mesh = mesh;

	if (index >= 0 && index < num_meshes)
	{
		mesh = meshes[index];
		mesh_changed = (mesh_changed || old_mesh != mesh);
	}
	else
	{
		mesh = NULL;
	}

	mesh_index = index;

	return old_mesh != mesh;
}

bool DeformablePart::deform(float dt)
{
	pose_changed = true;
	return true;
}

/*
 * Draws the mesh in use, after bringing the buffers up to date: the vertices
 * are written again when the pose changed, when the buffers hold another mesh
 * and when the render pipeline has lost the buffer.
 */
bool DeformablePart::render(ICamera* camera, IMaterial* material)
{
	if (mesh)
	{
		bool selected = SUCCEEDED(VB->select_vb(vertices.handle));
		bool all = mesh_changed || !selected;
		if (pose_changed || all)
		{
			if (!mesh->fill_vertices(skeleton, &vertices, all))
			{
				return false;
			}

			if (FAILED(VB->select_vb(vertices.handle)))
			{
				return false;
			}
		}

		selected = SUCCEEDED(IB->select_ib(indices.handle, vertices.base_vertex, 0, 0));
		if (mesh_changed || !selected)
		{
			if (!mesh->fill_indices(&indices))
			{
				return false;
			}

			if (FAILED(IB->select_ib(indices.handle, vertices.base_vertex, 0, 0)))
			{
				return false;
			}
		}

		mesh->render(camera, this);

		mesh_changed = false;
		pose_changed = false;
	}

	return true;
}
