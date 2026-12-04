#pragma once

#ifndef VISIBLECOUNTERMATERIAL_H
#define VISIBLECOUNTERMATERIAL_H

#include "../FLMaterials.h"

/*
 * VisibleCounterMaterial.h
 *
 * The DACOM "VisibleCounterMaterial" component: an override material
 * (IFLAppearance::count_visible) that draws nothing and counts what it is
 * asked to draw (ResetVisibleCounts / GetVisibleCounts, FLMaterials.h).
 *
 * No options. An aggregate DACOM component; the registration hooks are
 * emitted by DECLARE_MATERIAL in VisibleCounterMaterial.cpp.
 */

#define CLSID_VisibleCounterMaterial "VisibleCounterMaterial"

struct VisibleCounterMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(VisibleCounterMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // VISIBLECOUNTERMATERIAL_H
