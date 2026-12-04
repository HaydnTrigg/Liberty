#pragma once

#ifndef WIREMATERIALBASE_H
#define WIREMATERIALBASE_H

#include "../FLMaterials.h"

/*
 * WireMaterialBase.h
 *
 * What WireMaterial and WireMaterial2 share: the one option, "Dc" ("Color",
 * RGBA), and the sharp edges of a mesh. Each render draws the edges of one
 * face group of the instance's mesh (IMesh), the next one at every call, from
 * the first again after the last (and after the colour is set): an edge whose
 * angle is above 0.1 is drawn, the first one at or below it ends the list
 * (the mesh keeps the sharpest first).
 */

struct IMesh;
class Vector;

// The sharp edges of a face group, locked for reading.
struct WireEdges
{
	const float*	angles;				// per edge, through angle_indices
	const U16*		angle_indices;
	const Vector*	points;				// two per edge, through point_indices
	const U16*		point_indices;
	U32				num_point_indices;	// twice the edges
};

// The angle an edge has to be sharper than to be drawn.
#define WIRE_EDGE_MIN_ANGLE		0.1

struct WireMaterialBase : public IMaterialImpl
{
	// *** IMaterial methods ***

	DEFMETHOD(get_flags)(U32* out_flags) override;

	// *** IMaterialImpl methods ***

	GENRESULT init(AGGDESC* desc) override;
	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	// A colour component (0 - 1) as a byte.
	static U32 color_byte(float value)
	{
		return static_cast<U8>(value * 255.0);
	}

	// The colour option was set: its D3DCOLOR is made and the next render
	// starts at the first face group.
	void set_color(const MATERIAL_OPTION_VALUE* value);

	// Locks the next face group of the mesh and its edges. False when no face
	// group can be locked or it has no edges (then nothing stays locked).
	bool lock_edges(IMesh* mesh, WireEdges* edges);
	void unlock_edges(IMesh* mesh);

	float	color[4] = {};		// the "Dc" option
	U32		color32 = 0;		// the same as a D3DCOLOR
	U32		facegroup = 0;		// the face group render draws next
};

#endif // WIREMATERIALBASE_H
