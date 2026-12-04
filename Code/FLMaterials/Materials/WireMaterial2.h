#pragma once

#ifndef WIREMATERIAL2_H
#define WIREMATERIAL2_H

#include "WireMaterialBase.h"

/*
 * WireMaterial2.h
 *
 * The DACOM "WireMaterial2" component: the override material of the thick
 * wire frames (IFLAppearance::get_material APPEARANCE_WIRE2). The sharp edges
 * of a model part's mesh, each drawn as two thin quads (four triangles), one
 * on either side of the edge (shifted by WIRE2_EDGE_WIDTH in x and y), the
 * edge's side in the colour and the far side in color16: the colour's
 * channels shifted down by 3 bits (an eighth of it) with an alpha of 0. Drawn
 * with the render state as it is.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL in WireMaterial2.cpp.
 */

#define CLSID_WireMaterial2 "WireMaterial2"

// How far the far side of an edge's quads lies from the edge.
#define WIRE2_EDGE_WIDTH	0.005f

struct WireMaterial2 : public WireMaterialBase
{
	BEGIN_DACOM_MAP_INBOUND(WireMaterial2)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	GENRESULT init(AGGDESC* desc) override;
	DEFMETHOD(set_states)(void) override;
	BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value) override;

protected:

	U32 color16 = 0;	// the colour's 5 high bits per channel, as the low bits of a D3DCOLOR's channels
};

#endif // WIREMATERIAL2_H
