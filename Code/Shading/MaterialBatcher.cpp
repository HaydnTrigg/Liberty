#include <DACOM.h>

#include "MaterialBatcher.h"
#include "Material.h"						// BatchedMaterial

#include <stdlib.h>
#include <string.h>

#include <RP9/RenderPipeline.h>				// IRenderPipeline8B
#include <RP9/RPIndexBuffer.h>				// IRPIndexBuffer
#include <RP9/RPVertexBuffer.h>				// IRPVertexBuffer
#include <x86math/3dMath.h>					// I3DMathEngine, Transform
#include <DACOM/IProfileParser_Utility.h>	// IProfileParser, opt_get_u32
#include <Core/TempStr.h>					// TEMPSTR

/*
 * MaterialBatcher.cpp
 *
 * shading.dll - the DACOM "MaterialBatcher" component.
 *
 * Ported from the shipped shading.dll (dalibs Src/Shading/Materials/
 * MaterialBatcher.cpp). The shipped batcher keeps its batch records and their
 * containers in the batch memory pool through a custom STL allocator; here the
 * records live in ordinary containers and only the copied vertex / index data
 * and the sort scratch space come out of the pool.
 */

#define BATCHED_MATERIALS_SECTION	"BatchedMaterials"

#define DEFAULT_BUFFER_SIZE			0x100000
#define DEFAULT_BIN1_SORT_ORDER		IMB_SO_DEPTH_ASCENDING

// BatchRecord::record_flags
#define BATCH_RECORD_OWNS_INDICES	0x1		// context.indices is a pool copy starting at index 0

MaterialBatcher::BatchMap::BatchMap(U32 _map_type, const char* _pattern) :
	map_type(_map_type),
	compiled(_pattern),
	pattern(_pattern != nullptr ? _pattern : "")
{
}

MaterialBatcher::MaterialBatcher() :
	render_pipeline(nullptr),
	index_buffer(nullptr),
	vertex_buffer(nullptr),
	bin_order{ 0, 0 },
	bins{ nullptr, nullptr },
	current_bin(nullptr),
	callback(nullptr),
	client_value0(0),
	client_value1(0),
	buffer_used(0),
	buffer_marker(0)
{
}

MaterialBatcher::~MaterialBatcher()
{
	for (Bin*& bin : bins)
	{
		delete bin;
		bin = nullptr;
	}
	current_bin = nullptr;
}

/*
 * One-time initialization, driven by the DACOM factory.
 */
GENRESULT MaterialBatcher::init(AGGDESC* info)
{
	return MaterialLibrary::init(info);
}

bool MaterialBatcher::is_batched(const char* material_name, const char* material_type) const
{
	for (const BatchMap& map : batch_maps)
	{
		const char* subject =
			(map.map_type == IMB_MAP_TYPE) ? material_type :
			(map.map_type == IMB_MAP_NAME) ? material_name :
			nullptr;

		if (map.compiled.match(subject))
		{
			return true;
		}
	}

	return false;
}

/*
 * Reads the [BatchedMaterials] section: "Type = <pattern>" and
 * "Name = <pattern>" lines add batch maps.
 */
void MaterialBatcher::load_batch_maps(void)
{
	COMPTR<IProfileParser> parser;
	if (DACOM_Acquire()->QueryInterface(IID_IProfileParser, parser) < GR_OK)
	{
		return;
	}

	HANDLE section = parser->CreateSection(BATCHED_MATERIALS_SECTION);
	if (section == 0)
	{
		return;
	}

	char line[1024 + 4];
	for (U32 line_number = 0; parser->ReadProfileLine(section, line_number, line, 1024) != 0; line_number++)
	{
		char* equals = strchr(line, '=');
		if (equals == nullptr)
		{
			continue;
		}

		char* keyword = line;
		while (*keyword == ' ' || *keyword == '\t')
		{
			++keyword;
		}

		char* keyword_end = equals;
		while (keyword_end >= line && *keyword_end != 0 && strchr("=; \t", *keyword_end) != nullptr)
		{
			--keyword_end;
		}
		keyword_end[1] = 0;

		char* pattern = equals + 1;
		while (*pattern == ' ' || *pattern == '\t')
		{
			++pattern;
		}

		char* pattern_end = pattern + strlen(pattern) - 1;
		while (pattern_end >= pattern && *pattern_end != 0 && strchr("; \t", *pattern_end) != nullptr)
		{
			--pattern_end;
		}
		pattern_end[1] = 0;

		if (_stricmp(keyword, "type") == 0)
		{
			add_batch_map(IMB_MAP_TYPE, pattern);
		}
		else if (_stricmp(keyword, "name") == 0)
		{
			add_batch_map(IMB_MAP_NAME, pattern);
		}
	}

	parser->CloseSection(section);
}

