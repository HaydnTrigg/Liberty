#pragma once

#ifndef ECETMATERIAL_H
#define ECETMATERIAL_H

#include "IMaterialImpl.h"

/*
 * EcEtMaterial.h
 *
 * The DACOM "EcEtMaterial" component (material type "EcEt"): one emissive
 * texture modulated by the lit material colour, of which only the emissive
 * colour is an option, and added to the frame buffer with ONE / ONE blending.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( EcEtMaterial, IS_AGGREGATE ) in EcEtMaterial.cpp.
 */
#define CLSID_EcEtMaterial "EcEt"
struct EcEtMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(EcEtMaterial)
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

#endif // ECETMATERIAL_H
