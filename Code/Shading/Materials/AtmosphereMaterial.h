#pragma once

#ifndef ATMOSPHEREMATERIAL_H
#define ATMOSPHEREMATERIAL_H

#include "IMaterialImpl.h"

/*
 * AtmosphereMaterial.h
 *
 * The DACOM "AtmosphereMaterial" component: the translucent shell around a
 * planet. The mesh is drawn scaled up about its origin ("Scale") with a fade
 * texture whose coordinates are generated per vertex on the CPU: u from how
 * squarely the vertex normal faces the eye (zero at the limb of the sphere),
 * v from the "Alpha" option, both fading out as the eye comes down to the
 * sphere. Global material option 1 turns the material off.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( AtmosphereMaterial, IS_AGGREGATE ) in AtmosphereMaterial.cpp.
 */
#define CLSID_AtmosphereMaterial "AtmosphereMaterial"
struct AtmosphereMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(AtmosphereMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	GENRESULT init(AGGDESC* desc) override;
	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	// The options are not set by the constructor; initialize() applies their
	// defaults.
	float	fade;		// "Fade" option: scales the generated u coordinate
	float	alpha;		// "Alpha" option: the generated v coordinate is 1 - alpha
	float	scale;		// "Scale" option: size of the shell relative to the mesh
	bool	enabled;	// global material option 1; apply and render do nothing when clear
};

#endif // ATMOSPHEREMATERIAL_H
