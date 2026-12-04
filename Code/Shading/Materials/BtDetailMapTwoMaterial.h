#pragma once

#ifndef BTDETAILMAPTWOMATERIAL_H
#define BTDETAILMAPTWOMATERIAL_H

#include "BtDetailMapMaterial.h"

/*
 * BtDetailMapTwoMaterial.h
 *
 * The DACOM "BtDetailMapTwoMaterial" component: the two-sided
 * BtDetailMapMaterial. It draws a second time with the normals negated and
 * the cull mode reversed.
 *
 * An aggregate DACOM component; the registration hooks are emitted by
 * DECLARE_MATERIAL( BtDetailMapTwoMaterial, IS_AGGREGATE ) in
 * BtDetailMapTwoMaterial.cpp.
 */
#define CLSID_BtDetailMapTwoMaterial "BtDetailMapTwoMaterial"
struct BtDetailMapTwoMaterial : public BtDetailMapMaterial
{
	BEGIN_DACOM_MAP_INBOUND(BtDetailMapTwoMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	// *** IMaterial methods ***

	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;
};

#endif // BTDETAILMAPTWOMATERIAL_H
