#pragma once

#ifndef NEBULAMATERIAL_H
#define NEBULAMATERIAL_H

#include "IMaterialImpl.h"

/*
 * NebulaMaterial.h
 *
 * The DACOM "NebulaMaterial" component (material type "Nebula"): one unlit
 * texture, modulated by the diffuse colour (the vertex colour, when the
 * vertices carry one) and added to the frame buffer with SRCALPHA / ONE
 * blending. It always reports itself as translucent.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( NebulaMaterial, IS_AGGREGATE ) in NebulaMaterial.cpp.
 */
#define CLSID_NebulaMaterial "Nebula"
struct NebulaMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(NebulaMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;
};

#endif // NEBULAMATERIAL_H
