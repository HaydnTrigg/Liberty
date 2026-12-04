#pragma once

#ifndef ECETTWOMATERIAL_H
#define ECETTWOMATERIAL_H

#include "EcEtMaterial.h"

/*
 * EcEtTwoMaterial.h
 *
 * The DACOM "EcEtTwoMaterial" component (material type "EcEtTwo"): the
 * two-sided EcEtMaterial. It draws a second time with the normals negated and
 * the cull mode reversed.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL( EcEtTwoMaterial, IS_AGGREGATE ) in EcEtTwoMaterial.cpp.
 */
#define CLSID_EcEtTwoMaterial "EcEtTwo"
struct EcEtTwoMaterial : public EcEtMaterial
{
	BEGIN_DACOM_MAP_INBOUND(EcEtTwoMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // ECETTWOMATERIAL_H
