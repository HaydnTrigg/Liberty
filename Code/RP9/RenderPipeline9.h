#pragma once
#ifndef __NEWRENDERPIPELINE_H__
#define __NEWRENDERPIPELINE_H__

#include "RenderPipeline.h"
#include "VertexBufferManager.h"
#include "RPDraw.h"
#include "RPIndexBuffer.h"
#include "RPVertexBuffer.h"
#include "GammaControl.h"
#include "RPTexture.h"
#include "StateCache.h"
#include "StateInfo.h"
#include "DX9/DX9IndexBuffer.h"
#include "DX9/DX9VertexBuffer.h"
#include "DX9/DX9Texture.h"

#include <TSmartPointer.h>

#include <list>
#include <map>
#include <set>
#include <unordered_map>
#include <vector>

/*
 * RenderPipeline9.h
 *
 * The Direct3D 9 render pipeline (component "RenderPipeline9", created by
 * dacom.ini's [System]): IRenderPipeline8B and the seven interfaces that come
 * with it (vertex buffers, index buffers, the vertex buffer manager, IRPDraw,
 * gamma control, texture files) on one object.
 *
 * The interfaces speak Direct3D 8 (D3D8Compat.h); the pipeline draws with
 * Direct3D 9 and translates: the sampler states among the texture stage
 * states go to SetSamplerState, the render states Direct3D 9 dropped to their
 * Direct3D 9 counterparts or only into the pipeline's copy (set_render_state),
 * the base vertex of the selected indices to DrawIndexedPrimitive, the display
 * modes of all formats into one list as Direct3D 8 numbered them.
 *
 * Liberty's rewrite of Digital Anvil's DX8 pipeline (rp8.dll's "DirectX8"):
 * render states, texture stage states, lights and the viewport go to the
 * device at once instead of through a deferred request cache; the transforms
 * and the vertex / index buffer selection are written when the next primitive
 * is drawn. The device abilities are those of a current Direct3D device (the
 * shipped DLL looked the adapter up in its database of 2003 hardware,
 * FLConfigDatabase.txt); the [RenderPipeline] section of the profile can still
 * override them, the pipeline states and the render state defaults.
 */

#define CLSID_RenderPipeline9 "RenderPipeline9"

// The texture stages the pipeline keeps state for.
constexpr U32 RP_NUM_TEXTURE_STAGES = 8;

// A vertex buffer of the vertex buffer manager.
struct IVBM_VERTEXBUFFER
{
	IRP_VERTEXBUFFERHANDLE handle;
	U32 vertex_format;
	U32 num_verts;
};

// The device light of a light handle.
struct RP_LIGHT
{
	U32 index;		// the Direct3D light index
	bool enabled;
};

class RenderPipeline9 : IRenderPipeline8B, IVertexBufferManager, IRPDraw, IRPIndexBuffer, IRPVertexBuffer, IGammaControl, IRPTexture, IAggregateComponent
{
public:
	BEGIN_DACOM_MAP_INBOUND(RenderPipeline9)
		DACOM_INTERFACE_ENTRY(IRenderPipeline8B)
		DACOM_INTERFACE_ENTRY2(IID_IRenderPipeline8B, IRenderPipeline8B)
		DACOM_INTERFACE_ENTRY(IVertexBufferManager)
		DACOM_INTERFACE_ENTRY2(IID_IVertexBufferManager, IVertexBufferManager)
		DACOM_INTERFACE_ENTRY(IRPDraw)
		DACOM_INTERFACE_ENTRY2(IID_IRPDraw, IRPDraw)
		DACOM_INTERFACE_ENTRY(IRPIndexBuffer)
		DACOM_INTERFACE_ENTRY2(IID_IRPIndexBuffer, IRPIndexBuffer)
		DACOM_INTERFACE_ENTRY(IRPVertexBuffer)
		DACOM_INTERFACE_ENTRY2(IID_IRPVertexBuffer, IRPVertexBuffer)
		DACOM_INTERFACE_ENTRY(IGammaControl)
		DACOM_INTERFACE_ENTRY2(IID_IGammaControl, IGammaControl)
		DACOM_INTERFACE_ENTRY(IRPTexture)
		DACOM_INTERFACE_ENTRY2(IID_IRPTexture, IRPTexture)
		DACOM_INTERFACE_ENTRY(IAggregateComponent)
		DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	END_DACOM_MAP()

