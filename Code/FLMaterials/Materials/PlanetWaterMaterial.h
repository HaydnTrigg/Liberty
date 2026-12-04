#pragma once

#ifndef PLANETWATERMATERIAL_H
#define PLANETWATERMATERIAL_H

#include "StandardMaterial.h"

#include <Shading/IMaterialAnimation.h>

/*
 * PlanetWaterMaterial.h
 *
 * The DACOM "PlanetWaterMaterial" component: the water of the planets. Its
 * texture modulated by the lit material colour and moved by the material
 * animation of the material's name, drawn without depth writes (on the
 * surface below it, depth test LESSEQUAL).
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in PlanetWaterMaterial.cpp.
 */

#define CLSID_PlanetWaterMaterial "PlanetWaterMaterial"

struct PlanetWaterMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(PlanetWaterMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

protected:

	COMPTR<IMAInstance> animation;	// the animation of the material's name
};

#endif // PLANETWATERMATERIAL_H