//--------------------------------------------------------------------------//
// Batch memory pool
//--------------------------------------------------------------------------//

void MaterialBatcher::set_buffer_size(U32 size)
{
	buffer.clear();
	buffer.shrink_to_fit();
	if (size != 0)
	{
		buffer.resize(size);
	}

	overflow.clear();
	buffer_used = 0;
	buffer_marker = 0;
}

/*
 * The shipped pool is a plain bump allocator with no bounds check; a request
 * that does not fit is served from the heap here instead of overrunning it.
 */
void* MaterialBatcher::pool_alloc(U32 size)
{
	if (size > buffer.size() - buffer_used)
	{
		overflow.emplace_back(new BYTE[size]);
		return overflow.back().get();
	}

	void* memory = buffer.data() + buffer_used;
	buffer_used += size;
	return memory;
}

void MaterialBatcher::pool_reset(void)
{
	buffer_used = buffer_marker;
	overflow.clear();
}

static void pool_copy_item(MaterialBatcher* batcher, void* (MaterialBatcher::*alloc)(U32), VertexBufferItemDesc* dst, const VertexBufferItemDesc* src, U32 num_vertices)
{
	dst->size = src->size;
	dst->stride = src->stride;
	dst->count = src->count;

	if (src->data != nullptr)
	{
		const U32 bytes = src->stride * src->count;
		dst->data = (batcher->*alloc)(bytes);
		memcpy(dst->data, src->data, bytes);
	}
	else
	{
		dst->data = nullptr;
	}

	if (src->indices != nullptr)
	{
		const U32 bytes = num_vertices * sizeof(U32);
		dst->indices = static_cast<U32*>((batcher->*alloc)(bytes));
		memcpy(dst->indices, src->indices, bytes);
	}
	else
	{
		dst->indices = nullptr;
	}
}

VertexBufferDesc* MaterialBatcher::pool_copy_vertices(const VertexBufferDesc* vertices)
{
	VertexBufferDesc* copy = static_cast<VertexBufferDesc*>(pool_alloc(sizeof(VertexBufferDesc)));
	memset(copy, 0, sizeof(*copy));

	copy->flags = vertices->flags;
	copy->vertex_format = vertices->vertex_format;
	copy->num_vertices = vertices->num_vertices;

	pool_copy_item(this, &MaterialBatcher::pool_alloc, &copy->Ps, &vertices->Ps, vertices->num_vertices);
	pool_copy_item(this, &MaterialBatcher::pool_alloc, &copy->Ns, &vertices->Ns, vertices->num_vertices);
	pool_copy_item(this, &MaterialBatcher::pool_alloc, &copy->C0s, &vertices->C0s, vertices->num_vertices);
	for (U32 i = 0; i < VBD_NUM_MC_CHANNELS; i++)
	{
		pool_copy_item(this, &MaterialBatcher::pool_alloc, &copy->MCs[i], &vertices->MCs[i], vertices->num_vertices);
	}

	return copy;
}

U16* MaterialBatcher::pool_copy_indices(const U16* indices, U32 count)
{
	U16* copy = static_cast<U16*>(pool_alloc(count * sizeof(U16)));
	memcpy(copy, indices, count * sizeof(U16));
	return copy;
}

//--------------------------------------------------------------------------//
// IMaterialLibrary
//--------------------------------------------------------------------------//