	DA_HEAP_DEFINE_NEW_OPERATOR(RenderPipeline9);

	RenderPipeline9();
	~RenderPipeline9();
	GENRESULT init(AGGDESC* descriptor);

	// IDAComponent methods

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) override = 0;
	DEFMETHOD_(U32, AddRef)(void) override = 0;
	DEFMETHOD_(U32, Release)(void) override = 0;

	// IRenderPipeline8B methods

	DEFMETHOD(startup)(const char* profile_name) override;
	DEFMETHOD(shutdown)(void) override;
	DEFMETHOD(set_pipeline_state)(RPPIPELINESTATE state, U32 value) override;
	DEFMETHOD(get_pipeline_state)(RPPIPELINESTATE state, U32* value) override;
	DEFMETHOD(get_device_info)(RPDEVICEINFO* info) override;
	DEFMETHOD(query_device_ability)(RPDEVICEABILITY ability, U32* out_answer) override;
	DEFMETHOD(get_num_display_modes)(U32* count) override;
	DEFMETHOD(get_display_mode)(RPDISPLAYMODEINFO* mode, U32 mode_num) override;
	DEFMETHOD(select_mode)(RPBUFFERSINFO* mode, U32* adapter) override;
	DEFMETHOD(create_buffers)(HWND hwnd, RPBUFFERSINFO* requested, RPBUFFERSINFO* out_buffersinfo) override;
	DEFMETHOD(get_buffers)(U32* adapter, RPBUFFERSINFO* out_buffersinfo) override;
	DEFMETHOD(destroy_buffers)(void) override;
	DEFMETHOD(clear_buffers)(U32 rp_clear_flags, RECT* viewport_sub_rect) override;
	DEFMETHOD(swap_buffers)(void) override;
	DEFMETHOD(lock_buffer)(RPLOCKDATA* lockData) override;
	DEFMETHOD(unlock_buffer)(void) override;
	DEFMETHOD(get_buffer_interface)(const char* iid, void** out_iif) override;
	DEFMETHOD(get_device_stats)(RPDEVICESTATS* stat) override;
	DEFMETHOD(set_viewport)(int x, int y, int w, int h) override;
	DEFMETHOD(get_viewport)(int* out_x, int* out_y, int* out_w, int* out_h) override;
	DEFMETHOD(set_depth_range)(float lower_z_bound, float upper_z_bound) override;
	DEFMETHOD(get_depth_range)(float* lower_z_bound, float* upper_z_bound) override;
	DEFMETHOD(set_window)(HWND wnd, int x, int y, int w, int h) override;
	DEFMETHOD(get_window)(HWND* out_hwnd, int* out_x, int* out_y, int* out_w, int* out_h) override;
	DEFMETHOD(set_world)(const Transform& world) override;
	DEFMETHOD(get_world)(Transform& world) override;
	DEFMETHOD(set_view)(const Transform& view) override;
	DEFMETHOD(get_view)(Transform& view) override;
	DEFMETHOD(set_modelview)(const Transform& modelview) override;
	DEFMETHOD(get_modelview)(Transform& modelview) override;
	DEFMETHOD(set_projection)(const Matrix4& projection) override;
	DEFMETHOD(get_projection)(Matrix4& projection) override;
	DEFMETHOD(set_lookat)(float eyex, float eyey, float eyez, float centerx, float centery, float centerz, float upx, float upy, float upz) override;
	DEFMETHOD(set_ortho)(float left, float right, float bottom, float top, float nearval, float farval) override;
	DEFMETHOD(set_perspective)(float fovy, float aspect, float znear, float zfar) override;
	DEFMETHOD(set_light)(IRP_LIGHTHANDLE handle, const D3DLIGHT8* light_values) override;
	DEFMETHOD(destroy_light)(IRP_LIGHTHANDLE handle) override;
	DEFMETHOD(get_light)(IRP_LIGHTHANDLE handle, D3DLIGHT8* out_light_values) override;
	DEFMETHOD(set_light_enable)(IRP_LIGHTHANDLE handle, U32 enable) override;
	DEFMETHOD(get_light_enable)(IRP_LIGHTHANDLE handle, U32* out_enable) override;
	DEFMETHOD(set_material)(D3DMATERIAL8* material_values) override;
	DEFMETHOD(get_material)(D3DMATERIAL8* out_material_values) override;
	DEFMETHOD(create_texture)(int width, int height, const PFenum* desiredformat, int num_lod, U32 irp_ctf_flags, IRP_TEXTUREHANDLE* out_htexture) override;
	DEFMETHOD(destroy_texture)(IRP_TEXTUREHANDLE htexture) override;
	DEFMETHOD(is_texture)(IRP_TEXTUREHANDLE htexture) override;
	DEFMETHOD(lock_texture)(IRP_TEXTUREHANDLE htexture, U32 subsurface, RPLOCKDATA* lockData) override;
	DEFMETHOD(unlock_texture)(IRP_TEXTUREHANDLE htexture, U32 subsurface) override;
	DEFMETHOD(get_texture_format)(IRP_TEXTUREHANDLE htexture, PFenum* out_pf) override;
	DEFMETHOD(get_texture_dim)(IRP_TEXTUREHANDLE htexture, U32* out_width, U32* out_height, U32* out_num_lod) override;
	DEFMETHOD(get_texture_interface)(IRP_TEXTUREHANDLE htexture, const char* iid, void** out_iif) override;
	DEFMETHOD(set_texture_level_data)(IRP_TEXTUREHANDLE htexture, U32 subsurface, int src_width, int src_height, int src_stride, const PFenum* src_format, const void* src_pixel, const void* src_alpha, const RGB* src_palette) override;
	DEFMETHOD(blit_texture)(IRP_TEXTUREHANDLE hDest, U32 destLevel, RECT destRect, IRP_TEXTUREHANDLE hSrc, U32 srcLevel, RECT srcRect) override;
	DEFMETHOD(set_render_target)(UNKNOWN a2, UNKNOWN a3, UNKNOWN a4) override;
	DEFMETHOD(get_render_target)(void* a2) override;
	DEFMETHOD(begin_scene)(void) override;
	DEFMETHOD(end_scene)(void) override;
	DEFMETHOD(reset_render_states_to_defaults)(void) override;
	DEFMETHOD(set_render_state)(D3DRENDERSTATETYPE state, U32 value) override;
	DEFMETHOD(get_render_state)(D3DRENDERSTATETYPE state, U32* value) override;
	DEFMETHOD(set_texture_stage_state)(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32 value) override;
	DEFMETHOD(get_texture_stage_state)(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32* value) override;
	DEFMETHOD(set_texture_stage_transform)(U32 stage, Matrix4 const& mat4) override;
	DEFMETHOD(get_texture_stage_transform)(U32 stage, Matrix4& out_mat4) override;
	DEFMETHOD(set_texture_stage_texture)(U32 stage, IRP_TEXTUREHANDLE htexture) override;
	DEFMETHOD(get_texture_stage_texture)(U32 stage, IRP_TEXTUREHANDLE* out_htexture) override;
	DEFMETHOD(verify_state)(void) override;
	DEFMETHOD(draw_primitive)(D3DPRIMITIVETYPE type, U32 vertex_format, const void* verts, U32 num_verts, U32 flags) override;
	DEFMETHOD(draw_indexed_primitive)(D3DPRIMITIVETYPE type, U32 vertex_format, const void* verts, U32 num_verts, const U16* indices, U32 num_indices, U32 flags) override;
	DEFMETHOD(draw_primitive_vb)(D3DPRIMITIVETYPE type, IRP_VERTEXBUFFERHANDLE vb_handle, U32 start_vert, U32 num_verts, U32 flags) override;
	DEFMETHOD(draw_indexed_primitive_vb)(D3DPRIMITIVETYPE type, IRP_VERTEXBUFFERHANDLE vb_handle, U32 start_vert, U32 num_verts, const U16* indices, U32 num_indices, U32 flags) override;
	DEFMETHOD(add_light)(IRP_LIGHTHANDLE handle) override;
	DEFMETHOD(remove_light)(IRP_LIGHTHANDLE handle) override;
	DEFMETHOD(update_light)(IRP_LIGHTHANDLE handle) override;
	DEFMETHOD(set_world_n)(UNKNOWN a2, Transform* transform) override;

	// IVertexBufferManager methods

	DEFMETHOD(initialize)(UNKNOWN, UNKNOWN, UNKNOWN, UNKNOWN) override;
	DEFMETHOD(cleanup)() override;
	DEFMETHOD(acquire_vertex_buffer)(D3DFORMAT vertex_format, U32 num_verts, VertexBufferAcquire* out_vbmem) override;
	DEFMETHOD(release_vertex_buffer)(VertexBufferAcquire* vbmem) override;
	DEFMETHOD(IVertexBufferManager_Unknown1C)() override;
	DEFMETHOD(copy_vertex_data)(void* dst_buffer, U32 dst_vertex_format, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices) override;

	// IRPDraw methods

	DEFMETHOD_(HRESULT, draw_indexed_primitive)(D3DPRIMITIVETYPE type, U32 min_index, U32 num_verts, U32 start_index, U32 count) override;

	// IRPIndexBuffer methods

	DEFMETHOD(create_index_buffer)(U32 num_indices, IRP_INDEXBUFFERHANDLE* out_ib_handle, U8 irp_ibf_flags) override;
	DEFMETHOD(destroy_index_buffer)(IRP_INDEXBUFFERHANDLE* ib_handle) override;
	DEFMETHOD_(HRESULT, create_ib)(IRP_INDEXBUFFERHANDLE ib_handle, U32 num_indices) override;
	DEFMETHOD(copy_indices)(IRP_INDEXBUFFERHANDLE ib_handle, U32* start_index, U16 const* indices, U32 num_indices) override;
	DEFMETHOD(lock_ib)(IRP_INDEXBUFFERHANDLE ib_handle, U32* start_index, void*& out_data, U32 num_indices) override;
	DEFMETHOD(unlock_ib)(IRP_INDEXBUFFERHANDLE ib_handle) override;
	DEFMETHOD(select_ib)(IRP_INDEXBUFFERHANDLE ib_handle, U32 base_index, UNKNOWN a4, UNKNOWN a5) override;
	DEFMETHOD(get_ib_count)(IRP_INDEXBUFFERHANDLE ib_handle, U32* out_count) override;
	DEFMETHOD_(BOOL32, is_ib_valid)(IRP_INDEXBUFFERHANDLE ib_handle) override;

	// IRPVertexBuffer methods

	DEFMETHOD(create_vb)(U32 vertex_format, U32 num_verts, IRP_VERTEXBUFFERHANDLE* out_vb_handle, U8 irp_vbf_flags) override;
	DEFMETHOD(destroy_vb)(IRP_VERTEXBUFFERHANDLE& vb_handle) override;
	DEFMETHOD(ressize_vb)(IRP_VERTEXBUFFERHANDLE vb_handle, U32 format, U32 num_verts) override;
	DEFMETHOD(copy_vertices)(IRP_VERTEXBUFFERHANDLE vb_handle, U32* offset, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices) override;
	DEFMETHOD(lock_vb)(IRP_VERTEXBUFFERHANDLE vb_handle, U32* start_index, void*& out_data, U32 num_verts) override;
	DEFMETHOD(unlock_vb)(IRP_VERTEXBUFFERHANDLE vb_handle) override;
	DEFMETHOD(RPVertexBuffer_Unknown24)(UNKNOWN) override;
	DEFMETHOD(select_vb)(IRP_VERTEXBUFFERHANDLE vb_handle) override;
	DEFMETHOD(get_vb_count)(IRP_VERTEXBUFFERHANDLE vb_handle, U32* out_vertex_format, U32* out_num_verts) override;
	DEFMETHOD_(BOOL32, is_vb_valid)(IRP_VERTEXBUFFERHANDLE vb_handle) override;

	// IGammaControl methods

	DEFMETHOD(set_gamma_function)(IGC_COMPONENT which, float display_gamma, float bias = 0.0, float slope = 1.0, float black_offset = 0.0) override;
	DEFMETHOD(set_gamma_ramp)(IGC_COMPONENT igc_component, U16* ramp) override;
	DEFMETHOD(get_gamma_ramp)(IGC_COMPONENT igc_component, U16* out_ramp) override;
	DEFMETHOD(set_calibration_enable)(bool enabled) override;
	DEFMETHOD(get_calibration_enable)(void) override;

	// IRPTexture methods

	DEFMETHOD(print_screen)(IFileSystem* IFS, const char* child) override;
	DEFMETHOD(load_texture)(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture) override;
	DEFMETHOD(load_surface_from_file)(UNKNOWN* a2_interface, UNKNOWN a3, UNKNOWN a4, UNKNOWN a5) override;
	DEFMETHOD(load_dds_info)(DDSInfo* out_info, DWORD membytesize, void* mapped_file_mem) override;
	DEFMETHOD(load_cubemap)(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture) override;

	// IAggregateComponent methods

	DEFMETHOD(Initialize)(void) override;

