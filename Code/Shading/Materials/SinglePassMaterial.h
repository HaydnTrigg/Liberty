#pragma once

#ifndef SINGLEPASSMATERIAL_H
#define SINGLEPASSMATERIAL_H

#include "IMaterialImpl.h"
#include <IMaterialAnimation.h>

/*
 * SinglePassMaterial.h
 *
 * The DACOM "SinglePassMaterial" component: one diffuse texture modulated by
 * the lit material colour, opaque or alpha blended, with an optional material
 * animation (texture transform) looked up by the material's name. It is also
 * registered as "DcDt", "DcDtEc", "DcDtOcOt" and "DcDtEcOcOt".
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( SinglePassMaterial, IS_AGGREGATE ) in SinglePassMaterial.cpp.
 */
#define CLSID_SinglePassMaterial "SinglePassMaterial"
struct SinglePassMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(SinglePassMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	SinglePassMaterial();
	~SinglePassMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	IMAInstance* animation;		// texture transform animation, NULL when the material has none
};

#endif // SINGLEPASSMATERIAL_H
