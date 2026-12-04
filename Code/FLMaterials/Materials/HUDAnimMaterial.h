#pragma once

#ifndef HUDANIMMATERIAL_H
#define HUDANIMMATERIAL_H

#include "StandardMaterial.h"

#include <Shading/IMaterialAnimation.h>
#include <Shading/IMaterialLibrary.h>

/*
 * HUDAnimMaterial.h
 *
 * The DACOM "HUDAnimMaterial" component: the animated materials of the HUD.
 * Its texture modulated by the lit material colour, moved by the material
 * animation of the material's name - and only while the material library's
 * GLOBAL_OPTION_HUD_ANIMATION is on (the "HUDAnimConfig" performance option):
 * with it off apply, unapply and render do nothing. Only prebound vertices
 * are drawn.
 *
 * The standard options. An aggregate DACOM component; the registration hooks
 * are emitted by DECLARE_MATERIAL in HUDAnimMaterial.cpp.
 */

#define CLSID_HUDAnimMaterial "HUDAnimMaterial"

struct HUDAnimMaterial : public StandardMaterial
{
	BEGIN_DACOM_MAP_INBOUND(HUDAnimMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(initialize)(IDAComponent* system_container) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

protected:

	// Follows the global option: the animation is started when it is turned
	// on and let go when it is turned off.
	void refresh_animation(void);

	COMPTR<IMAInstance>	animation;							// the animation of the material's name
	IMaterialLibrary*	material_library = nullptr;			// held without a reference
	bool				animate = false;					// GLOBAL_OPTION_HUD_ANIMATION is on
};

#endif // HUDANIMMATERIAL_H
