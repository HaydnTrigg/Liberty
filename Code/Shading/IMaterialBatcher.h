#pragma once

#ifndef IMATERIALBATCHER_H
#define IMATERIALBATCHER_H

#include <DACOM.h>

#include "IMaterial.h"

/*
 * IMaterialBatcher.h
 *
 * Public DACOM interfaces implemented by shading.dll's MaterialBatcher
 * component. The shipped component answers IMaterialBatcher and
 * IMaterialBatcher2 with the same vtable, so where IMaterialBatcher ends and
 * IMaterialBatcher2 begins is not visible in the binary. BatchedMaterial calls
 * queue_primitive through IMaterialBatcher, so the whole method list is
 * declared here and IMaterialBatcher2 adds nothing.
 *
 * Slot order and argument counts match the shipped vtable (stdcall stack purge
 * verified per slot); methods whose purpose is still unknown keep their
 * original address.
 *
 * The batcher defers the primitives of batched materials (see
 * IBatchedMaterial) into one of two bins and draws them when the bins are
 * flushed, sorted according to each bin's sort order. A bin with a negative
 * priority is disabled: primitives sent to it are drawn immediately. Batch
 * maps decide which materials are batched: their patterns are matched against
 * the material type (IMB_MAP_TYPE) or name (IMB_MAP_NAME).
 */

// add_batch_map / remove_batch_map map_type values.
#define IMB_MAP_TYPE	1
#define IMB_MAP_NAME	2

#define IMB_NUM_BINS	2

// Bin sort orders. Only the names of the last two are known (from the
// shipped "IMB_SO_PRIM_BACK_TO_FRONT/FRONT_TO_BACK sort order unimplemented"
// message); which of 6 / 7 is which is a guess.
#define IMB_SO_STATE					1	// not implemented in the shipped code: nothing is drawn
#define IMB_SO_DEPTH_ASCENDING			2	// primitives by ascending view depth
#define IMB_SO_DEPTH_DESCENDING			3	// primitives by descending view depth
#define IMB_SO_TRIANGLE_ASCENDING		4	// as 2, and each primitive's triangles are sorted too
#define IMB_SO_TRIANGLE_DESCENDING		5	// as 3, and each primitive's triangles are sorted too
#define IMB_SO_PRIM_BACK_TO_FRONT		6	// not implemented in the shipped code
#define IMB_SO_PRIM_FRONT_TO_BACK		7	// not implemented in the shipped code

// Optional client callback (set_callback), invoked while a bin is flushed.
// The interface name is not known; only its slots are.
struct DACOM_NO_VTABLE IMaterialBatcherCallback : public IDAComponent
{
	DEFMETHOD(begin_bin)(U32 bin_index) = 0;
	DEFMETHOD(end_bin)(U32 bin_index) = 0;

	// Around each primitive. client_value0 / client_value1 are the values that
	// were current (set_client_value0 / 1) when the primitive was queued;
	// begin_primitive is skipped while client_value0 stays the same non-zero value.
	DEFMETHOD(begin_primitive)(IMaterial* material, uintptr_t client_value0, uintptr_t client_value1) = 0;
	DEFMETHOD(end_primitive)(IMaterial* material, uintptr_t client_value0, uintptr_t client_value1) = 0;
};

#define IID_IMaterialBatcher DACOM_MAKE_IID("IMaterialBatcher")
DACOM_INTERFACE(IMaterialBatcher, IID_IMaterialBatcher);

struct DACOM_NO_VTABLE IMaterialBatcher : public IDAComponent
{
	// Batch maps.
	DEFMETHOD(clear_batch_maps)(void) = 0;
	DEFMETHOD(add_batch_map)(U32 map_type, const char* pattern) = 0;
	DEFMETHOD(remove_batch_map)(U32 map_type, const char* pattern) = 0;

	// Bins.
	DEFMETHOD(set_current_bin)(U32 bin_index) = 0;
	DEFMETHOD(set_bin_sort_order)(U32 bin_index, U32 sort_order) = 0;
	// Sets a bin's priority (negative disables it) and rebuilds the bin order.
	DEFMETHOD(set_bin_priority)(U32 bin_index, S32 priority) = 0;

	// Draws the queued primitives of one bin / of every bin in bin order.
	// With clear set the queue is emptied afterwards.
	DEFMETHOD(flush_bin)(U32 bin_index, BOOL clear) = 0;
	DEFMETHOD(flush)(BOOL clear) = 0;

	// Queues a primitive of a batched material in the current bin. depth is
	// the view-space sort depth (used when flags has IM_RF_HAS_DEPTH).
	DEFMETHOD(queue_primitive)(IMaterial* material, MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, float depth, U32 im_rf_flags) = 0;

	// Empties every bin without drawing.
	DEFMETHOD(clear)(void) = 0;
	// The shipped implementation simply returns GR_OK.
	DEFMETHOD(sub_6EC9560)(DWORD arg1) = 0;

	DEFMETHOD(set_callback)(IMaterialBatcherCallback* callback) = 0;
	DEFMETHOD(get_callback)(IMaterialBatcherCallback** out_callback) = 0;

	// Two client values recorded with every queued primitive and handed back
	// to the callback when it is drawn.
	DEFMETHOD(set_client_value0)(uintptr_t value) = 0;
	DEFMETHOD(get_client_value0)(uintptr_t* out_value) = 0;
	DEFMETHOD(set_client_value1)(uintptr_t value) = 0;
	DEFMETHOD(get_client_value1)(uintptr_t* out_value) = 0;
};

// Extended batcher interface. DALib acquires the batcher through this IID
// (DALib::MaterialBatcher); the shipped component answers it on the same
// subobject as IMaterialBatcher.
#define IID_IMaterialBatcher2 DACOM_MAKE_IID("IMaterialBatcher2")
DACOM_INTERFACE(IMaterialBatcher2, IID_IMaterialBatcher2);

struct DACOM_NO_VTABLE IMaterialBatcher2 : public IMaterialBatcher
{
};

#endif // IMATERIALBATCHER_H
