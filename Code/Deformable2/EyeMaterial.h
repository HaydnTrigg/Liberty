#pragma once

#ifndef EYEMATERIAL_H
#define EYEMATERIAL_H

#include <Shading/Materials/IMaterialImpl.h>
#include <Shading/IMaterialLibrary.h>

/*
 * EyeMaterial.h
 *
 * The DACOM "EyeMaterial" component: the material of the eyes of a character
 * (every material whose name matches "^eye*"). One texture modulated by the
 * lit material colour, like SinglePassMaterial, moved over the eyeball by the
 * texture transform as the UV bone of the face group turns.
 *
 * Built on the base every Freelancer material shares (IMaterialImpl of
 * shading.dll, compiled into this DLL as well). An aggregate DACOM component;
 * the registration hooks are emitted by
 * DECLARE_MATERIAL( EyeMaterial, IS_AGGREGATE ) in EyeMaterial.cpp.
 */

#define CLSID_EyeMaterial "EyeMaterial"

// The material map that gives the eyes their material.
#define EYE_MATERIAL_MAP_PATTERN "^eye*"

struct EyeMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(EyeMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;

	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;
};

// Registers the component and tells the material library which materials are
// eyes. Called by the Deformable component when the engine initializes it.
void RegisterEyeMaterial(IMaterialLibrary* matlib);

// Unregisters the component.
void Shutdown_EyeMaterial(void);

#endif // EYEMATERIAL_H
