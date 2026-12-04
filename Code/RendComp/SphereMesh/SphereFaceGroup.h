#pragma once

#ifndef SPHEREFACEGROUP_H
#define SPHEREFACEGROUP_H

#include <vector>

#include "RendComp.h"

/*
 * SphereFaceGroup.h
 *
 * One side of a SphereMesh instance: the material it is drawn with and the
 * geometry of a tessellated cube face.
 *
 * A sphere is a cube blown up to a sphere, so six sides (and the atmosphere
 * shell around them) make a planet. Only the first side of an instance is
 * ever tessellated: the instance draws that one patch six times, turned onto
 * each face of the cube, and takes just the material from the other sides.
 */
struct SphereFaceGroup
{
	SphereFaceGroup();
	~SphereFaceGroup();

	SphereFaceGroup(const SphereFaceGroup&) = delete;
	SphereFaceGroup& operator=(const SphereFaceGroup&) = delete;

	// Replaces the material, taking a reference on the new one and dropping
	// the one on the old.
	void set_material(IMaterial* new_material);

	/*
	 * Tessellates one face of the cube onto the sphere of the given radius.
	 *
	 * cube_face is 0..5 for +Z, +X, -Z, -X, +Y and -Y. An even level gives a
	 * regular grid of 2^(level/2) squares a side, each cut in two; an odd level
	 * gives the grid of the level below with a vertex added in the middle of
	 * every square, which is then cut in four.
	 *
	 * The vertices go into the point, normal and first texture coordinate
	 * arrays of out_vertices from first_vertex on (the arrays must hold them);
	 * the indices count from first_vertex. max_vertices is not looked at.
	 */
	void tessellate(float radius, U32 cube_face, S32 level, U32 first_vertex, U32 max_vertices, VertexBufferDesc* out_vertices);

	IMaterial*			material;		// reference held; NULL when the side has none
	U32					start_vertex;	// first vertex of the patch in the vertex arrays
	U32					num_vertices;
	std::vector<U16>	indices;		// triangle list

private:

	// Adds the vertex at u between the two (unit) ends of a row of the patch.
	void add_vertex(const Vector& left, const Vector& right, float u, float v, float radius, VertexBufferDesc* out_vertices);
};

#endif // SPHEREFACEGROUP_H
