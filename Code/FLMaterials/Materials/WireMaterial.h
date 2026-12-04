#pragma once

#ifndef WIREMATERIAL_H
#define WIREMATERIAL_H

#include "WireMaterialBase.h"

/*
 * WireMaterial.h
 *
 * The DACOM "WireMaterial" component: the override material of the wire
 * frames (IFLAppearance::get_material APPEARANCE_WIRE). A model part with a
 * wire frame of its own (VMeshWire) is drawn by it, lit with the colour as
 * the ambient light, once (for its first vertices); any other part gets the
 * sharp edges of its mesh as lines in the colour, unlit, blended below an
 * alpha of 0.99.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL in WireMaterial.cpp.
 */

#define CLSID_WireMaterial "WireMaterial"

struct WireMaterial : public WireMaterialBase
{
	BEGIN_DACOM_MAP_INBOUND(WireMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value) override;
};

#endif // WIREMATERIAL_H
