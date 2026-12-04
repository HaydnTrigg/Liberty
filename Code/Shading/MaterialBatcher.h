#pragma once

#ifndef MATERIALBATCHER_H
#define MATERIALBATCHER_H

#include <list>
#include <map>
#include <memory>
#include <string>
#include <vector>

#include "IMaterialBatcher.h"
#include "MaterialLibrary.h"

struct IRenderPipeline8B;
struct IRPIndexBuffer;
struct IRPVertexBuffer;
struct IBatchedMaterial;

/*
 * MaterialBatcher.h
 *
 * The DACOM "MaterialBatcher" component, implementing IMaterialBatcher2 and,
 * through the MaterialLibrary base, IMaterialLibrary and IAggregateComponent.
 * A plain DACOM component (the IDAComponent / aggregation plumbing is supplied
 * by the DAComponentAggregate<> wrapper); the registration hooks are the
 * hand-written Register_/Shutdown_MaterialBatcher in MaterialBatcher.cpp.
 *
 * The batcher is the material library the game actually uses: MaterialBatcher
 * is listed under [System] in dacom.ini (the standalone MaterialLibrary
 * component is not), and DALib::Startup fills DALib::MaterialLib by asking the
 * system container for IID_IMaterialLibrary. The shipped shading.dll matches
 * this layout: IMaterialBatcher/IMaterialBatcher2 at +0, IMaterialLibrary at +4
 * and IAggregateComponent at +8, with the IMaterialLibrary methods shared with
 * MaterialLibrary - except create_material_entry, which the batcher overrides
 * to wrap the materials its batch maps select in a BatchedMaterial.
 */
#define CLSID_MaterialBatcher "MaterialBatcher"
struct MaterialBatcher : public IMaterialBatcher2, public MaterialLibrary
{
	BEGIN_DACOM_MAP_INBOUND(MaterialBatcher)
		DACOM_INTERFACE_ENTRY2(IID_IMaterialBatcher, IMaterialBatcher)
		DACOM_INTERFACE_ENTRY2(IID_IMaterialBatcher2, IMaterialBatcher2)
		DACOM_INTERFACE_ENTRY2(IID_IMaterialLibrary, IMaterialLibrary)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
		END_DACOM_MAP()

	MaterialBatcher();
	~MaterialBatcher();

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// True when a batch map selects the material (by type or name).
	bool is_batched(const char* material_name, const char* material_type) const;

	// *** IMaterialBatcher methods ***

	DEFMETHOD(clear_batch_maps)(void) override;
	DEFMETHOD(add_batch_map)(U32 map_type, const char* pattern) override;
	DEFMETHOD(remove_batch_map)(U32 map_type, const char* pattern) override;

	DEFMETHOD(set_current_bin)(U32 bin_index) override;
	DEFMETHOD(set_bin_sort_order)(U32 bin_index, U32 sort_order) override;
	DEFMETHOD(set_bin_priority)(U32 bin_index, S32 priority) override;
	DEFMETHOD(flush_bin)(U32 bin_index, BOOL clear) override;
	DEFMETHOD(flush)(BOOL clear) override;

	DEFMETHOD(queue_primitive)(IMaterial* material, MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, float depth, U32 im_rf_flags) override;

	DEFMETHOD(clear)(void) override;
	DEFMETHOD(sub_6EC9560)(DWORD arg1) override;

	DEFMETHOD(set_callback)(IMaterialBatcherCallback* callback) override;
	DEFMETHOD(get_callback)(IMaterialBatcherCallback** out_callback) override;

	DEFMETHOD(set_client_value0)(uintptr_t value) override;
	DEFMETHOD(get_client_value0)(uintptr_t* out_value) override;
	DEFMETHOD(set_client_value1)(uintptr_t value) override;
	DEFMETHOD(get_client_value1)(uintptr_t* out_value) override;

	// *** IMaterialLibrary methods ***