/*
 * A material a batch map selects is created as a BatchedMaterial wrapped
 * around the resolved material type; everything else goes straight to the
 * library (already lowercased and resolved, hence without the material maps).
 */
IML_MATERIAL_ENTRY* MaterialBatcher::create_material_entry(const char* material_name, const char* material_class, bool use_material_maps, IDAComponent* outer)
{
	const U32 crc = DACOM_CRC::GetCRC32(material_name);

	char name[MATERIAL_NAME_LEN];
	strncpy(name, material_name, sizeof(name));
	name[sizeof(name) - 1] = 0;
	_strlwr(name);

	char type[MATERIAL_NAME_LEN];
	strncpy(type, material_class, sizeof(type));
	type[sizeof(type) - 1] = 0;

	char clsid[MATERIAL_CLSID_LEN];
	if (!use_material_maps || match_material_map(name, type, sizeof(clsid), clsid) < GR_OK)
	{
		strcpy(clsid, type);
	}

	if (!is_batched(name, clsid))
	{
		return MaterialLibrary::create_material_entry(name, clsid, false, outer);
	}

	IDAComponent* inner = nullptr;
	AGGDESC desc(CLSID_BatchedMaterial);
	desc.outer = outer;
	desc.inner = &inner;

	IDAComponent* component = nullptr;
	if (DACOM_Acquire()->CreateInstance(&desc, (void**)&component) < GR_OK)
	{
		return nullptr;
	}

	IML_MATERIAL_ENTRY* entry = nullptr;

	IMaterial* material = nullptr;
	if (component->QueryInterface(IID_IMaterial, (void**)&material) >= GR_OK)
	{
		IBatchedMaterial* batched = nullptr;
		if (component->QueryInterface(IID_IBatchedMaterial, (void**)&batched) >= GR_OK)
		{
			if (batched->set_super_type(clsid) < GR_OK)
			{
				GENERAL_NOTICE(TEMPSTR("Unable to set super type for '%s' (%s) [%s]\n", name, type, clsid));
			}
			else if (material->initialize(system_services) >= GR_OK)
			{
				material->set_name(name);

				entry = &materials[crc];
				entry->material = material;
				material->AddRef();
				entry->ref_count = 1;
			}

			batched->Release();
		}

		material->Release();
	}

	component->Release();
	return entry;
}

//--------------------------------------------------------------------------//
// IMaterialBatcher - batch maps
//--------------------------------------------------------------------------//

GENRESULT MaterialBatcher::clear_batch_maps(void)
{
	batch_maps.clear();
	return GR_OK;
}

GENRESULT MaterialBatcher::add_batch_map(U32 map_type, const char* pattern)
{
	batch_maps.emplace_back(map_type, pattern);
	return GR_OK;
}

