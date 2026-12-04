#pragma once

#ifndef DCDTETMATERIAL_H
#define DCDTETMATERIAL_H

#include "IMaterialImpl.h"

/*
 * DcDtEtMaterial.h
 *
 * The DACOM "DcDtEt" component: a lit diffuse texture with an emissive
 * texture added on top in a second texture stage. The emissive stage is
 * dropped when the hardware cannot verify it or when global material option 2
 * turns it off.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( DcDtEtMaterial, IS_AGGREGATE ) in DcDtEtMaterial.cpp.
 */
#define CLSID_DcDtEtMaterial "DcDtEt"
struct DcDtEtMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(DcDtEtMaterial)
		DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
		END_DACOM_MAP()

	DcDtEtMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	// Reads global material option 2 into use_emissive_texture.
	void update_use_emissive_texture(void);

	bool use_emissive_texture;
};

#endif // DCDTETMATERIAL_H
