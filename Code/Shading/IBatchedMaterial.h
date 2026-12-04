#pragma once

#ifndef IBATCHEDMATERIAL_H
#define IBATCHEDMATERIAL_H

#include <DACOM.h>

#include "IMaterial.h"

/*
 * IBatchedMaterial.h
 *
 * Public DACOM interface implemented by shading.dll's batched material
 * (BatchedMaterial, in Material.h). A
 * batched material wraps a "super type" material and routes its rendering
 * through the MaterialBatcher. The shipped component exposes it at +4, after
 * IMaterial.
 *
 * Slot order and argument counts match the shipped vtable.
 */

#define IID_IBatchedMaterial DACOM_MAKE_IID("IBatchedMaterial")
DACOM_INTERFACE(IBatchedMaterial, IID_IBatchedMaterial);

struct DACOM_NO_VTABLE IBatchedMaterial : public IDAComponent
{
	// Creates the wrapped material of the given type, aggregated into the
	// batched material ("Batched material references invalid super type (%s)"
	// when the type is unknown). Always returns GR_OK.
	DEFMETHOD(set_super_type)(const char* super_type) = 0;

	// The batcher bin the material is queued in; 0xFFFFFFFF until verify picks
	// bin 1 for translucent materials and bin 0 for the rest.
	DEFMETHOD(set_bin)(U32 bin) = 0;
	DEFMETHOD(get_bin)(U32* out_bin) = 0;

	// The wrapped material's apply / unapply / render, used by the batcher
	// when it flushes (the batched material's own IMaterial::render only
	// queues, and its apply / unapply do nothing).
	DEFMETHOD(super_apply)(MaterialContext* context) = 0;
	DEFMETHOD(super_unapply)(MaterialContext* context) = 0;
	DEFMETHOD(super_render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) = 0;
};

#endif // IBATCHEDMATERIAL_H
