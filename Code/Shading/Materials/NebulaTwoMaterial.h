#pragma once

#ifndef NEBULATWOMATERIAL_H
#define NEBULATWOMATERIAL_H

#include "NebulaMaterial.h"

/*
 * NebulaTwoMaterial.h
 *
 * The DACOM "NebulaTwoMaterial" component (material type "NebulaTwo"): the
 * two-sided NebulaMaterial. It draws a second time with the normals negated
 * and the cull mode reversed.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL( NebulaTwoMaterial, IS_AGGREGATE ) in
 * NebulaTwoMaterial.cpp.
 */
#define CLSID_NebulaTwoMaterial "NebulaTwo"
struct NebulaTwoMaterial : public NebulaMaterial
{
	BEGIN_DACOM_MAP_INBOUND(NebulaTwoMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // NEBULATWOMATERIAL_H