GENRESULT MaterialBatcher::remove_batch_map(U32 map_type, const char* pattern)
{
	for (std::list<BatchMap>::iterator it = batch_maps.begin(); it != batch_maps.end(); ++it)
	{
		if (it->map_type == map_type && strcmp(pattern, it->pattern.c_str()) == 0)
		{
			batch_maps.erase(it);
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// IMaterialBatcher - bins
//--------------------------------------------------------------------------//

GENRESULT MaterialBatcher::set_current_bin(U32 bin_index)
{
	if (bin_index >= IMB_NUM_BINS)
	{
		return GR_GENERIC;
	}

	current_bin = bins[bin_index];
	return GR_OK;
}

GENRESULT MaterialBatcher::set_bin_sort_order(U32 bin_index, U32 sort_order)
{
	if (bin_index >= IMB_NUM_BINS)
	{
		return GR_GENERIC;
	}

	bins[bin_index]->sort_order = sort_order;
	return GR_OK;
}

/*
 * Rebuilds bin_order from the enabled bins. Ported as shipped: the insertion
 * compares against the priority of the bin being changed (not the bin being
 * placed) and shifts by bin index rather than by position, so an out-of-order
 * insert can drop the other bin.
 */
GENRESULT MaterialBatcher::set_bin_priority(U32 bin_index, S32 priority)
{
	if (bin_index >= IMB_NUM_BINS)
	{
		return GR_GENERIC;
	}

	bins[bin_index]->priority = priority;

	bin_order[0] = -1;
	bin_order[1] = -1;

	U32 count = 0;
	S32* append = &bin_order[0];

	for (U32 bin = 0; bin < IMB_NUM_BINS; bin++)
	{
		if (bins[bin]->priority < 0)
		{
			continue;
		}

		U32 position = 0;
		if (count != 0)
		{
			const S32 key = bins[bin_index]->priority;

			for (;;)
			{
				const S32 ordered = bin_order[position];
				if (key < bins[ordered]->priority)
				{
					memmove(&bin_order[ordered], &bin_order[ordered + 1], 4 - 4 * ordered);
					bin_order[ordered] = (S32)bin;
					break;
				}

				if (++position >= count)
				{
					break;
				}
			}
		}

		if (position == count)
		{
			*append++ = (S32)bin;
			count++;
		}
	}

	return GR_OK;
}

void MaterialBatcher::clear_bin(Bin* bin)
{
	bin->count = 0;
	bin->batches.clear();
}

GENRESULT MaterialBatcher::flush_bin(U32 bin_index, BOOL clear)
{
	if (bin_index >= IMB_NUM_BINS)
	{
		return GR_GENERIC;
	}

	Bin* bin = bins[bin_index];
	if (bin->count == 0)
	{
		return GR_OK;
	}

	render_bin(bin, bin_index);

	if ((clear & 0xFF) != 0)
	{
		clear_bin(bin);
	}
	return GR_OK;
}

GENRESULT MaterialBatcher::flush(BOOL clear)
{
	const bool do_clear = (clear & 0xFF) != 0;

	for (U32 i = 0; i < IMB_NUM_BINS; i++)
	{
		const U32 bin_index = (U32)bin_order[i];
		if (bin_index >= IMB_NUM_BINS)
		{
			continue;
		}

		Bin* bin = bins[bin_index];
		if (bin->count == 0)
		{
			continue;
		}

		render_bin(bin, bin_index);

		if (do_clear)
		{
			clear_bin(bin);
		}
	}

	if (do_clear)
	{
		pool_reset();
	}
	return GR_OK;
}

GENRESULT MaterialBatcher::clear(void)
{
	for (Bin* bin : bins)
	{
		if (bin->count != 0)
		{
			clear_bin(bin);
		}
	}

	pool_reset();
	return GR_OK;
}

GENRESULT MaterialBatcher::sub_6EC9560(DWORD arg1)
{
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IMaterialBatcher - queueing
//--------------------------------------------------------------------------//

/*
 * A disabled bin (negative priority) draws at once through the batched
 * material's wrapped material. Otherwise the primitive is recorded with
 * private copies of its transforms and - unless the caller flags them
 * persistent - of its vertices and indices.
 */
GENRESULT MaterialBatcher::queue_primitive(IMaterial* material, MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, float depth, U32 im_rf_flags)
{
	Bin* bin = current_bin;

	if (bin->priority < 0)
	{
		IBatchedMaterial* batched = nullptr;
		if (material->QueryInterface(IID_IBatchedMaterial, (void**)&batched) < GR_OK)
		{
			return material->render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
		}

		batched->super_apply(context);
		batched->super_render(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
		const GENRESULT result = batched->super_unapply(context);

		batched->Release();
		return result;
	}

	bin->count++;

	std::list<BatchRecord>& records = bin->batches[material];
	records.emplace_back();
	BatchRecord& record = records.back();

	record.record_flags = 0;
	record.type = type;
	record.start_vertex = start_vertex;
	record.num_vertices = num_vertices;
	record.start_index = start_index;
	record.num_indices = num_indices;
	record.flags = im_rf_flags;
	record.depth = depth;
	record.client_value0 = client_value0;
	record.client_value1 = client_value1;

	record.context.inst_index = context->inst_index;
	record.context.material = context->material;
	record.context.unknown20 = context->unknown20;
	record.context.object_to_world = reinterpret_cast<const Transform*>(record.object_to_world);
	record.context.world_to_view = reinterpret_cast<const Transform*>(record.world_to_view);

	GetMathEngine()->mul(*reinterpret_cast<Transform*>(record.object_to_view), *context->world_to_view, *context->object_to_world);
	memcpy(record.object_to_world, context->object_to_world, sizeof(record.object_to_world));
	memcpy(record.world_to_view, context->world_to_view, sizeof(record.world_to_view));

	if ((im_rf_flags & IM_RF_PREBOUND) != 0)
	{
		record.vertex_buffer = *context->vertex_buffer;
		record.index_buffer = *context->index_buffer;
		record.context.vertex_buffer = &record.vertex_buffer;
		record.context.index_buffer = &record.index_buffer;
	}
	else
	{
		record.vertex_buffer = {};
		record.index_buffer = {};
		record.context.vertex_buffer = nullptr;
		record.context.index_buffer = nullptr;
	}

	if ((im_rf_flags & IM_RF_PERSISTENT_VERTICES) != 0)
	{
		record.context.vertices = context->vertices;
	}
	else
	{
		record.context.vertices = pool_copy_vertices(context->vertices);
	}

	if ((im_rf_flags & IM_RF_PERSISTENT_INDICES) != 0)
	{
		record.context.indices = context->indices;
	}
	else
	{
		record.context.indices = pool_copy_indices(context->indices + start_index, num_indices);
		record.record_flags |= BATCH_RECORD_OWNS_INDICES;
		record.start_index = 0;
	}

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Flushing
//--------------------------------------------------------------------------//

static int __cdecl CompareEntryDepthAscending(const void* a, const void* b)
{
	const float depth_a = static_cast<const float*>(a)[1];
	const float depth_b = static_cast<const float*>(b)[1];
	return (depth_a < depth_b) ? -1 : (depth_a != depth_b);
}

static int __cdecl CompareEntryDepthDescending(const void* a, const void* b)
{
	const float depth_a = static_cast<const float*>(a)[1];
	const float depth_b = static_cast<const float*>(b)[1];
	return (depth_a > depth_b) ? -1 : (depth_a != depth_b);
}

// A triangle of a primitive being depth sorted.
struct SortTriangle
{
	float	depth;
	U32		position[3];	// position indices of the corners
	U16		index[3];		// vertex indices of the corners
};

static int __cdecl CompareTriangleDepthAscending(const void* a, const void* b)
{
	const float depth_a = static_cast<const SortTriangle*>(a)->depth;
	const float depth_b = static_cast<const SortTriangle*>(b)->depth;
	return (depth_a < depth_b) ? -1 : (depth_a != depth_b);
}

static int __cdecl CompareTriangleDepthDescending(const void* a, const void* b)
{
	const float depth_a = static_cast<const SortTriangle*>(a)->depth;
	const float depth_b = static_cast<const SortTriangle*>(b)->depth;
	return (depth_a > depth_b) ? -1 : (depth_a != depth_b);
}

void MaterialBatcher::render_bin(Bin* bin, U32 bin_index)
{
	if (callback != nullptr)
	{
		callback->begin_bin(bin_index);
	}

	switch (bin->sort_order)
	{
	case IMB_SO_STATE:
		GENERAL_WARNING("MaterialBatcher: sort statte not well implemented, contact stravis\n");
		break;

	case IMB_SO_DEPTH_ASCENDING:
	case IMB_SO_DEPTH_DESCENDING:
	case IMB_SO_TRIANGLE_ASCENDING:
	case IMB_SO_TRIANGLE_DESCENDING:
		render_bin_sorted(bin);
		break;

	case IMB_SO_PRIM_BACK_TO_FRONT:
	case IMB_SO_PRIM_FRONT_TO_BACK:
		GENERAL_NOTICE("IMB_SO_PRIM_BACK_TO_FRONT/FRONT_TO_BACK sort order unimplemented, contact pbleisch\n");
		break;
	}

	if (callback != nullptr)
	{
		callback->end_bin(bin_index);
	}
}

/*
 * Lists every queued primitive of the bin with its sort depth: the depth it
 * was queued with, or else the average view-space z of its vertices. Materials
 * that are not batched materials are skipped.
 */
U32 MaterialBatcher::build_sort_entries(Bin* bin, SortEntry* entries)
{
	U32 count = 0;

	for (BATCH_MAP::value_type& batch : bin->batches)
	{
		IMaterial* material = batch.first;

		U32 material_flags = 0;
		material->get_flags(&material_flags);

		IBatchedMaterial* batched = nullptr;
		if (material->QueryInterface(IID_IBatchedMaterial, (void**)&batched) < GR_OK)
		{
			continue;
		}

		for (BatchRecord& record : batch.second)
		{
			SortEntry& entry = entries[count++];
			entry.material_flags = material_flags;
			entry.record = &record;
			entry.batched = batched;
			entry.material = material;

			if ((record.flags & IM_RF_HAS_DEPTH) != 0)
			{
				entry.depth = -record.depth;
				continue;
			}

			// The z row of object_to_view.
			const float zx = record.object_to_view[2];
			const float zy = record.object_to_view[5];
			const float zz = record.object_to_view[8];
			const float zt = record.object_to_view[11];

			const VertexBufferItemDesc& positions = record.context.vertices->Ps;
			const U8* position = static_cast<const U8*>(positions.data);
			const U8* end = position + positions.stride * positions.count;

			float sum = 0.0f;
			for (; position != end; position += positions.stride)
			{
				const float* p = reinterpret_cast<const float*>(position);
				sum = sum + (zz * p[2] + zy * p[1]) + zx * p[0] + zt;
			}

			entry.depth = sum / static_cast<float>(positions.count);
		}

		// The entries keep the pointer: it stays valid as long as the material does.
		batched->Release();
	}

	return count;
}

/*
 * Reorders a primitive's triangles by the average view-space z of their
 * corners. The sorted indices replace the record's (in a fresh pool copy when
 * the record still points at the caller's indices).
 */
void MaterialBatcher::sort_triangles(Bin* bin, BatchRecord* record)
{
	const float zx = record->object_to_view[2];
	const float zy = record->object_to_view[5];
	const float zz = record->object_to_view[8];
	const float zt = record->object_to_view[11];

	const U32 num_triangles = record->num_indices / 3;

	const VertexBufferDesc* vertices = record->context.vertices;
	const U32* position_indices = vertices->Ps.indices;
	const float* positions = static_cast<const float*>(vertices->Ps.data);

	SortTriangle* triangles = static_cast<SortTriangle*>(pool_alloc(num_triangles * sizeof(SortTriangle)));

	const U16* index = record->context.indices + record->start_index;
	for (U32 i = 0; i < num_triangles; i++, index += 3)
	{
		SortTriangle& triangle = triangles[i];

		float sum = 0.0f;
		for (U32 corner = 0; corner < 3; corner++)
		{
			triangle.index[corner] = index[corner];
			triangle.position[corner] = (position_indices != nullptr) ? position_indices[index[corner]] : index[corner];
		}

		// Summed in the shipped order: corner 1, corner 2, corner 0.
		static const U32 order[3] = { 1, 2, 0 };
		for (U32 corner : order)
		{
			const float* p = positions + 3 * triangle.position[corner];
			sum = sum + zz * p[2] + zy * p[1] + zx * p[0] + zt;
		}

		triangle.depth = sum * 0.33333334f;
	}

	if (bin->sort_order == IMB_SO_TRIANGLE_ASCENDING)
	{
		qsort(triangles, num_triangles, sizeof(SortTriangle), CompareTriangleDepthAscending);
	}
	else if (bin->sort_order == IMB_SO_TRIANGLE_DESCENDING)
	{
		qsort(triangles, num_triangles, sizeof(SortTriangle), CompareTriangleDepthDescending);
	}

	if ((record->record_flags & BATCH_RECORD_OWNS_INDICES) == 0)
	{
		record->context.indices = static_cast<U16*>(pool_alloc(num_triangles * 3 * sizeof(U16)));
		record->start_index = 0;
	}

	U16* sorted = const_cast<U16*>(record->context.indices) + record->start_index;
	for (U32 i = 0; i < num_triangles; i++)
	{
		*sorted++ = triangles[i].index[0];
		*sorted++ = triangles[i].index[1];
		*sorted++ = triangles[i].index[2];
	}
}

/*
 * Draws the bin's primitives in depth order. A material is applied once for
 * a run of consecutive primitives (every time when it sets
 * IMF_APPLY_PER_PRIMITIVE) and unapplied when the next material takes over.
 */
void MaterialBatcher::render_bin_sorted(Bin* bin)
{
	SortEntry* entries = static_cast<SortEntry*>(pool_alloc(bin->count * sizeof(SortEntry)));
	const U32 count = build_sort_entries(bin, entries);

	bool triangle_sort = false;
	switch (bin->sort_order)
	{
	case IMB_SO_TRIANGLE_ASCENDING:
		triangle_sort = true;
		// fall through
	case IMB_SO_DEPTH_ASCENDING:
		qsort(entries, count, sizeof(SortEntry), CompareEntryDepthAscending);
		break;

	case IMB_SO_TRIANGLE_DESCENDING:
		triangle_sort = true;
		// fall through
	case IMB_SO_DEPTH_DESCENDING:
		qsort(entries, count, sizeof(SortEntry), CompareEntryDepthDescending);
		break;
	}

	IBatchedMaterial* applied = nullptr;
	MaterialContext* applied_context = nullptr;
	uintptr_t last_client_value0 = 0;

	for (U32 i = 0; i < count; i++)
	{
		SortEntry& entry = entries[i];
		BatchRecord* record = entry.record;

		if (triangle_sort)
		{
			sort_triangles(bin, record);
		}

		// Prebound buffers have to be selected again; when that fails the
		// primitive falls back to the material's ordinary draw path.
		if ((record->flags & IM_RF_PREBOUND) != 0 &&
			(vertex_buffer->select_vb(record->vertex_buffer.handle) < GR_OK ||
			 index_buffer->select_ib(record->index_buffer.handle, record->vertex_buffer.base_vertex, 0, 0) < GR_OK))
		{
			record->flags &= ~IM_RF_PREBOUND;
		}

		U32 viewspace_lights = 1;
		render_pipeline->get_pipeline_state(RP_VIEWSPACE_LIGHTS, &viewspace_lights);
		if (viewspace_lights != 0)
		{
			render_pipeline->set_modelview(*reinterpret_cast<const Transform*>(record->object_to_view));
		}
		else
		{
			render_pipeline->set_world(*reinterpret_cast<const Transform*>(record->object_to_world));
			render_pipeline->set_view(*reinterpret_cast<const Transform*>(record->world_to_view));
		}

		if (applied != entry.batched || (entry.material_flags & IMF_APPLY_PER_PRIMITIVE) != 0)
		{
			if (applied != nullptr)
			{
				applied->super_unapply(applied_context);
			}

			applied = entry.batched;
			applied->super_apply(&record->context);
		}

		if (callback != nullptr)
		{
			if (record->client_value0 == 0 || last_client_value0 != record->client_value0)
			{
				callback->begin_primitive(entry.material, record->client_value0, record->client_value1);
				last_client_value0 = record->client_value0;
			}
		}

		applied_context = &record->context;
		applied->super_render(&record->context, record->type, record->start_vertex, record->num_vertices, record->start_index, record->num_indices, record->flags);

		if (callback != nullptr)
		{
			callback->end_primitive(entry.material, record->client_value0, record->client_value1);
		}
	}

	if (applied_context != nullptr)
	{
		applied->super_unapply(applied_context);
	}
}

//--------------------------------------------------------------------------//
// IMaterialBatcher - settings
//--------------------------------------------------------------------------//

GENRESULT MaterialBatcher::set_callback(IMaterialBatcherCallback* new_callback)
{
	IMaterialBatcherCallback* old_callback = callback;
	callback = new_callback;

	if (new_callback != nullptr)
	{
		new_callback->AddRef();
	}
	if (old_callback != nullptr)
	{
		old_callback->Release();
	}
	return GR_OK;
}

GENRESULT MaterialBatcher::get_callback(IMaterialBatcherCallback** out_callback)
{
	*out_callback = callback;
	if (callback != nullptr)
	{
		callback->AddRef();
	}
	return GR_OK;
}

GENRESULT MaterialBatcher::set_client_value0(uintptr_t value)
{
	client_value0 = value;
	return GR_OK;
}

GENRESULT MaterialBatcher::get_client_value0(uintptr_t* out_value)
{
	*out_value = client_value0;
	return GR_OK;
}

GENRESULT MaterialBatcher::set_client_value1(uintptr_t value)
{
	client_value1 = value;
	return GR_OK;
}

GENRESULT MaterialBatcher::get_client_value1(uintptr_t* out_value)
{
	*out_value = client_value1;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// IAggregateComponent
//--------------------------------------------------------------------------//

/*
 * Acquires the render pipeline, sizes the batch pool, loads the material maps
 * (MaterialLibrary) and batch maps and sets up the two bins: bin 0 disabled,
 * bin 1 enabled with the configured sort order.
 */
GENRESULT MaterialBatcher::Initialize(void)
{
	ICOManager* DACOM = DACOM_Acquire();

	COMPTR<IProfileParser> parser;
	if (DACOM->QueryInterface(IID_IProfileParser, parser) < GR_OK)
	{
		GENERAL_ERROR("Unable to acquire IID_IProfileParser, cannot continue");
		return GR_GENERIC;
	}

	if (system_services->QueryInterface(IID_IRenderPipeline8B, (void**)&render_pipeline) < GR_OK)
	{
		GENERAL_ERROR("Unable to acquire IID_IRenderPipeline, cannot continue");
		return GR_GENERIC;
	}
	render_pipeline->Release();

	if (render_pipeline->QueryInterface(IID_IRPVertexBuffer, (void**)&vertex_buffer) >= GR_OK)
	{
		vertex_buffer->Release();
	}
	else
	{
		GENERAL_ERROR("Unable to acquire IID_IRPVertexBuffer........");
	}

	if (render_pipeline->QueryInterface(IID_IRPIndexBuffer, (void**)&index_buffer) >= GR_OK)
	{
		index_buffer->Release();
	}
	else
	{
		GENERAL_ERROR("Unable to acquire IID_IRPIndexBuffer........");
	}

	U32 buffer_size;
	opt_get_u32(DACOM, parser, CLSID_MaterialBatcher, "BufferSize", DEFAULT_BUFFER_SIZE, &buffer_size);
	set_buffer_size(buffer_size);

	if (MaterialLibrary::Initialize() < GR_OK)
	{
		return GR_GENERIC;
	}

	load_batch_maps();

	U32 bin1_sort_order;
	opt_get_u32(DACOM, parser, CLSID_MaterialBatcher, "Bin1SortOrder", DEFAULT_BIN1_SORT_ORDER, &bin1_sort_order);

	bin_order[0] = 0;
	bin_order[1] = 1;

	bins[0] = new Bin{ -1, IMB_SO_STATE, BATCH_MAP(), 0 };
	bins[1] = new Bin{ 1, bin1_sort_order, BATCH_MAP(), 0 };
	current_bin = bins[0];

	buffer_marker = buffer_used;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (Shading/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_materialBatcherFactory = nullptr;

extern "C"
{
	/*
	 * Registers the MaterialBatcher component factory with the component manager.
	 */
	void Register_MaterialBatcher()
	{
		g_materialBatcherFactory = RegisterComponentFactory<DAComponentAggregate<MaterialBatcher>>(DACOM_LIBRARY_NAME, CLSID_MaterialBatcher, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the MaterialBatcher component factory.
	 */
	void Shutdown_MaterialBatcher()
	{
		if (g_materialBatcherFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_materialBatcherFactory, CLSID_MaterialBatcher);
			g_materialBatcherFactory = nullptr;
		}
	}
}