	IML_MATERIAL_ENTRY* create_material_entry(const char* material_name, const char* material_class, bool use_material_maps, IDAComponent* outer) override;

	// *** IAggregateComponent methods ***

	DEFMETHOD(Initialize)(void) override;

protected:

	struct BatchMap
	{
		BatchMap(U32 map_type, const char* pattern);

		U32				map_type;
		MaterialPattern	compiled;
		std::string		pattern;
	};

	// One queued primitive: a private copy of everything render needs.
	struct BatchRecord
	{
		U32					record_flags;		// BATCH_RECORD_*
		MaterialContext		context;			// points at the copies below
		float				object_to_world[12];
		float				world_to_view[12];
		float				object_to_view[12];
		D3DPRIMITIVETYPE	type;
		U32					start_vertex;
		U32					num_vertices;
		U32					start_index;
		U32					num_indices;
		MaterialContextVB	vertex_buffer;
		MaterialContextIB	index_buffer;
		U32					flags;				// IM_RF_*
		uintptr_t			client_value0;
		uintptr_t			client_value1;
		float				depth;
	};

	// The primitives of one bin, grouped by material in pointer order.
	typedef std::map<IMaterial*, std::list<BatchRecord> > BATCH_MAP;

	struct Bin
	{
		S32			priority;		// negative disables the bin
		U32			sort_order;		// IMB_SO_*; bin 1 reads Bin1SortOrder from [MaterialBatcher]
		BATCH_MAP	batches;
		U32			count;			// queued primitives
	};

	// One primitive in draw order.
	struct SortEntry
	{
		U32					material_flags;
		float				depth;
		BatchRecord*		record;
		IBatchedMaterial*	batched;
		IMaterial*			material;
	};

	// Reads the [BatchedMaterials] section of the DACOM profile.
	void load_batch_maps(void);

	// Reallocates the batch memory pool ([MaterialBatcher] BufferSize).
	void set_buffer_size(U32 size);

	// Carves memory out of the batch pool; it stays valid until the pool is reset.
	void* pool_alloc(U32 size);
	void pool_reset(void);

	// Copies queued data into the pool.
	VertexBufferDesc* pool_copy_vertices(const VertexBufferDesc* vertices);
	U16* pool_copy_indices(const U16* indices, U32 count);

	// Draws a bin, wrapped in the callback's begin_bin / end_bin.
	void render_bin(Bin* bin, U32 bin_index);
	void render_bin_sorted(Bin* bin);
	U32 build_sort_entries(Bin* bin, SortEntry* entries);
	void sort_triangles(Bin* bin, BatchRecord* record);

	static void clear_bin(Bin* bin);

	// Render pipeline interfaces, held without a reference as in the shipped
	// component (they live as long as the system container).
	IRenderPipeline8B*		render_pipeline;
	IRPIndexBuffer*			index_buffer;
	IRPVertexBuffer*		vertex_buffer;

	std::list<BatchMap>		batch_maps;

	S32						bin_order[IMB_NUM_BINS];	// bin indices in draw order, -1 when unused
	Bin*					bins[IMB_NUM_BINS];
	Bin*					current_bin;

	IMaterialBatcherCallback*	callback;
	uintptr_t				client_value0;
	uintptr_t				client_value1;

	std::vector<BYTE>		buffer;				// batch memory pool
	U32						buffer_used;
	U32						buffer_marker;		// pool position the bins are reset to
	std::vector<std::unique_ptr<BYTE[]> > overflow;	// allocations that did not fit the pool
};

/*
 * Component registration hooks, invoked from shading.dll's entry point
 * (DllMain.cpp). SHADING_DEC is the host module's export/import decoration.
 */
extern "C"
{
	SHADING_DEC void Register_MaterialBatcher();
	SHADING_DEC void Shutdown_MaterialBatcher();
}

#endif // MATERIALBATCHER_H
