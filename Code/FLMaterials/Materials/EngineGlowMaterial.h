#pragma once

#ifndef ENGINEGLOWMATERIAL_H
#define ENGINEGLOWMATERIAL_H

#include "StandardMaterial.h"

/*
 * EngineGlowMaterial.h
 *
 * The DACOM "EngineGlowMaterial" component: the glow of the engines, lit with
 * a fixed emissive colour that verify sets (over the options), no texture,
 * opaque.
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in EngineGlowMaterial.cpp.
 */

#define CLSID_EngineGlowMaterial "EngineGlowMaterial"

struct EngineGlowMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(EngineGlowMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // ENGINEGLOWMATERIAL_H
