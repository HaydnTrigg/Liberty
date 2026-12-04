#pragma once

#ifndef BTDETAILMAPMATERIAL_H
#define BTDETAILMAPMATERIAL_H

#include "IMaterialImpl.h"

/*
 * BtDetailMapMaterial.h
 *
 * The DACOM "BtDetailMapMaterial" component: a lit diffuse texture with a
 * detail texture modulated on top (MODULATE2X) in a second texture stage,
 * always drawn opaque. The detail stage is dropped when the hardware cannot
 * verify it or when global material option 0 turns it off.
 *
 * An aggregate DACOM component (the IDAComponent plumbing is supplied by the
 * DAComponentAggregate<> wrapper); the registration hooks are emitted by
 * DECLARE_MATERIAL( BtDetailMapMaterial, IS_AGGREGATE ) in
 * BtDetailMapMaterial.cpp.
 */
#define CLSID_BtDetailMapMaterial "BtDetailMapMaterial"
struct BtDetailMapMaterial : public IMaterialImpl
{
	BEGIN_DACOM_MAP_INBOUND(BtDetailMapMaterial)
	DACOM_INTERFACE_ENTRY2(IID_IMaterial, IMaterial)
	END_DACOM_MAP()

	BtDetailMapMaterial();

	// *** IMaterial methods ***

	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(get_flags)(U32* out_flags) override;
	const char* get_type_name(void) override;

	// *** IMaterialImpl methods ***

	U32 get_material_options(MATERIAL_OPTION** out_options) override;
	void* get_material_option_ptr(U32 option_index) override;

protected:

	bool detail_enabled;	// global material option 0 as read by verify; cleared when verify falls back
	bool detail_stage;		// apply sets up the detail texture in stage 1
};

#endif // BTDETAILMAPMATERIAL_H
