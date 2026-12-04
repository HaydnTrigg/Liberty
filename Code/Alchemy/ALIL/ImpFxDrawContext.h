#pragma once

#ifndef IMPFXDRAWCONTEXT_H
#define IMPFXDRAWCONTEXT_H

#include "AlchemyInternal.h"

/*
 * ImpFxDrawContext.h
 *
 * ALDrawContext: one batch of geometry in the dynamic vertex and index
 * buffers. Begin locks the buffers for the number of vertices and indices the
 * appearance will write, End unlocks them and returns the number of indices
 * written, Draw submits the primitives. (ImpFxDrawContext.cpp)
 */

// A vertex of the dynamic vertex buffer: position, diffuse colour, one
// texture coordinate.
struct FxVertex
{
	void set(float vx, float vy, float vz, U32 vcolor, float vu, float vv)
	{
		x = vx;
		y = vy;
		z = vz;
		color = vcolor;
		u = vu;
		v = vv;
	}

	float x, y, z;
	U32 color;
	float u, v;
};

class ALDrawContext
{
public:
	ALDrawContext();

	// Locks room for the vertices and indices ("Max Vertices exceeded" /
	// "Max Indices exceeded" beyond the dynamic buffer's size).
	bool Begin(U32 primitiveType, int maxVertices, int maxIndices);
	// Unlocks; the number of indices written (0 when more were written than
	// locked).
	int End();
	GENRESULT Draw();

	// The index of the new vertex (the vertex limit when the batch is full;
	// the count then goes past the limit for End to report).
	U16 add_vertex(float x, float y, float z, U32 color, float u, float v)
	{
		if (vertexCount < vertexLimit)
		{
			vertices->set(x, y, z, color, u, v);
			vertices++;
			return vertexCount++;
		}
		vertexCount = static_cast<U16>(vertexLimit + 1);
		return static_cast<U16>(vertexLimit);
	}

	void add_triangle(U16 a, U16 b, U16 c)
	{
		if (indexCount + 3 <= indexLimit)
		{
			indices[0] = a;
			indices[1] = b;
			indices[2] = c;
			indices += 3;
			indexCount += 3;
			triangleCount++;
		}
	}

	// Two triangles: a b c and c b d.
	void add_quad(U16 a, U16 b, U16 c, U16 d)
	{
		if (indexCount + 6 <= indexLimit)
		{
			indices[0] = a;
			indices[1] = b;
			indices[2] = c;
			indices[3] = c;
			indices[4] = b;
			indices[5] = d;
			indices += 6;
			indexCount += 6;
			triangleCount += 2;
		}
	}

	U32 primitiveType = 0;		// D3DPRIMITIVETYPE
	U16 vertexCount = 0;		// written by the appearance
	U16 indexCount = 0;
	bool locked = false;		// between Begin and End
	U16 triangleCount = 0;		// triangles written (cleared by the appearance)
	FxVertex* vertices = nullptr;	// the locked vertex memory
	U16* indices = nullptr;		// the locked index memory
	int vertexLimit = 0;		// what Begin locked
	int indexLimit = 0;
	U32 vertexBase = 0;			// the lock's first vertex
	U32 indexBase = 0;			// the lock's first index
};

#endif // IMPFXDRAWCONTEXT_H
