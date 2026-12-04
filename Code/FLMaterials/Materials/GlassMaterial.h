#pragma once

#ifndef GLASSMATERIAL_H
#define GLASSMATERIAL_H

#include "StandardMaterial.h"

/*
 * GlassMaterial.h
 *
 * The DACOM "GlassMaterial", "HighGlassMaterial" and "GFGlassMaterial"
 * components (one class; the type name is always "GlassMaterial"): a lit
 * texture of an opacity of at least GLASS_MIN_OPACITY, drawn in two passes,
 * the back faces opaque first, then the front faces alpha blended.
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in GlassMaterial.cpp.
 */

#define CLSID_GlassMaterial "GlassMaterial"
#define CLSID_HighGlassMaterial "HighGlassMaterial"
#define CLSID_GFGlassMaterial "GFGlassMaterial"

// The least opacity apply lets the glass have.
#define GLASS_MIN_OPACITY	0.8f

struct GlassMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(GlassMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // GLASSMATERIAL_H
