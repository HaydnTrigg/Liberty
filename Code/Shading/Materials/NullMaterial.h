#pragma once

#ifndef NULLMATERIAL_H
#define NULLMATERIAL_H

#include "IMaterialImpl.h"

/*
 * NullMaterial.h
 *
 * The DACOM "NullMaterial" component: a material with no options that sets no
 * state and draws nothing. The "^null$" material map routes materials here.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( NullMaterial, IS_AGGREGATE ) in NullMaterial.cpp.
 */
#define CLSID_NullMaterial "NullMaterial"
struct NullMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(NullMaterial)
		DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
		END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // NULLMATERIAL_H
