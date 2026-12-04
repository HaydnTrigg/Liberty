#pragma once

#ifndef SINGLEPASSTWOMATERIAL_H
#define SINGLEPASSTWOMATERIAL_H

#include "SinglePassMaterial.h"

/*
 * SinglePassTwoMaterial.h
 *
 * The DACOM "SinglePassTwoMaterial" component: the two-sided SinglePassMaterial.
 * It draws a second time with the normals negated and the cull mode reversed.
 * It is also registered as "DcDtTwo", "DcDtEcTwo", "DcDtOcOtTwo" and
 * "DcDtEcOcOtTwo".
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL( SinglePassTwoMaterial, IS_AGGREGATE ) in
 * SinglePassTwoMaterial.cpp.
 */
#define CLSID_SinglePassTwoMaterial "SinglePassTwoMaterial"
struct SinglePassTwoMaterial : public SinglePassMaterial
{
	BEGIN_DACOM_MAP_INBOUND(SinglePassTwoMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // SINGLEPASSTWOMATERIAL_H