private:
	void read_profile(const char* profile_name);
	void enumerate_adapters(void);
	U32 get_mode_count(void) const;
	HRESULT enum_mode(U32 mode_num, D3DDISPLAYMODE* out_mode) const;
	HRESULT apply_render_state(D3DRENDERSTATETYPE state, U32 value);
	HRESULT read_render_state(D3DRENDERSTATETYPE state, U32* out_value);
	HRESULT apply_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32 value);
	HRESULT read_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32* out_value);
	void reset_render_states(void);
	void reset_texture_stage_states(void);
	void init_hw_transforms(void);
	void flush_hw_state(void);
	void unbind_texture(IRP_TEXTUREHANDLE htexture);
	bool texturing_enabled(void) const;
	bool is_view_flipped(void) const;
	void set_transform(CACHED_MATRIX& matrix, const Transform& transform, bool flip);
	void get_transform(const CACHED_MATRIX& matrix, Transform& transform, bool flip) const;
	RECT* get_window_rect(HWND& out_hwnd, RECT& rect) const;
	RECT* get_backbuffer_rect(RECT& rect) const;
	DX9IndexBuffer* index_buffer_of(IRP_INDEXBUFFERHANDLE ib_handle);
	RP_LIGHT* find_light(IRP_LIGHTHANDLE handle);
	RP_LIGHT& track_light(IRP_LIGHTHANDLE handle);
	void untrack_light(IRP_LIGHTHANDLE handle);
	HRESULT enable_light(RP_LIGHT& light, bool enable);
	HRESULT SetDeviceLight(DWORD index, const D3DLIGHT9* values);

	// The profile and the Direct3D objects.
	COMPTR<IProfileParser> profile_parser;
	char ini_device_profile[128] = {};
	HMODULE d3d9_module = NULL;
	LPDIRECT3D9 direct3d = nullptr;
	IDirect3DDevice9* direct3d_device = nullptr;
	U32 direct3d_adapter = U32(-1);			// -1 outside of startup / shutdown
	D3DDEVTYPE direct3d_device_type = D3DDEVTYPE_HAL;
	DWORD direct3d_behavior_flags = 0;
	std::vector<RPDEVICEINFO> adapters;
	std::vector<std::vector<D3DDISPLAYMODE>> adapter_modes;	// of each adapter: the modes of every display format

	// [RenderPipeline] options.
	bool lockable_backbuffer = false;		// LOCKABLE_BACKBUFFER
	bool use_syslock = false;				// USE_SYSLOCK
	bool handle_swaploss = true;			// HANDLE_SWAPLOSS

	// The buffers and the window they are shown in.
	bool buffers_created = false;
	bool calibrate_gamma = false;
	PFenum adapter_pf = PF_UNKNOWN;
	PFenum backbuffer_pf = PF_UNKNOWN;
	RPBUFFERSINFO buffers_info = {};
	HWND hwnd = NULL;
	HWND window = NULL;						// set_window: the window and its rectangle (none: hwnd, the whole buffers)
	int window_x = 0;
	int window_y = 0;
	int window_width = 0;
	int window_height = 0;
	IDirect3DSurface9* locked_backbuffer = nullptr;	// lock_buffer's copy of the back buffer

	// The state tables and the pipeline state.
	PipelineStateArray pipeline_state_info;
	AbilitiesArray abilities_info;
	RenderStateArray render_state_info;
	TextureStageStateArray texture_stage_state_info[RP_NUM_TEXTURE_STAGES];
	CACHED_PIPELINE_STATE pipeline_states[RP_MAX_PIPELINE_STATE];
	U32 device_abilities[RP_A_MAX_ABILITY] = {};

	// The Direct3D 8 render states Direct3D 9 has none of (or one with other
	// values): the values set_render_state was given.
	U32 line_pattern = 0;					// D3DRS_LINEPATTERN
	U32 z_visible = FALSE;					// D3DRS_ZVISIBLE
	U32 z_bias = 0;							// D3DRS_ZBIAS
	U32 software_vertex_processing = FALSE;	// D3DRS_SOFTWAREVERTEXPROCESSING
	U32 patch_segments = 0;					// D3DRS_PATCHSEGMENTS

	// The device state copies.
	CACHED_GEOMETRY curr_hw_geometry;
	CACHED_TEXTURE curr_hw_texture[RP_NUM_TEXTURE_STAGES];
	CACHED_MATRIX curr_hw_texture_matrix[RP_NUM_TEXTURE_STAGES];
	CACHED_MATRIX curr_hw_view;
	CACHED_MATRIX curr_hw_world;
	CACHED_MATRIX curr_hw_projection;
	CACHED_VIEWPORT curr_hw_viewport;

	// The buffers of the vertex and index buffer interfaces.
	DX9IndexBuffer scratch_ib{ D3DUSAGE_DYNAMIC };	// the indices of draw_indexed_primitive_vb and of IRP_INVALID_IB_HANDLE
	DX9VertexBuffer copy_vertices_buffer{ D3DUSAGE_DYNAMIC };	// copy_vertices into IRP_INVALID_VB_HANDLE
	std::set<DX9VertexBuffer*> vertex_buffers;
	std::set<DX9IndexBuffer*> index_buffers;
	std::map<IRP_VERTEXBUFFERHANDLE, IVBM_VERTEXBUFFER> managed_vbs;	// the vertex buffer manager's buffers
	std::list<IVBM_VERTEXBUFFER*> available_vbs;						// those not acquired

	// The lights by handle and the device light indices in use.
	std::unordered_map<IRP_LIGHTHANDLE, RP_LIGHT> lights;
	std::vector<bool> light_index_used;
};

#endif // __NEWRENDERPIPELINE_H__
