#pragma once

#ifndef HUDICONMATERIAL_H
#define HUDICONMATERIAL_H

#include "StandardMaterial.h"

/*
 * HUDIconMaterial.h
 *
 * The DACOM "HUDIconMaterial" component: the 3D icons and buttons of the
 * interface. Its texture modulated by the lit material colour; an instance
 * whose engine user data is an AppearanceColor (IFLAppearance.h) gets that
 * ambient colour and opacity. Alpha blended when the opacity is below 1 or
 * the texture has alpha.
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in HUDIconMaterial.cpp.
 */

#define CLSID_HUDIconMaterial "HUDIconMaterial"

struct HUDIconMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(HUDIconMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // HUDICONMATERIAL_H
