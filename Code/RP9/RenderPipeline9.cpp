#include "RenderPipeline9.h"
#include "RenderDebugger.h"
#include "RPUL_Misc.h"
#include "TextureFile.h"
#include "FVF.h"

#include <Core.h>
#include <TempStr.h>
#include <3dMath.h>
#include <Matrix4.h>
#include <Tfuncs.h>
#include <FileSys.h>
#include <FileSys_Utility.h>
#include <IProfileParser_Utility.h>

#include <math.h>
#include <stdio.h>
#include <string.h>
#include <algorithm>

/*
 * RenderPipeline9.cpp
 *
 * The render pipeline component (RenderPipeline9.h).
 */

#define CHECK_STARTUP() \
	if (direct3d_adapter == U32(-1)) \
	{ \
		GENERAL_WARNING(TEMPSTR("%s() called outside of startup/shutdown", __FUNCTION__)); \
		return GR_GENERIC; \
	}

#define CHECK_DEVICE_LIFETIME() \
	if (direct3d_device == nullptr) \
	{ \
		GENERAL_WARNING(TEMPSTR("%s() called outside of device lifetime", __FUNCTION__)); \
		return GR_GENERIC; \
	}

#define CHECK_BUFFERS() \
	if (!buffers_created) \
	{ \
		GENERAL_WARNING(TEMPSTR("%s() called outside of create_buffers/destroy_buffers", __FUNCTION__)); \
		return GR_GENERIC; \
	}

static void rpsi_build_render_state_info(RenderStateArray& rsa);
static void rpsi_build_pipeline_state_info(PipelineStateArray& psa);
static void rpsi_build_abilities_info(AbilitiesArray& aa);
static void rpsi_build_texture_stage_state_info(TextureStageStateArray& tssa, bool enabled);

//--------------------------------------------------------------------------//
// Helpers
//--------------------------------------------------------------------------//

// A Transform (rotation and translation) as a D3D matrix: the rotation
// transposed, the translation in the fourth row.
static void Transform2D3D(D3DMATRIX& dst, const Transform& src)
{
	dst.m[0][0] = src.d[0][0];
	dst.m[1][0] = src.d[0][1];
	dst.m[2][0] = src.d[0][2];
	dst.m[0][1] = src.d[1][0];
	dst.m[1][1] = src.d[1][1];
	dst.m[2][1] = src.d[1][2];
	dst.m[0][2] = src.d[2][0];
	dst.m[1][2] = src.d[2][1];
	dst.m[2][2] = src.d[2][2];

	dst.m[3][0] = src.translation.x;
	dst.m[3][1] = src.translation.y;
	dst.m[3][2] = src.translation.z;
	dst.m[0][3] = 0;
	dst.m[1][3] = 0;
	dst.m[2][3] = 0;
	dst.m[3][3] = 1;
}

static void D3D2Transform(const D3DMATRIX& src, Transform& dst)
{
	dst.d[0][0] = src.m[0][0];
	dst.d[0][1] = src.m[1][0];
	dst.d[0][2] = src.m[2][0];
	dst.d[1][0] = src.m[0][1];
	dst.d[1][1] = src.m[1][1];
	dst.d[1][2] = src.m[2][1];
	dst.d[2][0] = src.m[0][2];
	dst.d[2][1] = src.m[1][2];
	dst.d[2][2] = src.m[2][2];

	dst.translation.x = src.m[3][0];
	dst.translation.y = src.m[3][1];
	dst.translation.z = src.m[3][2];
}

// A Matrix4 as a D3D matrix (transposed) and back.
static void Matrix2D3D(D3DMATRIX& dst, const Matrix4& src)
{
	for (int row = 0; row < 4; row++)
	{
		for (int column = 0; column < 4; column++)
		{
			dst.m[column][row] = src.d[row][column];
		}
	}
}

static void D3D2Matrix(const D3DMATRIX& src, Matrix4& dst)
{
	for (int row = 0; row < 4; row++)
	{
		for (int column = 0; column < 4; column++)
		{
			dst.d[row][column] = src.m[column][row];
		}
	}
}

// The Transform that mirrors z: the pipeline's right handed camera space as
// Direct3D's left handed one.
static Transform z_mirror(void)
{
	Transform mirror(false);
	mirror.set_identity();
	mirror.d[2][2] = -1.0f;
	return mirror;
}

// The D3DRS_DEPTHBIAS of one step of Direct3D 8's D3DRS_ZBIAS (0 - 16): one
// unit of a 16 bit depth buffer towards the viewer per step (the scale DXVK's
// Direct3D 8 converts with).
static constexpr float ZBIAS_SCALE = -1.0f / 65535.0f;

static U32 GetPrimCount(D3DPRIMITIVETYPE type, U32 indexCount)
{
	switch (type)
	{
	case D3DPT_POINTLIST:
		return indexCount;
	case D3DPT_LINELIST:
		return indexCount / 2;
	case D3DPT_LINESTRIP:
		return indexCount > 1 ? indexCount - 1 : 0;
	case D3DPT_TRIANGLELIST:
		return indexCount / 3;
	case D3DPT_TRIANGLESTRIP:
	case D3DPT_TRIANGLEFAN:
		return indexCount > 2 ? indexCount - 2 : 0;
	default:
		return 0;
	}
}

// The depth / stencil formats create_buffers picks from: format, depth bits,
// stencil bits.
struct DepthStencilFormat
{
	D3DFORMAT format;
	U32 depth_bits;
	U32 stencil_bits;
};

static const DepthStencilFormat depth_stencil_formats[] =
{
	{ D3DFMT_D16, 16, 0 },
	{ D3DFMT_D32, 32, 0 },
	{ D3DFMT_D15S1, 15, 1 },
	{ D3DFMT_D24S8, 24, 8 },
	{ D3DFMT_D24X8, 24, 0 },
	{ D3DFMT_D24X4S4, 24, 4 },
};

static bool validate_depth_stencil_format(LPDIRECT3D9 direct3d, D3DFORMAT depth_stencil_format, D3DFORMAT adapter_format, D3DFORMAT render_target_format)
{
	return SUCCEEDED(direct3d->CheckDeviceFormat(0, D3DDEVTYPE_HAL, adapter_format, D3DUSAGE_DEPTHSTENCIL, D3DRTYPE_SURFACE, depth_stencil_format))
		&& SUCCEEDED(direct3d->CheckDepthStencilMatch(0, D3DDEVTYPE_HAL, adapter_format, render_target_format, depth_stencil_format));
}

// The supported format with the fewest bits above the requested depth and
// stencil bits (the stencil bits count first); updates both with the bits of
// the format.
static D3DFORMAT choose_depth_stencil_format(LPDIRECT3D9 direct3d, D3DFORMAT adapter_format, D3DFORMAT render_target_format, U32* depth_bits, U32* stencil_bits)
{
	const DepthStencilFormat* best = nullptr;
	int best_depth_delta = 100;
	int best_stencil_delta = 100;

	for (const DepthStencilFormat& format : depth_stencil_formats)
	{
		const int depth_delta = int(*depth_bits) - int(format.depth_bits);
		const int stencil_delta = int(*stencil_bits) - int(format.stencil_bits);
		if (depth_delta < 0 || stencil_delta < 0 || (best && stencil_delta > best_stencil_delta))
		{
			continue;
		}
		if (validate_depth_stencil_format(direct3d, format.format, adapter_format, render_target_format)
			&& (!best || stencil_delta < best_stencil_delta || depth_delta < best_depth_delta))
		{
			best = &format;
			best_depth_delta = depth_delta;
			best_stencil_delta = stencil_delta;
		}
	}

	if (!best)
	{
		return D3DFMT_UNKNOWN;
	}
	*depth_bits = best->depth_bits;
	*stencil_bits = best->stencil_bits;
	return best->format;
}

static const DepthStencilFormat* find_depth_stencil_format(D3DFORMAT format)
{
	for (const DepthStencilFormat& entry : depth_stencil_formats)
	{
		if (entry.format == format)
		{
			return &entry;
		}
	}
	return nullptr;
}

//--------------------------------------------------------------------------//
// Construction, startup and shutdown
//--------------------------------------------------------------------------//

RenderPipeline9::RenderPipeline9()
{
}

RenderPipeline9::~RenderPipeline9()
{
	shutdown();

	// The handles the clients did not destroy (their Direct3D buffers are
	// released already).
	for (DX9VertexBuffer* vertex_buffer : vertex_buffers)
	{
		delete vertex_buffer;
	}
	for (DX9IndexBuffer* index_buffer : index_buffers)
	{
		delete index_buffer;
	}

	rp_rd_cleanup();
}

GENRESULT RenderPipeline9::init(AGGDESC* descriptor)
{
	if (descriptor->description && strlen(descriptor->description))
	{
		strcpy_s(ini_device_profile, descriptor->description);
	}
	else
	{
		strcpy_s(ini_device_profile, "RenderPipeline");
	}

	GENERAL_NOTICE(TEMPSTR("RenderPipeline9: using profile '%s'", ini_device_profile));

	return GR_OK;
}

GENRESULT RenderPipeline9::Initialize(void)
{
	if (profile_parser == nullptr)
	{
		DACOM_Acquire()->QueryInterface(IID_IProfileParser, profile_parser);
	}

	rpsi_build_pipeline_state_info(pipeline_state_info);
	rpsi_build_abilities_info(abilities_info);
	rpsi_build_render_state_info(render_state_info);
	rpsi_build_texture_stage_state_info(texture_stage_state_info[0], true);
	for (U32 stage = 1; stage < RP_NUM_TEXTURE_STAGES; stage++)
	{
		rpsi_build_texture_stage_state_info(texture_stage_state_info[stage], false);
	}

	rp_rd_init(&render_state_info, &texture_stage_state_info[0]);

	return GR_OK;
}

GENRESULT RenderPipeline9::startup(const char* profile_name)
{
	if (direct3d != nullptr)
	{
		shutdown();
	}

	if (!profile_name)
	{
		profile_name = ini_device_profile;
	}

	if (d3d9_module == NULL)
	{
		d3d9_module = LoadLibraryA("d3d9.dll");
	}

	typedef IDirect3D9* (WINAPI* Direct3DCreate9Function)(UINT SDKVersion);
	Direct3DCreate9Function create = d3d9_module ? reinterpret_cast<Direct3DCreate9Function>(GetProcAddress(d3d9_module, "Direct3DCreate9")) : nullptr;
	direct3d = create ? create(D3D_SDK_VERSION) : nullptr;
	if (!direct3d)
	{
		GENERAL_WARNING("RenderPipeline9: startup: couldnt create directx9 device");
		return GR_GENERIC;
	}

	direct3d_adapter = 0;
	direct3d_device_type = D3DDEVTYPE_HAL;
	enumerate_adapters();

	for (CACHED_PIPELINE_STATE& state : pipeline_states)
	{
		state = CACHED_PIPELINE_STATE();
	}
	set_pipeline_state(RP_TEXTURE, 1);
	set_pipeline_state(RP_LIGHTING, 1);
	set_pipeline_state(RP_TEXTURE_LOD, 1);
	set_pipeline_state(RP_TEXTURE_ALLOW_8BIT, 0);
	set_pipeline_state(RP_TEXTURE_ALLOW_32BIT, 1);
	set_pipeline_state(RP_TEXTURE_ALLOW_DXT, 1);
	set_pipeline_state(RP_BROKEN_MULTITEXTURE, RP_NUM_TEXTURE_STAGES - 1);
	set_pipeline_state(RP_VIEWSPACE_LIGHTS, 1);
	set_pipeline_state(RP_CLEAR_COLOR, 0);
	set_pipeline_state(RP_CLEAR_ZDEPTH, coerce_cast<U32>(1.0f));
	set_pipeline_state(RP_CLEAR_STENCIL, 0xFFFFFFFFu);
	set_pipeline_state(RP_STATE_CACHE, 1);
	set_pipeline_state(RP_BROKEN_MOD2X, 0);
	set_pipeline_state(RP_BROKEN_FLIP, 0);

	// What a current Direct3D device can do; the profile may say otherwise.
	device_abilities[RP_A_ABILITY0] = 0;
	device_abilities[RP_A_DEVICE_GAMMA] = 1;
	device_abilities[RP_A_ABILITY2] = 1;
	device_abilities[RP_A_ABILITY3] = 0xC0000000u;
	device_abilities[RP_A_DEVICE_GEOMETRY] = 1;
	device_abilities[RP_A_TEXTURE_SQUARE_ONLY] = 0;
	device_abilities[RP_A_TEXTURE_MAX_WIDTH] = 16384;
	device_abilities[RP_A_TEXTURE_MAX_HEIGHT] = 16384;
	device_abilities[RP_A_TEXTURE_CUBEMAPS] = 1;
	device_abilities[RP_A_DEPTH_BIAS] = 1;
	device_abilities[RP_A_FOG_VERTEX] = 1;
	device_abilities[RP_A_FOG_PIXEL] = 1;
	device_abilities[RP_A_FOG_RANGE] = 1;
	device_abilities[RP_A_FOG_W] = 1;
	device_abilities[RP_A_RASTER_ANTIALIASEDGES] = 0;
	device_abilities[RP_A_DEVICE_SUPPORT_LEVEL] = 0;	// supported
	device_abilities[RP_A_TEXTURE_TRILINEAR] = 1;
	device_abilities[RP_A_DEVICE_BAD_MODE] = 0;
	device_abilities[RP_A_DEVICE_BAD_4444] = 0;
	device_abilities[RP_A_DEVICE_NO_PARALLELISM] = 0;

	read_profile(profile_name);

	return GR_OK;
}

// The options of the [RenderPipeline] section: the device creation flags, the
// buffer options, and the pipeline states, abilities and render state
// defaults the section names.
void RenderPipeline9::read_profile(const char* profile_name)
{
	ICOManager* DACOM = DACOM_Acquire();

	direct3d_behavior_flags = 0;
	if (opt_get_u32(DACOM, profile_parser, profile_name, "FPU_PRESERVE", 0, 0))
		direct3d_behavior_flags |= D3DCREATE_FPU_PRESERVE;
	if (opt_get_u32(DACOM, profile_parser, profile_name, "MULTITHREADED", 0, 0))
		direct3d_behavior_flags |= D3DCREATE_MULTITHREADED;
	if (opt_get_u32(DACOM, profile_parser, profile_name, "PUREDEVICE", 0, 0))
		direct3d_behavior_flags |= D3DCREATE_PUREDEVICE;
	if (opt_get_u32(DACOM, profile_parser, profile_name, "SOFTWARE_VERTEXPROCESSING", 0, 0))
		direct3d_behavior_flags |= D3DCREATE_SOFTWARE_VERTEXPROCESSING;
	else if (opt_get_u32(DACOM, profile_parser, profile_name, "MIXED_VERTEXPROCESSING", 0, 0))
		direct3d_behavior_flags |= D3DCREATE_MIXED_VERTEXPROCESSING;
	else
		direct3d_behavior_flags |= D3DCREATE_HARDWARE_VERTEXPROCESSING;

	lockable_backbuffer = opt_get_u32(DACOM, profile_parser, profile_name, "LOCKABLE_BACKBUFFER", 0, 0) != 0;
	use_syslock = opt_get_u32(DACOM, profile_parser, profile_name, "USE_SYSLOCK", 0, 0) != 0;
	handle_swaploss = opt_get_u32(DACOM, profile_parser, profile_name, "HANDLE_SWAPLOSS", 1, 0) != 0;

	for (auto& [state, info] : pipeline_state_info)
	{
		info.rt_default_value = info.ct_default_value;
		if (info.is_valid() && SUCCEEDED(opt_has_key(DACOM, profile_parser, profile_name, info.key_name)))
		{
			opt_get_u32(DACOM, profile_parser, profile_name, info.key_name, info.ct_default_value, &info.rt_default_value);
			set_pipeline_state(static_cast<RPPIPELINESTATE>(info.enum_value), info.rt_default_value);
		}
	}

	for (auto& [ability, info] : abilities_info)
	{
		if (SUCCEEDED(opt_has_key(DACOM, profile_parser, profile_name, info.key_name)))
		{
			info.valid = true;
			opt_get_u32(DACOM, profile_parser, profile_name, info.key_name, info.ct_default_value, &info.rt_default_value);
			device_abilities[info.enum_value] = info.rt_default_value;
		}
	}

	for (auto& [state, info] : render_state_info)
	{
		if (info.is_valid())
		{
			opt_get_u32(DACOM, profile_parser, profile_name, info.key_name, info.ct_default_value, &info.rt_default_value);
		}
	}
}

// The display formats whose modes make up an adapter's list of display modes,
// in the order of the list (Direct3D 8 enumerated the modes of all formats
// at once).
static const D3DFORMAT display_mode_formats[] =
{
	D3DFMT_X8R8G8B8,
	D3DFMT_R5G6B5,
};

// The description of every adapter (get_device_info) in Direct3D 8's terms:
// the adapter identifier without the device name, the caps up to the pixel
// shader value plus D3DCAPS2_CANRENDERWINDOWED (every Direct3D 9 device can
// render to a window), and the display modes of all formats.
void RenderPipeline9::enumerate_adapters(void)
{
	adapters.clear();
	adapter_modes.clear();

	const U32 count = direct3d->GetAdapterCount();
	adapters.resize(count);
	adapter_modes.resize(count);
	for (U32 adapter = 0; adapter < count; adapter++)
	{
		std::vector<D3DDISPLAYMODE>& modes = adapter_modes[adapter];
		for (D3DFORMAT format : display_mode_formats)
		{
			const U32 format_modes = direct3d->GetAdapterModeCount(adapter, format);
			for (U32 mode = 0; mode < format_modes; mode++)
			{
				D3DDISPLAYMODE display_mode;
				if (SUCCEEDED(direct3d->EnumAdapterModes(adapter, format, mode, &display_mode)))
				{
					modes.push_back(display_mode);
				}
			}
		}

		RPDEVICEINFO& info = adapters[adapter];
		memset(&info, 0, sizeof(info));

		D3DADAPTER_IDENTIFIER9 identifier = {};
		direct3d->GetAdapterIdentifier(adapter, 0, &identifier);
		D3DADAPTER_IDENTIFIER8& identifier8 = info.direct3d_adapter_identifier;
		memcpy(identifier8.Driver, identifier.Driver, sizeof(identifier8.Driver));
		memcpy(identifier8.Description, identifier.Description, sizeof(identifier8.Description));
		identifier8.DriverVersion = identifier.DriverVersion;
		identifier8.VendorId = identifier.VendorId;
		identifier8.DeviceId = identifier.DeviceId;
		identifier8.SubSysId = identifier.SubSysId;
		identifier8.Revision = identifier.Revision;
		identifier8.DeviceIdentifier = identifier.DeviceIdentifier;
		identifier8.WHQLLevel = identifier.WHQLLevel;

		direct3d->GetAdapterDisplayMode(adapter, &info.direct3d_display_mode);

		D3DCAPS9 caps = {};
		direct3d->GetDeviceCaps(adapter, direct3d_device_type, &caps);
		memcpy(&info.direct3d_caps, &caps, sizeof(info.direct3d_caps));
		info.direct3d_caps.Caps2 |= D3DCAPS2_CANRENDERWINDOWED;

		info.can_render_windowed = info.direct3d_caps.Caps2 & D3DCAPS2_CANRENDERWINDOWED;
		info.num_modes = U32(modes.size());
	}
}

// The number of display modes of the pipeline's adapter.
U32 RenderPipeline9::get_mode_count(void) const
{
	return direct3d_adapter < adapter_modes.size() ? U32(adapter_modes[direct3d_adapter].size()) : 0;
}

// A display mode of the pipeline's adapter by its number in the list.
HRESULT RenderPipeline9::enum_mode(U32 mode_num, D3DDISPLAYMODE* out_mode) const
{
	if (mode_num >= get_mode_count())
	{
		return D3DERR_INVALIDCALL;
	}
	*out_mode = adapter_modes[direct3d_adapter][mode_num];
	return D3D_OK;
}

GENRESULT RenderPipeline9::shutdown(void)
{
	destroy_buffers();

	lights.clear();
	light_index_used.clear();
	adapters.clear();
	adapter_modes.clear();

	U32 device_references = 0;
	U32 direct3d_references = 0;
	if (direct3d_device)
	{
		device_references = direct3d_device->Release();
		if (device_references > 0)
		{
			GENERAL_WARNING(TEMPSTR("direct3d_device released with %u references", device_references));
		}
		direct3d_device = nullptr;
	}
	if (direct3d)
	{
		direct3d_references = direct3d->Release();
		if (direct3d_references > 0)
		{
			GENERAL_WARNING(TEMPSTR("direct3d released with %u references", direct3d_references));
		}
		direct3d = nullptr;
	}

	// Objects that are still alive run code of d3d9.dll when they are released:
	// keep it loaded then.
	if (d3d9_module != NULL && device_references == 0 && direct3d_references == 0)
	{
		FreeLibrary(d3d9_module);
		d3d9_module = NULL;
	}

	direct3d_adapter = U32(-1);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Pipeline state and device information
//--------------------------------------------------------------------------//

GENRESULT RenderPipeline9::set_pipeline_state(RPPIPELINESTATE state, U32 value)
{
	CHECK_STARTUP();
	if (state < 0 || state >= RP_MAX_PIPELINE_STATE)
	{
		return GR_INVALID_PARMS;
	}

	pipeline_states[state].set(value);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_pipeline_state(RPPIPELINESTATE state, U32* value)
{
	CHECK_STARTUP();
	if (state < 0 || state >= RP_MAX_PIPELINE_STATE)
	{
		return GR_INVALID_PARMS;
	}

	*value = pipeline_states[state].value;
	return GR_OK;
}

GENRESULT RenderPipeline9::get_device_info(RPDEVICEINFO* info)
{
	CHECK_STARTUP();

	if (direct3d_adapter >= adapters.size())
	{
		return GR_GENERIC;
	}

	*info = adapters[direct3d_adapter];
	return GR_OK;
}

GENRESULT RenderPipeline9::query_device_ability(RPDEVICEABILITY ability, U32* out_answer)
{
	CHECK_STARTUP();
	if (ability < 0 || ability >= RP_A_MAX_ABILITY || out_answer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	*out_answer = device_abilities[ability];
	return GR_OK;
}

GENRESULT RenderPipeline9::get_num_display_modes(U32* count)
{
	CHECK_STARTUP();

	*count = get_mode_count();
	return GR_OK;
}

GENRESULT RenderPipeline9::get_display_mode(RPDISPLAYMODEINFO* mode, U32 mode_num)
{
	CHECK_STARTUP();

	D3DDISPLAYMODE display_mode;
	HRESULT hr = enum_mode(mode_num, &display_mode);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("get_display_mode: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	mode->mode_num = mode_num;
	mode->width = display_mode.Width;
	mode->height = display_mode.Height;
	mode->refresh_rate = display_mode.RefreshRate;
	mode->render_pf = d3d_to_pf(display_mode.Format);
	if (device_abilities[RP_A_DEVICE_BAD_MODE] && mode->width >= device_abilities[RP_A_DEVICE_BAD_MODE])
	{
		return GR_DATA_NOT_FOUND;
	}
	return GR_OK;
}

// The mode number of the display mode with the size and bits per pixel of
// `mode`.
GENRESULT RenderPipeline9::select_mode(RPBUFFERSINFO* mode, U32* adapter)
{
	CHECK_STARTUP();

	const U32 mode_count = get_mode_count();
	for (U32 mode_index = 0; mode_index < mode_count; ++mode_index)
	{
		D3DDISPLAYMODE display_mode;
		if (SUCCEEDED(enum_mode(mode_index, &display_mode))
			&& display_mode.Width == mode->width
			&& display_mode.Height == mode->height
			&& PixelFormat(d3d_to_pf(display_mode.Format)).num_bits() == mode->format
			&& (device_abilities[RP_A_DEVICE_BAD_MODE] == 0 || display_mode.Width < device_abilities[RP_A_DEVICE_BAD_MODE]))
		{
			*adapter = mode_index;
			return GR_OK;
		}
	}

	return GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Buffers
//--------------------------------------------------------------------------//

// Makes the device (or resets it) with the buffers `requested` describes and
// sets the pipeline's default states; out_buffersinfo receives what was made.
GENRESULT RenderPipeline9::create_buffers(HWND hwnd, RPBUFFERSINFO* requested, RPBUFFERSINFO* out_buffersinfo)
{
	CHECK_STARTUP();

	if (direct3d_device && direct3d_device->TestCooperativeLevel() == D3DERR_DEVICELOST)
	{
		return GR_GENERIC;
	}

	destroy_buffers();

	D3DFORMAT render_target_format = D3DFMT_UNKNOWN;
	U32 adapter = U32(-1);
	D3DDISPLAYMODE display_mode;
	HRESULT hr = direct3d->GetAdapterDisplayMode(direct3d_adapter, &display_mode);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("create_buffers_select_mode: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	if (requested->fullscreen)
	{
		adapter = requested->adapter;
		if (adapter & 0x80000000)
		{
			RPBUFFERSINFO selected_mode = *requested;
			if (requested->format == U32(-1))
			{
				selected_mode.format = PixelFormat(d3d_to_pf(display_mode.Format)).num_bits();
			}
			GENRESULT gr = select_mode(&selected_mode, &adapter);
			if (gr < GR_OK)
			{
				GENERAL_WARNING(TEMPSTR("create_buffers_select_mode: %s", HRESULT_TO_STRING(gr)));
				return gr;
			}
			if (FAILED(hr = enum_mode(adapter, &display_mode)))
			{
				GENERAL_WARNING(TEMPSTR("create_buffers_select_mode: %s", HRESULT_TO_STRING(hr)));
				return GENRESULT(hr);
			}
			render_target_format = display_mode.Format;
		}
		else if (FAILED(hr = enum_mode(adapter, &display_mode)))
		{
			GENERAL_WARNING(TEMPSTR("create_buffers_select_mode: %s", HRESULT_TO_STRING(hr)));
			return GENRESULT(hr);
		}
	}

	const D3DFORMAT display_format = display_mode.Format;
	if (render_target_format == D3DFMT_UNKNOWN)
	{
		if (requested->format == U32(-1) || PixelFormat(d3d_to_pf(display_format)).num_bits() == requested->format)
		{
			render_target_format = display_format;
		}
		else
		{
			// The first uncompressed format with the requested bits per pixel
			// the device can render to.
			for (U32 pf = PF_UNKNOWN; pf < PF_NEW_MAX_UNCOMPRESSED; pf++)
			{
				if (PixelFormat(PFenum(pf)).num_bits() == requested->format)
				{
					const D3DFORMAT format = pf_to_d3d(PFenum(pf));
					if (SUCCEEDED(direct3d->CheckDeviceFormat(direct3d_adapter, direct3d_device_type, display_format, D3DUSAGE_RENDERTARGET, D3DRTYPE_SURFACE, format)))
					{
						render_target_format = format;
						break;
					}
				}
			}
		}
	}
	if (render_target_format == D3DFMT_UNKNOWN)
	{
		return GR_GENERIC;
	}

	U32 depth_bits = requested->depth_bits;
	if (depth_bits == U32(-1))
	{
		depth_bits = PixelFormat(d3d_to_pf(render_target_format)).num_bits();
	}
	U32 stencil_bits = requested->stencil_bits;
	const D3DFORMAT depth_stencil_format = choose_depth_stencil_format(direct3d, display_format, render_target_format, &depth_bits, &stencil_bits);
	if (depth_stencil_format == D3DFMT_UNKNOWN)
	{
		return GR_GENERIC;
	}

	const bool flip = requested->flip && pipeline_states[RP_BROKEN_FLIP].value == 0;
	U32 back_buffer_count = 1;
	U32 presentation_interval = 0;
	D3DSWAPEFFECT swap_effect = requested->presentation_interval ? D3DSWAPEFFECT_COPY_VSYNC : D3DSWAPEFFECT_COPY;
	if (requested->fullscreen)
	{
		if (flip)
		{
			back_buffer_count = requested->buffer_count - 1;
			swap_effect = D3DSWAPEFFECT_FLIP;
		}
		switch (requested->presentation_interval)
		{
		case 0: presentation_interval = D3DPRESENT_INTERVAL_IMMEDIATE; break;
		case 1: presentation_interval = D3DPRESENT_INTERVAL_ONE; break;
		case 2: presentation_interval = D3DPRESENT_INTERVAL_TWO; break;
		case 3: presentation_interval = D3DPRESENT_INTERVAL_THREE; break;
		case 4: presentation_interval = D3DPRESENT_INTERVAL_FOUR; break;
		}
	}
	else if (!flip)
	{
		swap_effect = D3DSWAPEFFECT_COPY;
	}

	// Direct3D 9 has no D3DSWAPEFFECT_COPY_VSYNC: a copy at the retrace is a
	// copy with a presentation interval of one. A window was always presented
	// at once otherwise.
	if (!requested->fullscreen)
	{
		presentation_interval = D3DPRESENT_INTERVAL_IMMEDIATE;
	}
	D3DSWAPEFFECT device_swap_effect = swap_effect;
	if (swap_effect == D3DSWAPEFFECT_COPY_VSYNC)
	{
		device_swap_effect = D3DSWAPEFFECT_COPY;
		if (!requested->fullscreen || presentation_interval == D3DPRESENT_INTERVAL_IMMEDIATE)
		{
			presentation_interval = D3DPRESENT_INTERVAL_ONE;
		}
	}

	D3DPRESENT_PARAMETERS present_parameters = {};
	present_parameters.BackBufferWidth = requested->width;
	present_parameters.BackBufferHeight = requested->height;
	present_parameters.BackBufferFormat = render_target_format;
	present_parameters.BackBufferCount = back_buffer_count;
	present_parameters.MultiSampleType = D3DMULTISAMPLE_NONE;
	present_parameters.MultiSampleQuality = 0;
	present_parameters.SwapEffect = device_swap_effect;
	present_parameters.hDeviceWindow = hwnd;
	present_parameters.Windowed = !requested->fullscreen;
	present_parameters.EnableAutoDepthStencil = TRUE;
	present_parameters.AutoDepthStencilFormat = depth_stencil_format;
	present_parameters.Flags = lockable_backbuffer ? D3DPRESENTFLAG_LOCKABLE_BACKBUFFER : 0;
	present_parameters.FullScreen_RefreshRateInHz = 0;
	present_parameters.PresentationInterval = presentation_interval;

	if (direct3d_device)
	{
		if (FAILED(hr = direct3d_device->Reset(&present_parameters)))
		{
			GENERAL_WARNING(TEMPSTR("create_device: %s", HRESULT_TO_STRING(hr)));
			return GENRESULT(hr);
		}
	}
	else
	{
		// Without hardware vertex processing the device is made again with
		// software vertex processing.
		const HWND root = GetAncestor(hwnd, GA_ROOT);
		while (FAILED(hr = direct3d->CreateDevice(direct3d_adapter, direct3d_device_type, root, direct3d_behavior_flags, &present_parameters, &direct3d_device))
			&& (direct3d_behavior_flags & (D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_MIXED_VERTEXPROCESSING)))
		{
			direct3d_behavior_flags &= ~(D3DCREATE_HARDWARE_VERTEXPROCESSING | D3DCREATE_MIXED_VERTEXPROCESSING);
			direct3d_behavior_flags |= D3DCREATE_SOFTWARE_VERTEXPROCESSING;
		}
		if (FAILED(hr))
		{
			direct3d_device = nullptr;
			GENERAL_WARNING(TEMPSTR("create_device: %s", HRESULT_TO_STRING(hr)));
			return GENRESULT(hr);
		}
	}

	if (FAILED(hr = scratch_ib.create_ib(direct3d_device, 0x4000)))
	{
		GENERAL_WARNING(TEMPSTR("create_buffers_index_create: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	buffers_created = true;
	adapter_pf = d3d_to_pf(display_format);
	backbuffer_pf = d3d_to_pf(present_parameters.BackBufferFormat);
	this->hwnd = hwnd;

	const DepthStencilFormat* depth_stencil = find_depth_stencil_format(present_parameters.AutoDepthStencilFormat);
	buffers_info.adapter = adapter;
	buffers_info.width = present_parameters.BackBufferWidth;
	buffers_info.height = present_parameters.BackBufferHeight;
	buffers_info.format = PixelFormat(backbuffer_pf).num_bits();
	buffers_info.depth_bits = depth_stencil ? depth_stencil->depth_bits : 0;
	buffers_info.stencil_bits = depth_stencil ? depth_stencil->stencil_bits : 0;
	buffers_info.presentation_interval = requested->presentation_interval;
	buffers_info.buffer_count = present_parameters.BackBufferCount + 1;
	buffers_info.flip = (swap_effect & D3DSWAPEFFECT_FLIP) != 0;
	buffers_info.fullscreen = !present_parameters.Windowed;
	if (out_buffersinfo)
	{
		*out_buffersinfo = buffers_info;
	}

	// A new or reset device has the default state of Direct3D: set the
	// pipeline's defaults.
	reset_render_states();
	reset_texture_stage_states();
	init_hw_transforms();

	curr_hw_viewport.invalidate();
	if (FAILED(hr = curr_hw_viewport.set_viewport(direct3d_device, 0, 0, buffers_info.width, buffers_info.height)))
	{
		GENERAL_WARNING(TEMPSTR("set_viewport: %s", HRESULT_TO_STRING(hr)));
	}
	curr_hw_viewport.set_depth_range(direct3d_device, 0.0f, 1.0f);

	for (auto& [handle, light] : lights)
	{
		light.enabled = false;
	}

	curr_hw_geometry.reset();
	return GR_OK;
}

GENRESULT RenderPipeline9::get_buffers(U32* adapter, RPBUFFERSINFO* out_buffersinfo)
{
	CHECK_STARTUP();

	*adapter = direct3d_adapter;
	*out_buffersinfo = buffers_info;
	return GR_OK;
}

// Releases everything of the device that a Reset would lose: the Direct3D
// buffers of every vertex and index buffer (their handles stay and can be
// created again) and the textures the stages hold.
GENRESULT RenderPipeline9::destroy_buffers(void)
{
	if (locked_backbuffer)
	{
		locked_backbuffer->UnlockRect();
		locked_backbuffer->Release();
		locked_backbuffer = nullptr;
	}

	if (direct3d_device)
	{
		for (U32 stage = 0; stage < RP_NUM_TEXTURE_STAGES; stage++)
		{
			curr_hw_texture[stage].set(direct3d_device, stage, nullptr);
		}
		direct3d_device->SetStreamSource(0, nullptr, 0, 0);
		direct3d_device->SetIndices(nullptr);
	}
	curr_hw_geometry.reset();
	curr_hw_geometry.base_vertex_index = 0;

	for (DX9VertexBuffer* vertex_buffer : vertex_buffers)
	{
		vertex_buffer->dispose();
	}
	for (DX9IndexBuffer* index_buffer : index_buffers)
	{
		index_buffer->dispose();
	}

	cleanup();
	scratch_ib.dispose();

	window = NULL;
	buffers_created = false;
	return GR_OK;
}

GENRESULT RenderPipeline9::clear_buffers(U32 rp_clear_flags, RECT* viewport_sub_rect)
{
	CHECK_DEVICE_LIFETIME();

	DWORD flags = 0;
	float z = 1.0f;
	if (rp_clear_flags & RP_CLEAR_COLOR_BIT)
	{
		flags |= D3DCLEAR_TARGET;
	}
	if (rp_clear_flags & RP_CLEAR_DEPTH_BIT)
	{
		flags |= D3DCLEAR_ZBUFFER;
		z = pipeline_states[RP_CLEAR_ZDEPTH].get_float();
	}
	if (rp_clear_flags & RP_CLEAR_STENCIL_BIT)
	{
		flags |= D3DCLEAR_STENCIL;
	}

	HRESULT hr = direct3d_device->Clear(
		viewport_sub_rect != nullptr,
		reinterpret_cast<const D3DRECT*>(viewport_sub_rect),
		flags,
		pipeline_states[RP_CLEAR_COLOR].value,
		z,
		pipeline_states[RP_CLEAR_STENCIL].value);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("clear: %s", HRESULT_TO_STRING(hr)));
	}
	return GENRESULT(hr);
}

// The window to present to and its rectangle (NULL: the whole client area of
// the buffers' window).
RECT* RenderPipeline9::get_window_rect(HWND& out_hwnd, RECT& rect) const
{
	if (!window)
	{
		out_hwnd = hwnd;
		SetRect(&rect, 0, 0, buffers_info.width, buffers_info.height);
		return nullptr;
	}

	out_hwnd = window;
	SetRect(&rect, window_x, window_y, window_x + window_width, window_y + window_height);
	return &rect;
}

// The part of the back buffer the window shows (NULL: all of it).
RECT* RenderPipeline9::get_backbuffer_rect(RECT& rect) const
{
	if (!window)
	{
		SetRect(&rect, 0, 0, buffers_info.width, buffers_info.height);
		return nullptr;
	}

	SetRect(&rect, 0, 0, (std::min<U32>)(window_width, buffers_info.width), (std::min<U32>)(window_height, buffers_info.height));
	return &rect;
}

GENRESULT RenderPipeline9::swap_buffers(void)
{
	CHECK_DEVICE_LIFETIME();

	RECT source_rect;
	const RECT* source = get_backbuffer_rect(source_rect);
	RECT destination_rect;
	HWND destination_window;
	const RECT* destination = get_window_rect(destination_window, destination_rect);

	HRESULT hr = direct3d_device->Present(source, destination, destination_window, nullptr);
	if (hr == D3DERR_DEVICELOST && handle_swaploss && direct3d_device->TestCooperativeLevel() == D3DERR_DEVICENOTRESET)
	{
		// The device can be reset: make the buffers again.
		return create_buffers(hwnd, &buffers_info, nullptr);
	}
	return GENRESULT(hr);
}

// A copy of the visible part of the back buffer to read (the profile has to
// ask for LOCKABLE_BACKBUFFER).
GENRESULT RenderPipeline9::lock_buffer(RPLOCKDATA* lockData)
{
	CHECK_BUFFERS();
	if (!lockable_backbuffer)
	{
		GENERAL_WARNING("lock_buffer: lock called but [RenderPipeline] wasnt configured with LOCKABLE_BACKBUFFER");
		return GR_GENERIC;
	}
	if (locked_backbuffer)
	{
		GENERAL_WARNING("lock_buffer: buffer already locked");
		return GR_GENERIC;
	}

	IDirect3DSurface9* backbuffer = nullptr;
	HRESULT hr = direct3d_device->GetBackBuffer(0, 0, D3DBACKBUFFER_TYPE_MONO, &backbuffer);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("lock_buffer_get_back_buffer: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	RECT copy_rect;
	RECT* rect = get_backbuffer_rect(copy_rect);
	const D3DFORMAT format = pf_to_d3d(backbuffer_pf);
	const U32 width = copy_rect.right - copy_rect.left;
	const U32 height = copy_rect.bottom - copy_rect.top;

	// The whole back buffer is copied into system memory (Direct3D 9 copies a
	// render target only as a whole); the lock gives the visible part.
	if (FAILED(hr = direct3d_device->CreateOffscreenPlainSurface(buffers_info.width, buffers_info.height, format, D3DPOOL_SYSTEMMEM, &locked_backbuffer, nullptr)))
	{
		GENERAL_WARNING(TEMPSTR("lock_buffer_create_copy: %s", HRESULT_TO_STRING(hr)));
		locked_backbuffer = nullptr;
	}
	else if (FAILED(hr = direct3d_device->GetRenderTargetData(backbuffer, locked_backbuffer)))
	{
		GENERAL_WARNING(TEMPSTR("lock_buffer_copy: %s", HRESULT_TO_STRING(hr)));
	}
	else
	{
		D3DLOCKED_RECT locked;
		if (FAILED(hr = locked_backbuffer->LockRect(&locked, rect, (use_syslock ? 0 : D3DLOCK_NOSYSLOCK) | D3DLOCK_READONLY)))
		{
			GENERAL_WARNING(TEMPSTR("lock_buffer_lock_rect: %s", HRESULT_TO_STRING(hr)));
		}
		else
		{
			lockData->pitch = locked.Pitch;
			lockData->pixels = locked.pBits;
			lockData->pf = backbuffer_pf;
			lockData->width = width;
			lockData->height = height;
		}
	}
	backbuffer->Release();

	if (FAILED(hr) && locked_backbuffer)
	{
		locked_backbuffer->Release();
		locked_backbuffer = nullptr;
	}
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::unlock_buffer(void)
{
	CHECK_BUFFERS();
	if (!locked_backbuffer)
	{
		GENERAL_WARNING("unlock_buffer: buffer not locked");
		return GR_GENERIC;
	}

	locked_backbuffer->UnlockRect();
	locked_backbuffer->Release();
	locked_backbuffer = nullptr;
	return GR_OK;
}

// The buffers have no extension interfaces (the shipped DLL has none either).
GENRESULT RenderPipeline9::get_buffer_interface(const char* iid, void** out_iif)
{
	CHECK_BUFFERS();
	return GR_NOT_IMPLEMENTED;
}

// The shipped DLL keeps no statistics either.
GENRESULT RenderPipeline9::get_device_stats(RPDEVICESTATS* stat)
{
	CHECK_DEVICE_LIFETIME();
	return GR_NOT_IMPLEMENTED;
}

GENRESULT RenderPipeline9::set_viewport(int x, int y, int w, int h)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = curr_hw_viewport.set_viewport(direct3d_device, x, y, w, h);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("set_viewport: %s", HRESULT_TO_STRING(hr)));
	}
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::get_viewport(int* out_x, int* out_y, int* out_w, int* out_h)
{
	CHECK_DEVICE_LIFETIME();

	curr_hw_viewport.get_viewport(direct3d_device, out_x, out_y, out_w, out_h);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_depth_range(float lower_z_bound, float upper_z_bound)
{
	CHECK_DEVICE_LIFETIME();

	curr_hw_viewport.set_depth_range(direct3d_device, lower_z_bound, upper_z_bound);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_depth_range(float* lower_z_bound, float* upper_z_bound)
{
	CHECK_DEVICE_LIFETIME();

	curr_hw_viewport.get_depth_range(direct3d_device, lower_z_bound, upper_z_bound);
	return GR_OK;
}

// swap_buffers presents to this window and rectangle instead of the whole
// buffers' window until destroy_buffers.
GENRESULT RenderPipeline9::set_window(HWND wnd, int x, int y, int w, int h)
{
	CHECK_DEVICE_LIFETIME();

	window = wnd;
	window_x = x;
	window_y = y;
	window_width = w;
	window_height = h;
	return GR_OK;
}

GENRESULT RenderPipeline9::get_window(HWND* out_hwnd, int* out_x, int* out_y, int* out_w, int* out_h)
{
	CHECK_DEVICE_LIFETIME();

	RECT rect;
	get_window_rect(*out_hwnd, rect);
	*out_x = rect.left;
	*out_y = rect.top;	// (the shipped DLL returns the right edge here)
	*out_w = rect.right - rect.left;
	*out_h = rect.bottom - rect.top;
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Transforms
//--------------------------------------------------------------------------//

// With viewspace lights the world transform carries the whole modelview and
// the view is the identity; without them the view holds the camera. The z
// mirror into Direct3D's left handed space goes into the view when the view is
// the camera (and when it is the identity without viewspace lights), into the
// world transform otherwise.
bool RenderPipeline9::is_view_flipped(void) const
{
	return pipeline_states[RP_VIEWSPACE_LIGHTS].value == 0;
}

void RenderPipeline9::set_transform(CACHED_MATRIX& matrix, const Transform& transform, bool flip)
{
	D3DMATRIX value;
	if (flip)
	{
		Transform2D3D(value, z_mirror() * transform);
	}
	else
	{
		Transform2D3D(value, transform);
	}
	matrix.set(value);
}

void RenderPipeline9::get_transform(const CACHED_MATRIX& matrix, Transform& transform, bool flip) const
{
	D3D2Transform(matrix.value, transform);
	if (flip)
	{
		transform = z_mirror() * transform;
	}
}

// The transforms of a new device: the identity, mirrored as described above.
void RenderPipeline9::init_hw_transforms(void)
{
	const bool flip = is_view_flipped();
	set_transform(curr_hw_view, Transform(), flip);
	set_transform(curr_hw_world, Transform(), !flip);
	curr_hw_projection.set_identity();

	curr_hw_view.update(direct3d_device, D3DTS_VIEW);
	curr_hw_world.update(direct3d_device, D3DTS_WORLD);
	curr_hw_projection.update(direct3d_device, D3DTS_PROJECTION);
}

GENRESULT RenderPipeline9::set_world(const Transform& world)
{
	CHECK_DEVICE_LIFETIME();

	set_transform(curr_hw_world, world, false);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_world(Transform& world)
{
	CHECK_DEVICE_LIFETIME();

	get_transform(curr_hw_world, world, false);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_view(const Transform& view)
{
	CHECK_DEVICE_LIFETIME();

	set_transform(curr_hw_view, view, true);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_view(Transform& view)
{
	CHECK_DEVICE_LIFETIME();

	get_transform(curr_hw_view, view, true);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_modelview(const Transform& modelview)
{
	CHECK_DEVICE_LIFETIME();

	const bool flip = is_view_flipped();
	set_transform(curr_hw_world, modelview, !flip);
	set_transform(curr_hw_view, Transform(), flip);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_modelview(Transform& modelview)
{
	CHECK_DEVICE_LIFETIME();

	const bool flip = is_view_flipped();
	Transform view(false);
	Transform world(false);
	get_transform(curr_hw_world, world, !flip);
	get_transform(curr_hw_view, view, flip);
	modelview = view * world;
	return GR_OK;
}

GENRESULT RenderPipeline9::set_projection(const Matrix4& projection)
{
	CHECK_DEVICE_LIFETIME();

	D3DMATRIX value;
	Matrix2D3D(value, projection);
	curr_hw_projection.set(value);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_projection(Matrix4& projection)
{
	CHECK_DEVICE_LIFETIME();

	D3D2Matrix(curr_hw_projection.value, projection);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_lookat(float eyex, float eyey, float eyez, float centerx, float centery, float centerz, float upx, float upy, float upz)
{
	CHECK_DEVICE_LIFETIME();

	Vector target(centerx, centery, centerz);
	Vector pcam(eyex, eyey, eyez);
	Vector look = target - pcam;
	look.normalize();

	Vector k = -look;	// the camera's -z axis looks along `look`
	Vector j(upx, upy, upz);

	Vector i = cross_product(j, k);
	i.normalize();
	j = cross_product(k, i);
	j.normalize();

	Matrix cam2world(i, j, k);
	Matrix world2cam = cam2world.get_transpose();
	Vector xlat = -(world2cam * pcam);	// the camera position in the camera's frame
	Transform modelview(world2cam, xlat);

	const bool flip = is_view_flipped();
	if (!flip)
	{
		set_transform(curr_hw_world, modelview, true);
		set_transform(curr_hw_view, Transform(), false);
	}
	else
	{
		set_transform(curr_hw_view, modelview, true);
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::set_ortho(float left, float right, float bottom, float top, float nearval, float farval)
{
	CHECK_DEVICE_LIFETIME();

	D3DMATRIX P = {};
	P.m[0][0] = 2.0f / (right - left);
	P.m[1][1] = 2.0f / (top - bottom);
	P.m[2][2] = 2.0f / (farval - nearval);
	P.m[3][0] = -(right + left) / (right - left);
	P.m[3][1] = -(bottom + top) / (top - bottom);
	P.m[3][2] = -nearval / (farval - nearval);
	P.m[3][3] = 1.0f;

	rp_rd_ortho(left, right, bottom, top, nearval, farval);

	curr_hw_projection.set(P);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_perspective(float fovy, float aspect, float znear, float zfar)
{
	CHECK_DEVICE_LIFETIME();

	if (znear <= 0.0f || zfar <= 0.0f || zfar == znear)
	{
		return GR_GENERIC;
	}

	const float cot_fovy = 1.0f / tan(Tdeg2rad(fovy));
	const float inv_f_n = 1.0f / (zfar - znear);

	D3DMATRIX P = {};
	P.m[0][0] = cot_fovy / aspect;
	P.m[1][1] = cot_fovy;
	P.m[2][2] = zfar * inv_f_n;
	P.m[2][3] = 1.0f;
	P.m[3][2] = -zfar * znear * inv_f_n;

	rp_rd_perspective(fovy, aspect, znear, zfar);

	curr_hw_projection.set(P);
	return GR_OK;
}

// set_world_n: the world matrix n of vertex blending (n = 0 is the world
// transform the pipeline caches).
GENRESULT RenderPipeline9::set_world_n(UNKNOWN a2, Transform* transform)
{
	CHECK_DEVICE_LIFETIME();

	D3DMATRIX value;
	Transform2D3D(value, *transform);
	return GENRESULT(direct3d_device->SetTransform(static_cast<D3DTRANSFORMSTATETYPE>(D3DTS_WORLDMATRIX(U32(a2))), &value));
}

//--------------------------------------------------------------------------//
// Lights
//--------------------------------------------------------------------------//
//
// Every light handle gets a Direct3D light index of its own while it exists.
// set_light, get_light, set_light_enable and get_light_enable work with view
// space lights whose values the client passes; add_light / update_light /
// remove_light with world space lights, whose handle is the light.

RP_LIGHT* RenderPipeline9::find_light(IRP_LIGHTHANDLE handle)
{
	auto it = lights.find(handle);
	return it != lights.end() ? &it->second : nullptr;
}

RP_LIGHT& RenderPipeline9::track_light(IRP_LIGHTHANDLE handle)
{
	if (RP_LIGHT* light = find_light(handle))
	{
		return *light;
	}

	U32 index = 0;
	while (index < light_index_used.size() && light_index_used[index])
	{
		index++;
	}
	if (index == light_index_used.size())
	{
		light_index_used.push_back(true);
	}
	else
	{
		light_index_used[index] = true;
	}

	return lights[handle] = RP_LIGHT{ index, false };
}

// The light is switched off before its index is given to another light.
void RenderPipeline9::untrack_light(IRP_LIGHTHANDLE handle)
{
	auto it = lights.find(handle);
	if (it != lights.end())
	{
		enable_light(it->second, false);
		light_index_used[it->second.index] = false;
		lights.erase(it);
	}
}

HRESULT RenderPipeline9::enable_light(RP_LIGHT& light, bool enable)
{
	HRESULT hr = S_OK;
	if (light.enabled != enable && direct3d_device)
	{
		if (SUCCEEDED(hr = direct3d_device->LightEnable(light.index, enable)))
		{
			light.enabled = enable;
		}
		else
		{
			GENERAL_WARNING(TEMPSTR("LightEnable: %s", HRESULT_TO_STRING(hr)));
		}
	}
	return hr;
}

// A spot whose inner cone is its outer cone (Theta == Phi, as some of the
// game's room lights are) makes Direct3D's falloff divide by
// cos(Theta / 2) - cos(Phi / 2) = 0. DXVK and the old drivers light it fully
// inside Phi; Windows' own drivers blow it up to white. Theta 0 with Falloff 0
// is the same hard-edged cone without the division.
HRESULT RenderPipeline9::SetDeviceLight(DWORD index, const D3DLIGHT9* values)
{
	if (values->Type != D3DLIGHT_SPOT || values->Theta < values->Phi)
	{
		return direct3d_device->SetLight(index, values);
	}

	D3DLIGHT9 light = *values;
	light.Theta = 0.0f;
	light.Falloff = 0.0f;
	return direct3d_device->SetLight(index, &light);
}

GENRESULT RenderPipeline9::set_light(IRP_LIGHTHANDLE handle, const D3DLIGHT8* light_values)
{
	CHECK_DEVICE_LIFETIME();

	const RP_LIGHT& light = track_light(handle);
	HRESULT hr = SetDeviceLight(light.index, light_values);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("set_light: %s", HRESULT_TO_STRING(hr)));
	}

	rp_rd_light(handle, light_values);
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::destroy_light(IRP_LIGHTHANDLE handle)
{
	CHECK_DEVICE_LIFETIME();

	untrack_light(handle);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_light(IRP_LIGHTHANDLE handle, D3DLIGHT8* out_light_values)
{
	CHECK_DEVICE_LIFETIME();

	const RP_LIGHT* light = find_light(handle);
	if (light == nullptr)
	{
		return GR_GENERIC;
	}
	return GENRESULT(direct3d_device->GetLight(light->index, out_light_values));
}

GENRESULT RenderPipeline9::set_light_enable(IRP_LIGHTHANDLE handle, U32 enable)
{
	CHECK_DEVICE_LIFETIME();

	return GENRESULT(enable_light(track_light(handle), enable != 0));
}

GENRESULT RenderPipeline9::get_light_enable(IRP_LIGHTHANDLE handle, U32* out_enable)
{
	CHECK_DEVICE_LIFETIME();

	const RP_LIGHT* light = find_light(handle);
	*out_enable = light != nullptr && light->enabled;
	return GR_OK;
}

GENRESULT RenderPipeline9::add_light(IRP_LIGHTHANDLE handle)
{
	CHECK_DEVICE_LIFETIME();

	const RP_LIGHT& light = track_light(handle);
	return GENRESULT(SetDeviceLight(light.index, handle));
}

GENRESULT RenderPipeline9::remove_light(IRP_LIGHTHANDLE handle)
{
	CHECK_DEVICE_LIFETIME();

	untrack_light(handle);
	return GR_OK;
}

GENRESULT RenderPipeline9::update_light(IRP_LIGHTHANDLE handle)
{
	CHECK_DEVICE_LIFETIME();

	const RP_LIGHT* light = find_light(handle);
	if (light == nullptr)
	{
		return GR_GENERIC;
	}
	return GENRESULT(SetDeviceLight(light->index, handle));
}

GENRESULT RenderPipeline9::set_material(D3DMATERIAL8* material_values)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = direct3d_device->SetMaterial(material_values);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("set_material: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	rp_rd_material(material_values);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_material(D3DMATERIAL8* out_material_values)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = direct3d_device->GetMaterial(out_material_values);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("get_material: %s", HRESULT_TO_STRING(hr)));
	}
	return GENRESULT(hr);
}

//--------------------------------------------------------------------------//
// Textures
//--------------------------------------------------------------------------//

static DX9Texture* texture_of(IRP_TEXTUREHANDLE htexture)
{
	if (htexture == nullptr || htexture == IRP_INVALID_TEXURE_HANDLE)
	{
		return nullptr;
	}
	DX9Texture* texture = reinterpret_cast<DX9Texture*>(htexture);
	return texture->is_valid() ? texture : nullptr;
}

// The stages that hold the texture lose it.
void RenderPipeline9::unbind_texture(IRP_TEXTUREHANDLE htexture)
{
	for (U32 stage = 0; stage < RP_NUM_TEXTURE_STAGES; stage++)
	{
		if (curr_hw_texture[stage].value == htexture)
		{
			curr_hw_texture[stage].set(direct3d_device, stage, nullptr);
		}
	}
}

// The Digital Anvil formats are created in the format pf_to_d3d gives them.
GENRESULT RenderPipeline9::create_texture(int width, int height, const PFenum* desiredformat, int num_lod, U32 irp_ctf_flags, IRP_TEXTUREHANDLE* out_htexture)
{
	CHECK_DEVICE_LIFETIME();

	const D3DFORMAT format = pf_to_d3d(*desiredformat);
	if (format == D3DFMT_UNKNOWN)
	{
		GENERAL_NOTICE("RenderPipeline9: create_texture: cannot find suitable texture format.\n");
		return GR_GENERIC;
	}

	IDirect3DTexture9* direct3d_texture = nullptr;
	HRESULT hr = direct3d_device->CreateTexture(width, height, num_lod, 0, format, D3DPOOL_MANAGED, &direct3d_texture, nullptr);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("create_texture: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}

	*out_htexture = reinterpret_cast<IRP_TEXTUREHANDLE>(new DX9Texture(direct3d_texture, false));
	return GR_OK;
}

GENRESULT RenderPipeline9::destroy_texture(IRP_TEXTUREHANDLE htexture)
{
	CHECK_DEVICE_LIFETIME();

	if (htexture == nullptr || htexture == IRP_INVALID_TEXURE_HANDLE)
	{
		GENERAL_WARNING("destroy_texture: invalid texture\n");
		return GR_INVALID_PARMS;
	}

	unbind_texture(htexture);
	delete reinterpret_cast<DX9Texture*>(htexture);
	return GR_OK;
}

GENRESULT RenderPipeline9::is_texture(IRP_TEXTUREHANDLE htexture)
{
	CHECK_DEVICE_LIFETIME();

	return texture_of(htexture) ? GR_OK : GR_GENERIC;
}

GENRESULT RenderPipeline9::lock_texture(IRP_TEXTUREHANDLE htexture, U32 subsurface, RPLOCKDATA* lockData)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* texture = texture_of(htexture);
	if (texture == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	IDirect3DSurface9* surface;
	HRESULT hr = texture->get_subsurface(subsurface, &surface);
	if (FAILED(hr))
	{
		return GR_GENERIC;
	}

	D3DSURFACE_DESC desc;
	D3DLOCKED_RECT locked;
	if (SUCCEEDED(hr = surface->GetDesc(&desc)) && SUCCEEDED(hr = surface->LockRect(&locked, nullptr, use_syslock ? 0 : D3DLOCK_NOSYSLOCK)))
	{
		lockData->pf = d3d_to_pf(desc.Format);
		lockData->width = desc.Width;
		lockData->height = desc.Height;
		lockData->pitch = locked.Pitch;
		lockData->pixels = locked.pBits;
	}
	else
	{
		GENERAL_WARNING(TEMPSTR("lock_texture: %s", HRESULT_TO_STRING(hr)));
	}
	surface->Release();
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::unlock_texture(IRP_TEXTUREHANDLE htexture, U32 subsurface)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* texture = texture_of(htexture);
	if (texture == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	IDirect3DSurface9* surface;
	HRESULT hr = texture->get_subsurface(subsurface, &surface);
	if (FAILED(hr))
	{
		return GR_GENERIC;
	}

	hr = surface->UnlockRect();
	surface->Release();
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::get_texture_format(IRP_TEXTUREHANDLE htexture, PFenum* out_pf)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* texture = texture_of(htexture);
	if (texture == nullptr)
	{
		GENERAL_WARNING("get_texture_format: invalid texture\n");
		return GR_INVALID_PARMS;
	}

	D3DSURFACE_DESC desc;
	if (FAILED(texture->get_desc(0, &desc)))
	{
		return GR_GENERIC;
	}

	*out_pf = d3d_to_pf(desc.Format);
	return GR_OK;
}

// A cube map reports six levels (its faces).
GENRESULT RenderPipeline9::get_texture_dim(IRP_TEXTUREHANDLE htexture, U32* out_width, U32* out_height, U32* out_num_lod)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* texture = texture_of(htexture);
	if (texture == nullptr)
	{
		GENERAL_WARNING("get_texture_dim: invalid texture\n");
		return GR_GENERIC;
	}

	D3DSURFACE_DESC desc;
	if (FAILED(texture->get_desc(0, &desc)))
	{
		return GR_GENERIC;
	}

	*out_width = desc.Width;
	*out_height = desc.Height;
	*out_num_lod = texture->cube_map ? 6 : texture->get_level_count();
	return GR_OK;
}

// Textures have no extension interfaces (the shipped DLL has none either).
GENRESULT RenderPipeline9::get_texture_interface(IRP_TEXTUREHANDLE htexture, const char* iid, void** out_iif)
{
	CHECK_DEVICE_LIFETIME();
	return GR_NOT_IMPLEMENTED;
}

// Converts the source pixels (and the separate alpha map, if any) into the
// format of the level, stretching them to its size. The levels below the top
// are only written while RP_TEXTURE_LOD is set.
GENRESULT RenderPipeline9::set_texture_level_data(IRP_TEXTUREHANDLE htexture, U32 subsurface, int src_width, int src_height, int src_stride, const PFenum* src_format, const void* src_pixel, const void* src_alpha, const RGB* src_palette)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* texture = texture_of(htexture);
	if (texture == nullptr)
	{
		GENERAL_WARNING(" set_texture_level_data: invalid texture handle passsed");
		return GR_INVALID_PARMS;
	}
	if (*src_format == PF_UNKNOWN)
	{
		GENERAL_WARNING(" set_texture_level_data: invalid src format passed");
		return GR_INVALID_PARMS;
	}

	unbind_texture(htexture);
	if (subsurface && pipeline_states[RP_TEXTURE_LOD].value == 0)
	{
		return GR_OK;
	}

	IDirect3DSurface9* surface;
	if (FAILED(texture->get_subsurface(subsurface, &surface)))
	{
		return GR_GENERIC;
	}

	D3DSURFACE_DESC desc;
	D3DLOCKED_RECT locked;
	HRESULT hr;
	if (FAILED(hr = surface->GetDesc(&desc)) || FAILED(hr = surface->LockRect(&locked, nullptr, use_syslock ? 0 : D3DLOCK_NOSYSLOCK)))
	{
		GENERAL_WARNING(TEMPSTR("set_texture_level_data: %s", HRESULT_TO_STRING(hr)));
		surface->Release();
		return GENRESULT(hr);
	}

	PixelFormat destination_format(d3d_to_pf(desc.Format));
	PixelFormat source_format(*src_format);
	if (destination_format.is_fourcc() || source_format.is_fourcc() || destination_format.num_bits() == 0)
	{
		// Compressed data is copied as it is: it has to have the format and
		// the size of the level.
		if (d3d_to_pf(desc.Format) == *src_format && U32(src_width) == desc.Width && U32(src_height) == desc.Height)
		{
			memcpy(locked.pBits, src_pixel, level_size(desc.Format, desc.Width, desc.Height));
		}
		else
		{
			GENERAL_WARNING("set_texture_level_data: compressed data of another format or size");
			hr = E_FAIL;
		}
	}
	else
	{
		mem_bitblt(locked.pBits, desc.Width, desc.Height, locked.Pitch, destination_format,
			src_pixel, src_width, src_height, src_stride, source_format, src_palette, src_alpha);
	}

	surface->UnlockRect();
	surface->Release();
	return GENRESULT(hr);
}

// Copies the whole source level into the whole destination level (the
// rectangles are not used, as in the shipped DLL), converting and stretching
// uncompressed formats; compressed levels must have the same format and size.
GENRESULT RenderPipeline9::blit_texture(IRP_TEXTUREHANDLE hDest, U32 destLevel, RECT destRect, IRP_TEXTUREHANDLE hSrc, U32 srcLevel, RECT srcRect)
{
	CHECK_DEVICE_LIFETIME();

	DX9Texture* destination = texture_of(hDest);
	DX9Texture* source = texture_of(hSrc);
	if (destination == nullptr || source == nullptr)
	{
		GENERAL_WARNING("blit_texture: invalid texture handle passsed");
		return GR_INVALID_PARMS;
	}

	IDirect3DSurface9* destination_surface;
	if (FAILED(destination->get_subsurface(destLevel, &destination_surface)))
	{
		return GR_GENERIC;
	}
	IDirect3DSurface9* source_surface;
	if (FAILED(source->get_subsurface(srcLevel, &source_surface)))
	{
		destination_surface->Release();
		return GR_GENERIC;
	}

	D3DSURFACE_DESC destination_desc, source_desc;
	D3DLOCKED_RECT destination_locked, source_locked;
	HRESULT hr;
	if (SUCCEEDED(hr = destination_surface->GetDesc(&destination_desc)) && SUCCEEDED(hr = source_surface->GetDesc(&source_desc)))
	{
		PixelFormat destination_format(d3d_to_pf(destination_desc.Format));
		PixelFormat source_format(d3d_to_pf(source_desc.Format));
		const bool compressed = destination_format.is_fourcc() || source_format.is_fourcc();
		if (destination_format.num_bits() == 0 && !compressed)
		{
			hr = E_FAIL;
		}
		else if (compressed && (destination_desc.Format != source_desc.Format || destination_desc.Width != source_desc.Width || destination_desc.Height != source_desc.Height))
		{
			hr = E_FAIL;
		}
		else if (SUCCEEDED(hr = source_surface->LockRect(&source_locked, nullptr, D3DLOCK_READONLY)))
		{
			if (SUCCEEDED(hr = destination_surface->LockRect(&destination_locked, nullptr, 0)))
			{
				if (compressed)
				{
					memcpy(destination_locked.pBits, source_locked.pBits, level_size(destination_desc.Format, destination_desc.Width, destination_desc.Height));
				}
				else
				{
					mem_bitblt(destination_locked.pBits, destination_desc.Width, destination_desc.Height, destination_locked.Pitch, destination_format,
						source_locked.pBits, source_desc.Width, source_desc.Height, source_locked.Pitch, source_format, nullptr, nullptr);
				}
				destination_surface->UnlockRect();
			}
			source_surface->UnlockRect();
		}
	}
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("blit_texture: %s", HRESULT_TO_STRING(hr)));
	}

	source_surface->Release();
	destination_surface->Release();
	return GENRESULT(hr);
}

// Render targets other than the back buffer were never implemented.
GENRESULT RenderPipeline9::set_render_target(UNKNOWN a2, UNKNOWN a3, UNKNOWN a4)
{
	CHECK_DEVICE_LIFETIME();
	return GR_NOT_IMPLEMENTED;
}

GENRESULT RenderPipeline9::get_render_target(void* a2)
{
	CHECK_DEVICE_LIFETIME();
	return GR_NOT_IMPLEMENTED;
}

//--------------------------------------------------------------------------//
// Scenes and states
//--------------------------------------------------------------------------//

GENRESULT RenderPipeline9::begin_scene(void)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = direct3d_device->BeginScene();
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("begin_scene: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::end_scene(void)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = direct3d_device->EndScene();
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("end_scene: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

// Every render state of the table to its run time default.
void RenderPipeline9::reset_render_states(void)
{
	for (const auto& [state, info] : render_state_info)
	{
		if (info.is_valid())
		{
			apply_render_state(static_cast<D3DRENDERSTATETYPE>(info.enum_value), info.rt_default_value);
		}
	}
}

// The stages up to RP_BROKEN_MULTITEXTURE: no texture, the identity texture
// transform and every texture stage state of the table at its compile time
// default.
void RenderPipeline9::reset_texture_stage_states(void)
{
	const U32 last_stage = (std::min<U32>)(pipeline_states[RP_BROKEN_MULTITEXTURE].value, RP_NUM_TEXTURE_STAGES - 1);
	for (U32 stage = 0; stage <= last_stage; stage++)
	{
		curr_hw_texture[stage].set(direct3d_device, stage, nullptr);

		curr_hw_texture_matrix[stage].set_identity();
		curr_hw_texture_matrix[stage].update(direct3d_device, static_cast<D3DTRANSFORMSTATETYPE>(D3DTS_TEXTURE0 + stage));

		for (const auto& [state, info] : texture_stage_state_info[stage])
		{
			if (info.is_valid())
			{
				apply_texture_stage_state(stage, static_cast<D3DTEXTURESTAGESTATETYPE>(info.enum_value), info.ct_default_value);
			}
		}
	}
}

GENRESULT RenderPipeline9::reset_render_states_to_defaults(void)
{
	CHECK_BUFFERS();

	reset_render_states();
	reset_texture_stage_states();
	return GR_OK;
}

// The Direct3D 8 render states Direct3D 9 dropped: line patterns and
// ZVISIBLE (which Direct3D 8 did not support either) are only kept,
// EDGEANTIALIAS is D3DRS_ANTIALIASEDLINEENABLE, ZBIAS a D3DRS_DEPTHBIAS of
// ZBIAS_SCALE per step, SOFTWAREVERTEXPROCESSING the software vertex
// processing of a mixed device (kept on the others, as Direct3D 8 ignored it
// there), PATCHSEGMENTS the N-patch mode.
HRESULT RenderPipeline9::apply_render_state(D3DRENDERSTATETYPE state, U32 value)
{
	switch (U32(state))
	{
	case D3DRS_LINEPATTERN:
		line_pattern = value;
		return S_OK;
	case D3DRS_ZVISIBLE:
		z_visible = value;
		return S_OK;
	case D3DRS_EDGEANTIALIAS:
		return direct3d_device->SetRenderState(D3DRS_ANTIALIASEDLINEENABLE, value);
	case D3DRS_ZBIAS:
		z_bias = value;
		return direct3d_device->SetRenderState(D3DRS_DEPTHBIAS, coerce_cast<U32>(float(value) * ZBIAS_SCALE));
	case D3DRS_SOFTWAREVERTEXPROCESSING:
		software_vertex_processing = value;
		if (direct3d_behavior_flags & D3DCREATE_MIXED_VERTEXPROCESSING)
		{
			return direct3d_device->SetSoftwareVertexProcessing(value != 0);
		}
		return S_OK;
	case D3DRS_PATCHSEGMENTS:
		patch_segments = value;
		return direct3d_device->SetNPatchMode(coerce_cast<float>(value));
	default:
		return direct3d_device->SetRenderState(state, value);
	}
}

HRESULT RenderPipeline9::read_render_state(D3DRENDERSTATETYPE state, U32* out_value)
{
	switch (U32(state))
	{
	case D3DRS_LINEPATTERN:
		*out_value = line_pattern;
		return S_OK;
	case D3DRS_ZVISIBLE:
		*out_value = z_visible;
		return S_OK;
	case D3DRS_EDGEANTIALIAS:
		return direct3d_device->GetRenderState(D3DRS_ANTIALIASEDLINEENABLE, reinterpret_cast<DWORD*>(out_value));
	case D3DRS_ZBIAS:
		*out_value = z_bias;
		return S_OK;
	case D3DRS_SOFTWAREVERTEXPROCESSING:
		*out_value = (direct3d_behavior_flags & D3DCREATE_MIXED_VERTEXPROCESSING) ? direct3d_device->GetSoftwareVertexProcessing() : software_vertex_processing;
		return S_OK;
	case D3DRS_PATCHSEGMENTS:
		*out_value = patch_segments;
		return S_OK;
	default:
		return direct3d_device->GetRenderState(state, reinterpret_cast<DWORD*>(out_value));
	}
}

GENRESULT RenderPipeline9::set_render_state(D3DRENDERSTATETYPE state, U32 value)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = apply_render_state(state, value);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("SetRenderState: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}

	// The stream has to be selected again for the other kind of vertex processing.
	if (state == D3DRS_SOFTWAREVERTEXPROCESSING)
	{
		curr_hw_geometry.reset();
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::get_render_state(D3DRENDERSTATETYPE state, U32* value)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = read_render_state(state, value);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("GetRenderState: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

// The sampler state of a Direct3D 8 texture stage state (false: a texture
// stage state of Direct3D 9 too).
static bool sampler_state_of(D3DTEXTURESTAGESTATETYPE state, D3DSAMPLERSTATETYPE* out_sampler_state)
{
	switch (U32(state))
	{
	case D3DTSS_ADDRESSU: *out_sampler_state = D3DSAMP_ADDRESSU; return true;
	case D3DTSS_ADDRESSV: *out_sampler_state = D3DSAMP_ADDRESSV; return true;
	case D3DTSS_ADDRESSW: *out_sampler_state = D3DSAMP_ADDRESSW; return true;
	case D3DTSS_BORDERCOLOR: *out_sampler_state = D3DSAMP_BORDERCOLOR; return true;
	case D3DTSS_MAGFILTER: *out_sampler_state = D3DSAMP_MAGFILTER; return true;
	case D3DTSS_MINFILTER: *out_sampler_state = D3DSAMP_MINFILTER; return true;
	case D3DTSS_MIPFILTER: *out_sampler_state = D3DSAMP_MIPFILTER; return true;
	case D3DTSS_MIPMAPLODBIAS: *out_sampler_state = D3DSAMP_MIPMAPLODBIAS; return true;
	case D3DTSS_MAXMIPLEVEL: *out_sampler_state = D3DSAMP_MAXMIPLEVEL; return true;
	case D3DTSS_MAXANISOTROPY: *out_sampler_state = D3DSAMP_MAXANISOTROPY; return true;
	default: return false;
	}
}

// The addressing and filter states of a stage are the sampler states of the
// sampler of the same number (with the same values).
HRESULT RenderPipeline9::apply_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32 value)
{
	D3DSAMPLERSTATETYPE sampler_state;
	if (sampler_state_of(state, &sampler_state))
	{
		return direct3d_device->SetSamplerState(stage, sampler_state, value);
	}
	return direct3d_device->SetTextureStageState(stage, state, value);
}

HRESULT RenderPipeline9::read_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32* out_value)
{
	D3DSAMPLERSTATETYPE sampler_state;
	if (sampler_state_of(state, &sampler_state))
	{
		return direct3d_device->GetSamplerState(stage, sampler_state, reinterpret_cast<DWORD*>(out_value));
	}
	return direct3d_device->GetTextureStageState(stage, state, reinterpret_cast<DWORD*>(out_value));
}

GENRESULT RenderPipeline9::set_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32 value)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = apply_texture_stage_state(stage, state, value);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("SetTextureStageState: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::get_texture_stage_state(U32 stage, D3DTEXTURESTAGESTATETYPE state, U32* value)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = read_texture_stage_state(stage, state, value);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("GetTextureStageState: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::set_texture_stage_transform(U32 stage, Matrix4 const& mat4)
{
	CHECK_DEVICE_LIFETIME();
	if (stage >= RP_NUM_TEXTURE_STAGES)
	{
		return GR_INVALID_PARMS;
	}

	D3DMATRIX value;
	Matrix2D3D(value, mat4);
	curr_hw_texture_matrix[stage].set(value);

	HRESULT hr = curr_hw_texture_matrix[stage].update(direct3d_device, static_cast<D3DTRANSFORMSTATETYPE>(D3DTS_TEXTURE0 + stage));
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("SetTransform: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::get_texture_stage_transform(U32 stage, Matrix4& out_mat4)
{
	CHECK_DEVICE_LIFETIME();
	if (stage >= RP_NUM_TEXTURE_STAGES)
	{
		return GR_INVALID_PARMS;
	}

	D3D2Matrix(curr_hw_texture_matrix[stage].value, out_mat4);
	return GR_OK;
}

bool RenderPipeline9::texturing_enabled(void) const
{
	return pipeline_states[RP_TEXTURE].value != 0;
}

// Without RP_TEXTURE the stages keep no textures.
GENRESULT RenderPipeline9::set_texture_stage_texture(U32 stage, IRP_TEXTUREHANDLE htexture)
{
	CHECK_DEVICE_LIFETIME();
	if (stage >= RP_NUM_TEXTURE_STAGES)
	{
		return GR_INVALID_PARMS;
	}

	if (!texturing_enabled())
	{
		return GR_OK;
	}
	return SUCCEEDED(curr_hw_texture[stage].set(direct3d_device, stage, htexture)) ? GR_OK : GR_GENERIC;
}

GENRESULT RenderPipeline9::get_texture_stage_texture(U32 stage, IRP_TEXTUREHANDLE* out_htexture)
{
	CHECK_DEVICE_LIFETIME();
	if (stage >= RP_NUM_TEXTURE_STAGES)
	{
		return GR_INVALID_PARMS;
	}

	*out_htexture = texturing_enabled() ? curr_hw_texture[stage].value : nullptr;
	return GR_OK;
}

// Whether the device can draw with the current states in one pass: the stage
// after the last one used must be disabled, and with RP_BROKEN_MOD2X no
// enabled stage may modulate 2x.
GENRESULT RenderPipeline9::verify_state(void)
{
	CHECK_DEVICE_LIFETIME();

	const U32 last_stage = (std::min<U32>)(pipeline_states[RP_BROKEN_MULTITEXTURE].value, RP_NUM_TEXTURE_STAGES - 1);
	U32 vertex_format = D3DFVF_XYZ | D3DFVF_NORMAL | D3DFVF_DIFFUSE;
	vertex_format |= last_stage == 1 ? D3DFVF_TEX1 : D3DFVF_TEX2;
	curr_hw_geometry.set_vertex_buffer(nullptr, vertex_format);
	flush_hw_state();

	DWORD passes = 0;
	GENRESULT gr = GENRESULT(direct3d_device->ValidateDevice(&passes));
	if (gr >= GR_OK)
	{
		if (passes == 0)
		{
			gr = GENRESULT(E_FAIL);
		}

		DWORD operation;
		direct3d_device->GetTextureStageState(last_stage, D3DTSS_COLOROP, &operation);
		if (operation != D3DTOP_DISABLE)
		{
			return GR_GENERIC;
		}
		direct3d_device->GetTextureStageState(last_stage, D3DTSS_ALPHAOP, &operation);
		if (operation != D3DTOP_DISABLE)
		{
			return GR_GENERIC;
		}

		if (pipeline_states[RP_BROKEN_MOD2X].value)
		{
			for (U32 stage = 0; stage <= last_stage; stage++)
			{
				direct3d_device->GetTextureStageState(stage, D3DTSS_COLOROP, &operation);
				if (operation == D3DTOP_DISABLE)
				{
					break;
				}
				if (operation == D3DTOP_MODULATE2X)
				{
					return GR_GENERIC;
				}
			}
		}
	}

	curr_hw_geometry.reset();
	return gr;
}

//--------------------------------------------------------------------------//
// Drawing
//--------------------------------------------------------------------------//

// Writes the transforms and the vertex / index buffer selection to the device.
void RenderPipeline9::flush_hw_state(void)
{
	curr_hw_geometry.flush(direct3d_device);
	curr_hw_projection.update(direct3d_device, D3DTS_PROJECTION);
	curr_hw_view.update(direct3d_device, D3DTS_VIEW);
	curr_hw_world.update(direct3d_device, D3DTS_WORLD);
}

GENRESULT RenderPipeline9::draw_primitive(D3DPRIMITIVETYPE type, U32 vertex_format, const void* verts, U32 num_verts, U32 flags)
{
	CHECK_DEVICE_LIFETIME();

	if (!verts || !num_verts)
	{
		return GR_INVALID_PARMS;
	}

	const U32 primitive_count = GetPrimCount(type, num_verts);
	if (primitive_count == 0)
	{
		return GR_GENERIC;
	}

	curr_hw_geometry.set_vertex_buffer(nullptr, vertex_format);
	flush_hw_state();

	HRESULT hr = direct3d_device->DrawPrimitiveUP(type, primitive_count, verts, fvf_vertex_size(vertex_format));
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("draw_primitive: %s", HRESULT_TO_STRING(hr)));
	}

	rp_rd_dp(type, vertex_format, verts, num_verts, flags);

	// A draw from memory leaves no stream selected.
	curr_hw_geometry.reset();
	return SUCCEEDED(hr) ? GR_OK : GR_GENERIC;
}

GENRESULT RenderPipeline9::draw_indexed_primitive(D3DPRIMITIVETYPE type, U32 vertex_format, const void* verts, U32 num_verts, const U16* indices, U32 num_indices, U32 flags)
{
	CHECK_DEVICE_LIFETIME();

	if (!verts || !num_verts || !indices || !num_indices)
	{
		return GR_INVALID_PARMS;
	}

	const U32 primitive_count = GetPrimCount(type, num_indices);
	if (primitive_count == 0)
	{
		return GR_GENERIC;
	}

	curr_hw_geometry.set_vertex_buffer(nullptr, vertex_format);
	flush_hw_state();

	HRESULT hr = direct3d_device->DrawIndexedPrimitiveUP(type, 0, num_verts, primitive_count, indices, D3DFMT_INDEX16, verts, fvf_vertex_size(vertex_format));
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("draw_indexed_primitive: %s", HRESULT_TO_STRING(hr)));
	}

	rp_rd_dip(type, vertex_format, verts, num_verts, indices, num_indices, flags);

	// A draw from memory leaves no stream or indices selected.
	curr_hw_geometry.reset();
	return SUCCEEDED(hr) ? GR_OK : GR_GENERIC;
}

GENRESULT RenderPipeline9::draw_primitive_vb(D3DPRIMITIVETYPE type, IRP_VERTEXBUFFERHANDLE vb_handle, U32 start_vert, U32 num_verts, U32 flags)
{
	CHECK_DEVICE_LIFETIME();

	if (!vb_handle || !num_verts)
	{
		return GR_INVALID_PARMS;
	}

	const U32 primitive_count = GetPrimCount(type, num_verts);
	if (primitive_count == 0)
	{
		return GR_GENERIC;
	}

	curr_hw_geometry.set_vertex_buffer(vb_handle, 0);
	flush_hw_state();

	HRESULT hr = direct3d_device->DrawPrimitive(type, start_vert, primitive_count);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("draw_primitive_vb: %s", HRESULT_TO_STRING(hr)));
	}

	rp_rd_dp_vb(type, vb_handle, start_vert, num_verts, flags);
	return SUCCEEDED(hr) ? GR_OK : GR_GENERIC;
}

// The indices go into the scratch index buffer; start_vert is the base vertex.
GENRESULT RenderPipeline9::draw_indexed_primitive_vb(D3DPRIMITIVETYPE type, IRP_VERTEXBUFFERHANDLE vb_handle, U32 start_vert, U32 num_verts, const U16* indices, U32 num_indices, U32 flags)
{
	CHECK_DEVICE_LIFETIME();

	if (!vb_handle || !num_verts || !indices || !num_indices)
	{
		return GR_INVALID_PARMS;
	}

	const U32 primitive_count = GetPrimCount(type, num_indices);
	if (primitive_count == 0)
	{
		return GR_GENERIC;
	}

	U32 start_index = 0;
	HRESULT hr = scratch_ib.copy_indices(0, indices, num_indices, &start_index, use_syslock);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("copy_indices: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	curr_hw_geometry.set_vertex_buffer(vb_handle, 0);
	curr_hw_geometry.set_index_buffer(&scratch_ib, start_vert);
	flush_hw_state();

	hr = direct3d_device->DrawIndexedPrimitive(type, curr_hw_geometry.base_vertex_index, 0, num_verts, start_index, primitive_count);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("draw_indexed_primitive_vb: %s", HRESULT_TO_STRING(hr)));
	}

	rp_rd_dip_vb(type, vb_handle, start_vert, num_verts, indices, num_indices, flags);
	return SUCCEEDED(hr) ? GR_OK : GR_GENERIC;
}

// IRPDraw: draws with the vertex and index buffers select_vb / select_ib chose.
HRESULT RenderPipeline9::draw_indexed_primitive(D3DPRIMITIVETYPE type, U32 min_index, U32 num_verts, U32 start_index, U32 count)
{
	CHECK_DEVICE_LIFETIME();

	HRESULT hr = E_FAIL;
	const U32 primitive_count = GetPrimCount(type, count);
	if (primitive_count > 0)
	{
		flush_hw_state();
		if (FAILED(hr = direct3d_device->DrawIndexedPrimitive(type, curr_hw_geometry.base_vertex_index, min_index, num_verts, start_index, primitive_count)))
		{
			GENERAL_WARNING(TEMPSTR("draw_indexed_primitive: %s", HRESULT_TO_STRING(hr)));
		}
	}
	return hr;
}

//--------------------------------------------------------------------------//
// Vertex buffer manager
//--------------------------------------------------------------------------//
//
// The manager hands out dynamic vertex buffers to fill and draw at once:
// acquire_vertex_buffer locks room in a free buffer whose format has at least
// the items asked for (it makes a new one when none fits), release_vertex_buffer
// unlocks it and makes it free again.

GENRESULT RenderPipeline9::initialize(UNKNOWN, UNKNOWN, UNKNOWN, UNKNOWN)
{
	return GR_OK;
}

GENRESULT RenderPipeline9::cleanup()
{
	curr_hw_geometry.reset();
	copy_vertices_buffer.dispose();

	for (auto& [handle, vertex_buffer] : managed_vbs)
	{
		IRP_VERTEXBUFFERHANDLE destroyed = handle;
		destroy_vb(destroyed);
	}
	managed_vbs.clear();
	available_vbs.clear();

	return GR_OK;
}

GENRESULT RenderPipeline9::acquire_vertex_buffer(D3DFORMAT vertex_format, U32 num_verts, VertexBufferAcquire* out_vbmem)
{
	CHECK_DEVICE_LIFETIME();

	const U32 items = vertex_format & ~D3DFVF_TEXCOUNT_MASK;
	const U32 texcoords = vertex_format & D3DFVF_TEXCOUNT_MASK;

	for (auto it = available_vbs.begin(); it != available_vbs.end(); ++it)
	{
		IVBM_VERTEXBUFFER* vb = *it;
		if ((vb->vertex_format & ~D3DFVF_TEXCOUNT_MASK & items) == items
			&& (vb->vertex_format & D3DFVF_TEXCOUNT_MASK) == texcoords
			&& vb->num_verts >= num_verts)
		{
			U32 start = 0;
			void* data;
			if (FAILED(lock_vb(vb->handle, &start, data, num_verts)))
			{
				continue;
			}

			out_vbmem->vertex_buffer = vb->handle;
			out_vbmem->vertex_format = vb->vertex_format;
			out_vbmem->lock_offset = start;
			out_vbmem->lockptr = data;

			curr_hw_geometry.set_vertex_buffer(vb->handle, 0);
			available_vbs.erase(it);
			return GR_OK;
		}
	}

	// No free buffer fits (or none could be locked): make a new one, its size
	// rounded up to 1024 vertices so that small buffers are not made again
	// and again.
	constexpr U32 granularity = 1024;
	IVBM_VERTEXBUFFER new_vb;
	new_vb.vertex_format = vertex_format;
	new_vb.num_verts = (std::max)(granularity, (num_verts + granularity - 1) / granularity * granularity);

	GENRESULT gr = create_vb(vertex_format, new_vb.num_verts, &new_vb.handle, IRP_VBF_READ);
	if (FAILED(gr))
	{
		GENERAL_WARNING("acquire_vertex_buffer: create_vb failed");
		return gr;
	}

	U32 start = 0;
	if (FAILED(gr = lock_vb(new_vb.handle, &start, out_vbmem->lockptr, num_verts)))
	{
		GENERAL_WARNING("acquire_vertex_buffer: lock_vb failed");
		destroy_vb(new_vb.handle);
		return gr;
	}

	out_vbmem->vertex_buffer = new_vb.handle;
	out_vbmem->vertex_format = vertex_format;
	out_vbmem->lock_offset = start;

	curr_hw_geometry.set_vertex_buffer(new_vb.handle, 0);
	managed_vbs[new_vb.handle] = new_vb;
	GENERAL_NOTICE(TEMPSTR("acquire_vertex_buffer: %u managed vertex buffers", U32(managed_vbs.size())));
	return GR_OK;
}

GENRESULT RenderPipeline9::release_vertex_buffer(VertexBufferAcquire* locked_vbmem)
{
	if (locked_vbmem->vertex_buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	locked_vbmem->lockptr = nullptr;

	IRP_VERTEXBUFFERHANDLE vb_handle = locked_vbmem->vertex_buffer;
	HRESULT hr = reinterpret_cast<DX9VertexBuffer*>(vb_handle)->unlock_vb();
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("release_vertex_buffer: %s", HRESULT_TO_STRING(hr)));
	}

	auto it = managed_vbs.find(vb_handle);
	if (it != managed_vbs.end())
	{
		available_vbs.push_back(&it->second);
	}
	return SUCCEEDED(hr) ? GR_OK : GR_GENERIC;
}

// Not implemented in the shipped DLL either.
GENRESULT RenderPipeline9::IVertexBufferManager_Unknown1C()
{
	return GR_NOT_IMPLEMENTED;
}

GENRESULT RenderPipeline9::copy_vertex_data(void* dst_buffer, U32 dst_vertex_format, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices)
{
	::copy_vertex_data(dst_buffer, dst_vertex_format, src_vb_desc, start_vertex, num_vertices);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Index buffers
//--------------------------------------------------------------------------//

// IRP_INVALID_IB_HANDLE stands for the scratch index buffer.
DX9IndexBuffer* RenderPipeline9::index_buffer_of(IRP_INDEXBUFFERHANDLE ib_handle)
{
	if (ib_handle == IRP_INVALID_IB_HANDLE)
	{
		return &scratch_ib;
	}
	return reinterpret_cast<DX9IndexBuffer*>(ib_handle);
}

GENRESULT RenderPipeline9::create_index_buffer(U32 num_indices, IRP_INDEXBUFFERHANDLE* out_ib_handle, U8 irp_ibf_flags)
{
	CHECK_DEVICE_LIFETIME();

	DWORD usage = 0;
	if (irp_ibf_flags & IRP_IBF_READ)
	{
		usage |= D3DUSAGE_DYNAMIC;
	}
	if (irp_ibf_flags & IRP_IBF_SOFTWAREPROCESSING)
	{
		usage |= D3DUSAGE_SOFTWAREPROCESSING;
	}

	DX9IndexBuffer* index_buffer = new DX9IndexBuffer(usage);
	index_buffers.insert(index_buffer);

	IRP_INDEXBUFFERHANDLE ib_handle = reinterpret_cast<IRP_INDEXBUFFERHANDLE>(index_buffer);
	HRESULT hr = create_ib(ib_handle, num_indices);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("create_ib: %s", HRESULT_TO_STRING(hr)));
		destroy_index_buffer(&ib_handle);
		return GR_GENERIC;
	}

	*out_ib_handle = ib_handle;
	return GR_OK;
}

GENRESULT RenderPipeline9::destroy_index_buffer(IRP_INDEXBUFFERHANDLE* ib_handle)
{
	CHECK_DEVICE_LIFETIME();

	DX9IndexBuffer* index_buffer = reinterpret_cast<DX9IndexBuffer*>(*ib_handle);
	if (*ib_handle == IRP_INVALID_IB_HANDLE || index_buffer == nullptr)
	{
		return GR_GENERIC;
	}

	*ib_handle = nullptr;
	if (index_buffer == curr_hw_geometry.current_index_buffer)
	{
		curr_hw_geometry.set_index_buffer(nullptr, 0);
	}
	if (index_buffers.erase(index_buffer))
	{
		delete index_buffer;
	}
	return GR_OK;
}

// Creates the Direct3D buffer of the handle (again, with another size).
HRESULT RenderPipeline9::create_ib(IRP_INDEXBUFFERHANDLE ib_handle, U32 num_indices)
{
	CHECK_DEVICE_LIFETIME();

	if (ib_handle == IRP_INVALID_IB_HANDLE || ib_handle == nullptr)
	{
		return E_FAIL;
	}

	DX9IndexBuffer* index_buffer = reinterpret_cast<DX9IndexBuffer*>(ib_handle);
	if (index_buffer == curr_hw_geometry.current_index_buffer)
	{
		curr_hw_geometry.set_index_buffer(nullptr, 0);
	}
	return index_buffer->create_ib(direct3d_device, num_indices);
}

GENRESULT RenderPipeline9::copy_indices(IRP_INDEXBUFFERHANDLE ib_handle, U32* start_index, U16 const* indices, U32 num_indices)
{
	CHECK_DEVICE_LIFETIME();

	DX9IndexBuffer* index_buffer = index_buffer_of(ib_handle);
	if (index_buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	U32 start = 0;
	HRESULT hr = index_buffer->copy_indices(start_index ? *start_index : 0, indices, num_indices, &start, use_syslock);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("copy_indices: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	if (start_index)
	{
		*start_index = start;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::lock_ib(IRP_INDEXBUFFERHANDLE ib_handle, U32* start_index, void*& out_data, U32 num_indices)
{
	CHECK_DEVICE_LIFETIME();

	DX9IndexBuffer* index_buffer = index_buffer_of(ib_handle);
	if (index_buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	HRESULT hr = index_buffer->lock_ib(start_index ? *start_index : 0, num_indices, out_data, start_index, use_syslock);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("ib_lock: %s", HRESULT_TO_STRING(hr)));
	}
	return GENRESULT(hr);
}

GENRESULT RenderPipeline9::unlock_ib(IRP_INDEXBUFFERHANDLE ib_handle)
{
	CHECK_DEVICE_LIFETIME();

	DX9IndexBuffer* index_buffer = index_buffer_of(ib_handle);
	if (index_buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}
	return GENRESULT(index_buffer->unlock_ib());
}

// No handle selects no index buffer. Fails unless a buffer is selected: the
// clients build their buffer when selecting it fails.
GENRESULT RenderPipeline9::select_ib(IRP_INDEXBUFFERHANDLE ib_handle, U32 base_index, UNKNOWN a4, UNKNOWN a5)
{
	CHECK_DEVICE_LIFETIME();

	if (ib_handle == nullptr)
	{
		curr_hw_geometry.set_index_buffer(nullptr, 0);
		return GR_GENERIC;
	}

	DX9IndexBuffer* index_buffer = index_buffer_of(ib_handle);
	if (index_buffer->buffer == nullptr)
	{
		return GR_GENERIC;
	}

	curr_hw_geometry.set_index_buffer(index_buffer, base_index);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_ib_count(IRP_INDEXBUFFERHANDLE ib_handle, U32* out_count)
{
	DX9IndexBuffer* index_buffer = index_buffer_of(ib_handle);
	if (index_buffer == nullptr || out_count == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	*out_count = index_buffer->element_count;
	return GR_OK;
}

BOOL32 RenderPipeline9::is_ib_valid(IRP_INDEXBUFFERHANDLE ib_handle)
{
	if (ib_handle == nullptr)
	{
		return FALSE;
	}
	return index_buffer_of(ib_handle)->buffer != nullptr;
}

//--------------------------------------------------------------------------//
// Vertex buffers
//--------------------------------------------------------------------------//

GENRESULT RenderPipeline9::create_vb(U32 vertex_format, U32 num_verts, IRP_VERTEXBUFFERHANDLE* out_vb_handle, U8 irp_vbf_flags)
{
	CHECK_DEVICE_LIFETIME();

	DWORD usage = 0;
	if (irp_vbf_flags & IRP_VBF_READ)
	{
		usage |= D3DUSAGE_DYNAMIC;
	}
	if (irp_vbf_flags & IRP_VBF_SOFTWAREPROCESSING)
	{
		usage |= D3DUSAGE_SOFTWAREPROCESSING;
	}

	DX9VertexBuffer* vertex_buffer = new DX9VertexBuffer(usage);
	vertex_buffers.insert(vertex_buffer);

	IRP_VERTEXBUFFERHANDLE vb_handle = reinterpret_cast<IRP_VERTEXBUFFERHANDLE>(vertex_buffer);
	GENRESULT gr = ressize_vb(vb_handle, vertex_format, num_verts);
	if (FAILED(gr))
	{
		destroy_vb(vb_handle);
		return gr;
	}

	*out_vb_handle = vb_handle;
	return GR_OK;
}

GENRESULT RenderPipeline9::destroy_vb(IRP_VERTEXBUFFERHANDLE& vb_handle)
{
	CHECK_DEVICE_LIFETIME();

	DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(vb_handle);
	if (vb_handle == IRP_INVALID_VB_HANDLE || vertex_buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	vb_handle = nullptr;
	if (vertex_buffer == reinterpret_cast<DX9VertexBuffer*>(curr_hw_geometry.current_vertex_buffer))
	{
		curr_hw_geometry.reset();
	}
	if (vertex_buffers.erase(vertex_buffer))
	{
		delete vertex_buffer;
	}
	return GR_OK;
}

// Creates the Direct3D buffer of the handle (again, with another format or size).
GENRESULT RenderPipeline9::ressize_vb(IRP_VERTEXBUFFERHANDLE vb_handle, U32 format, U32 num_verts)
{
	CHECK_DEVICE_LIFETIME();

	if (vb_handle == IRP_INVALID_VB_HANDLE || vb_handle == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(vb_handle);
	if (vertex_buffer == reinterpret_cast<DX9VertexBuffer*>(curr_hw_geometry.current_vertex_buffer))
	{
		curr_hw_geometry.reset();
	}

	HRESULT hr = vertex_buffer->create_vb(direct3d_device, format, num_verts);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("ressize_vb: couldnt resize vb (err:%s)", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

// Writes vertices [start_vertex, start_vertex + num_vertices) of src_vb_desc
// at *offset of the buffer (IRP_INVALID_VB_HANDLE: a buffer of the pipeline's
// own, which the interface layer fills without a buffer of its own) and
// selects it.
GENRESULT RenderPipeline9::copy_vertices(IRP_VERTEXBUFFERHANDLE vb_handle, U32* offset, VertexBufferDesc* src_vb_desc, U32 start_vertex, U32 num_vertices)
{
	CHECK_DEVICE_LIFETIME();

	if (vb_handle == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	if (vb_handle == IRP_INVALID_VB_HANDLE)
	{
		copy_vertices_buffer.create_vb(direct3d_device, src_vb_desc->vertex_format, (std::max)(copy_vertices_buffer.element_count, num_vertices));
		vb_handle = reinterpret_cast<IRP_VERTEXBUFFERHANDLE>(&copy_vertices_buffer);
		curr_hw_geometry.set_vertex_buffer(vb_handle, 0);
	}

	DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(vb_handle);
	if (vertex_buffer->buffer == nullptr)
	{
		return GR_INVALID_PARMS;
	}

	const U32 stride = fvf_vertex_size(vertex_buffer->vertex_format);
	U32 start = offset ? *offset : 0;

	U8* data;
	const bool already_locked = vertex_buffer->lockptr != nullptr;
	if (already_locked)
	{
		data = vertex_buffer->lockptr + start * stride;
	}
	else
	{
		void* locked;
		HRESULT hr = vertex_buffer->lock_vb(start, num_vertices, locked, &start, use_syslock);
		if (FAILED(hr))
		{
			GENERAL_WARNING(TEMPSTR("copy_vertices: %s", HRESULT_TO_STRING(hr)));
			return GR_GENERIC;
		}
		data = static_cast<U8*>(locked);
	}

	// The copy addresses the vertices by their number in the source.
	::copy_vertex_data(data - start_vertex * stride, vertex_buffer->vertex_format, src_vb_desc, start_vertex, num_vertices);

	if (!already_locked)
	{
		vertex_buffer->unlock_vb();
	}
	if (offset)
	{
		*offset = start;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::lock_vb(IRP_VERTEXBUFFERHANDLE vb_handle, U32* start_index, void*& out_data, U32 num_verts)
{
	CHECK_DEVICE_LIFETIME();

	if (vb_handle == nullptr || vb_handle == IRP_INVALID_VB_HANDLE)
	{
		return GR_INVALID_PARMS;
	}

	DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(vb_handle);
	HRESULT hr = vertex_buffer->lock_vb(start_index ? *start_index : 0, num_verts, out_data, start_index, use_syslock);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("vb_lock: %s", HRESULT_TO_STRING(hr)));
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::unlock_vb(IRP_VERTEXBUFFERHANDLE vb_handle)
{
	CHECK_DEVICE_LIFETIME();

	if (vb_handle == nullptr || vb_handle == IRP_INVALID_VB_HANDLE)
	{
		return GR_INVALID_PARMS;
	}

	return SUCCEEDED(reinterpret_cast<DX9VertexBuffer*>(vb_handle)->unlock_vb()) ? GR_OK : GR_GENERIC;
}

// Not implemented in the shipped DLL either.
GENRESULT RenderPipeline9::RPVertexBuffer_Unknown24(UNKNOWN)
{
	return GR_NOT_IMPLEMENTED;
}

// No handle selects no vertex buffer, IRP_INVALID_VB_HANDLE the one selected.
// Fails unless a buffer is selected: the clients build their buffer when
// selecting it fails.
GENRESULT RenderPipeline9::select_vb(IRP_VERTEXBUFFERHANDLE vb_handle)
{
	CHECK_DEVICE_LIFETIME();

	if (vb_handle == nullptr)
	{
		curr_hw_geometry.reset();
		return GR_GENERIC;
	}

	if (vb_handle == IRP_INVALID_VB_HANDLE)
	{
		vb_handle = curr_hw_geometry.current_vertex_buffer;
	}
	if (!vb_handle || reinterpret_cast<DX9VertexBuffer*>(vb_handle)->buffer == nullptr)
	{
		return GR_GENERIC;
	}

	curr_hw_geometry.set_vertex_buffer(vb_handle, 0);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_vb_count(IRP_VERTEXBUFFERHANDLE vb_handle, U32* out_vertex_format, U32* out_num_verts)
{
	if (vb_handle == nullptr || vb_handle == IRP_INVALID_VB_HANDLE)
	{
		return GR_INVALID_PARMS;
	}

	DX9VertexBuffer* vertex_buffer = reinterpret_cast<DX9VertexBuffer*>(vb_handle);
	if (vertex_buffer->buffer == nullptr)
	{
		return GR_GENERIC;
	}

	if (out_vertex_format)
	{
		*out_vertex_format = vertex_buffer->vertex_format;
	}
	if (out_num_verts)
	{
		*out_num_verts = vertex_buffer->element_count;
	}
	return GR_OK;
}

BOOL32 RenderPipeline9::is_vb_valid(IRP_VERTEXBUFFERHANDLE vb_handle)
{
	if (vb_handle == IRP_INVALID_VB_HANDLE)
	{
		return TRUE;
	}
	if (vb_handle == nullptr)
	{
		return FALSE;
	}
	return reinterpret_cast<DX9VertexBuffer*>(vb_handle)->buffer != nullptr;
}

//--------------------------------------------------------------------------//
// Gamma control
//--------------------------------------------------------------------------//

GENRESULT RenderPipeline9::set_gamma_function(IGC_COMPONENT which, float display_gamma, float bias, float slope, float black_offset)
{
	CHECK_DEVICE_LIFETIME();

	if (!device_abilities[RP_A_DEVICE_GAMMA])
	{
		return GR_INTERFACE_UNSUPPORTED;
	}

	const float gamma_correction = 1.0f / display_gamma;
	D3DGAMMARAMP ramp;
	direct3d_device->GetGammaRamp(0, &ramp);
	for (U32 entry = 0; entry < 256; entry++)
	{
		const float in = entry / 255.0f;
		const float out = (std::clamp)(bias + powf(slope * in + black_offset, gamma_correction), 0.0f, 1.0f);
		const WORD value = static_cast<WORD>(out * 65535.0f);
		if (which & IGC_RED)
			ramp.red[entry] = value;
		if (which & IGC_GREEN)
			ramp.green[entry] = value;
		if (which & IGC_BLUE)
			ramp.blue[entry] = value;
	}

	direct3d_device->SetGammaRamp(0, calibrate_gamma ? D3DSGR_CALIBRATE : D3DSGR_NO_CALIBRATION, &ramp);
	return GR_OK;
}

GENRESULT RenderPipeline9::set_gamma_ramp(IGC_COMPONENT igc_component, U16* ramp)
{
	CHECK_DEVICE_LIFETIME();

	if (!device_abilities[RP_A_DEVICE_GAMMA])
	{
		return GR_INTERFACE_UNSUPPORTED;
	}

	D3DGAMMARAMP gamma;
	if (igc_component != IGC_ALL)
	{
		direct3d_device->GetGammaRamp(0, &gamma);
	}
	if (igc_component & IGC_RED)
	{
		memcpy(gamma.red, ramp, sizeof(gamma.red));
	}
	if (igc_component & IGC_GREEN)
	{
		memcpy(gamma.green, ramp, sizeof(gamma.green));
	}
	if (igc_component & IGC_BLUE)
	{
		memcpy(gamma.blue, ramp, sizeof(gamma.blue));
	}

	direct3d_device->SetGammaRamp(0, calibrate_gamma ? D3DSGR_CALIBRATE : D3DSGR_NO_CALIBRATION, &gamma);
	return GR_OK;
}

GENRESULT RenderPipeline9::get_gamma_ramp(IGC_COMPONENT igc_component, U16* out_ramp)
{
	CHECK_DEVICE_LIFETIME();

	if (!device_abilities[RP_A_DEVICE_GAMMA])
	{
		return GR_INTERFACE_UNSUPPORTED;
	}

	D3DGAMMARAMP gamma;
	direct3d_device->GetGammaRamp(0, &gamma);
	switch (igc_component)
	{
	case IGC_RED:
		memcpy(out_ramp, gamma.red, sizeof(gamma.red));
		break;
	case IGC_GREEN:
		memcpy(out_ramp, gamma.green, sizeof(gamma.green));
		break;
	case IGC_BLUE:
		memcpy(out_ramp, gamma.blue, sizeof(gamma.blue));
		break;
	default:
		GENERAL_WARNING("get_gamma_ramp: bad gamma ramp requested");
		return GR_GENERIC;
	}
	return GR_OK;
}

GENRESULT RenderPipeline9::set_calibration_enable(bool enabled)
{
	if (!device_abilities[RP_A_DEVICE_GAMMA] || !device_abilities[RP_A_ABILITY2])
	{
		return GR_INTERFACE_UNSUPPORTED;
	}

	calibrate_gamma = enabled;
	return GR_OK;
}

GENRESULT RenderPipeline9::get_calibration_enable(void)
{
	if (!device_abilities[RP_A_DEVICE_GAMMA] || !device_abilities[RP_A_ABILITY2])
	{
		return GR_INTERFACE_UNSUPPORTED;
	}
	return calibrate_gamma ? GR_OK : GR_GENERIC;
}

//--------------------------------------------------------------------------//
// Texture files
//--------------------------------------------------------------------------//

// Saves the front buffer (the part the window shows when windowed) to a .bmp
// or .tga file; the path is a file system path, not one of IFS.
GENRESULT RenderPipeline9::print_screen(IFileSystem* IFS, const char* child)
{
	CHECK_BUFFERS();

	if (IFS)
	{
		GENERAL_WARNING("IFilesystem parent not yet supported");
		return GR_INVALID_PARMS;
	}
	if (!child)
	{
		GENERAL_WARNING("filename not specified");
		return GR_INVALID_PARMS;
	}

	const char* extension = strrchr(child, '.');
	if (!extension || (_stricmp(extension, ".bmp") && _stricmp(extension, ".tga")))
	{
		GENERAL_WARNING(TEMPSTR("couldnt find appropriate extension for %s", child));
		return GR_GENERIC;
	}

	D3DDISPLAYMODE display_mode;
	HRESULT hr = direct3d->GetAdapterDisplayMode(direct3d_adapter, &display_mode);
	if (FAILED(hr))
	{
		GENERAL_WARNING(TEMPSTR("print_screen_get_display_mode: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	IDirect3DSurface9* image;
	if (FAILED(hr = direct3d_device->CreateOffscreenPlainSurface(display_mode.Width, display_mode.Height, D3DFMT_A8R8G8B8, D3DPOOL_SYSTEMMEM, &image, nullptr)))
	{
		GENERAL_WARNING(TEMPSTR("print_screen_create_copy: %s", HRESULT_TO_STRING(hr)));
		return GENRESULT(hr);
	}

	if (FAILED(hr = direct3d_device->GetFrontBufferData(0, image)))
	{
		GENERAL_WARNING(TEMPSTR("print_screen_get_front_buffer: %s", HRESULT_TO_STRING(hr)));
	}
	else
	{
		RECT screen_rect;
		RECT* rect = nullptr;
		if (!buffers_info.fullscreen)
		{
			HWND client_window;
			get_window_rect(client_window, screen_rect);
			GetClientRect(client_window, &screen_rect);
			MapWindowPoints(client_window, NULL, reinterpret_cast<LPPOINT>(&screen_rect), 2);
			rect = &screen_rect;
		}

		if (FAILED(hr = save_surface(child, image, rect)))
		{
			GENERAL_WARNING(TEMPSTR("print_screen_save_surface: %s", HRESULT_TO_STRING(hr)));
		}
	}

	image->Release();
	return SUCCEEDED(hr) ? GR_OK : GENRESULT(hr);
}

GENRESULT RenderPipeline9::load_texture(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture)
{
	CHECK_DEVICE_LIFETIME();

	MappedFile file;
	GENRESULT gr = open_file_map(IFS, child, file);
	if (SUCCEEDED(gr))
	{
		IDirect3DBaseTexture9* texture;
		HRESULT hr = dds_create_texture(direct3d_device, file.mapping, file.file_size, false, &texture);
		if (FAILED(hr))
		{
			GENERAL_WARNING(TEMPSTR("load_texture: %s: %s", child, HRESULT_TO_STRING(hr)));
			gr = GENRESULT(hr);
		}
		else
		{
			*out_htexture = reinterpret_cast<IRP_TEXTUREHANDLE>(new DX9Texture(texture, false));
		}
	}
	else if (gr == GR_FILE_ERROR)
	{
		GENERAL_WARNING(TEMPSTR("load_texture: couldnt create file mapping %s", child ? child : "<null>"));
	}
	close_file_map(file);
	return gr;
}

// Loading an image file into a level of a texture was only ever possible
// through D3DX; nothing uses it.
GENRESULT RenderPipeline9::load_surface_from_file(UNKNOWN* a2_interface, UNKNOWN a3, UNKNOWN a4, UNKNOWN a5)
{
	CHECK_DEVICE_LIFETIME();

	GENERAL_WARNING("load_surface_from_file: not supported");
	return GR_NOT_IMPLEMENTED;
}

GENRESULT RenderPipeline9::load_dds_info(DDSInfo* out_info, DWORD membytesize, void* mapped_file_mem)
{
	CHECK_DEVICE_LIFETIME();

	return dds_get_info(mapped_file_mem, membytesize, out_info);
}

GENRESULT RenderPipeline9::load_cubemap(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture)
{
	CHECK_DEVICE_LIFETIME();

	if (!device_abilities[RP_A_TEXTURE_CUBEMAPS])
	{
		return GR_NOT_IMPLEMENTED;
	}

	MappedFile file;
	GENRESULT gr = open_file_map(IFS, child, file);
	if (SUCCEEDED(gr))
	{
		IDirect3DBaseTexture9* texture;
		HRESULT hr = dds_create_texture(direct3d_device, file.mapping, file.file_size, true, &texture);
		if (FAILED(hr))
		{
			GENERAL_WARNING(TEMPSTR("load_cubemap: %s: %s", child, HRESULT_TO_STRING(hr)));
			gr = GENRESULT(hr);
		}
		else
		{
			*out_htexture = reinterpret_cast<IRP_TEXTUREHANDLE>(new DX9Texture(texture, true));
		}
	}
	else if (gr == GR_FILE_ERROR)
	{
		GENERAL_WARNING(TEMPSTR("load_cubemap: couldnt create file mapping %s", child ? child : "<null>"));
	}
	close_file_map(file);
	return gr;
}

//--------------------------------------------------------------------------//
// State tables
//--------------------------------------------------------------------------//

static void rpsi_build_render_state_info(RenderStateArray& rsa)
{
	rsa.clear();
#define RSA_SET(enum_suffix, default_value) \
	rsa[D3DRS_ ## enum_suffix] = RPSTATEINFO(D3DRS_ ## enum_suffix, # enum_suffix, default_value, 0, true)
	RSA_SET(ZENABLE, TRUE);
	RSA_SET(FILLMODE, D3DFILL_SOLID);
	RSA_SET(SHADEMODE, D3DSHADE_GOURAUD);
	RSA_SET(LINEPATTERN, 0);
	RSA_SET(ZWRITEENABLE, TRUE);
	RSA_SET(ALPHATESTENABLE, FALSE);
	RSA_SET(LASTPIXEL, TRUE);
	RSA_SET(SRCBLEND, D3DBLEND_ONE);
	RSA_SET(DESTBLEND, D3DBLEND_ZERO);
	RSA_SET(CULLMODE, D3DCULL_NONE);
	RSA_SET(ZFUNC, D3DCMP_LESS);
	RSA_SET(ALPHAREF, 0);
	RSA_SET(ALPHAFUNC, D3DCMP_ALWAYS);
	RSA_SET(DITHERENABLE, FALSE);
	RSA_SET(ALPHABLENDENABLE, FALSE);
	RSA_SET(FOGENABLE, FALSE);
	RSA_SET(SPECULARENABLE, FALSE);
	RSA_SET(ZVISIBLE, TRUE);
	RSA_SET(FOGCOLOR, 0);
	RSA_SET(FOGTABLEMODE, D3DFOG_EXP);
	RSA_SET(FOGSTART, 0);
	RSA_SET(FOGEND, 0);
	RSA_SET(FOGDENSITY, 0);
	RSA_SET(EDGEANTIALIAS, FALSE);
	RSA_SET(ZBIAS, 0);
	RSA_SET(RANGEFOGENABLE, FALSE);
	RSA_SET(STENCILENABLE, FALSE);
	RSA_SET(STENCILFAIL, D3DSTENCILOP_KEEP);
	RSA_SET(STENCILZFAIL, D3DSTENCILOP_KEEP);
	RSA_SET(STENCILPASS, D3DSTENCILOP_KEEP);
	RSA_SET(STENCILFUNC, D3DCMP_ALWAYS);
	RSA_SET(STENCILREF, 0xFFFFFFFFu);
	RSA_SET(STENCILMASK, 0xFFFFFFFFu);
	RSA_SET(STENCILWRITEMASK, 0xFFFFFFFFu);
	RSA_SET(TEXTUREFACTOR, 0);
	RSA_SET(WRAP0, 0);
	RSA_SET(WRAP1, 0);
	RSA_SET(WRAP2, 0);
	RSA_SET(WRAP3, 0);
	RSA_SET(WRAP4, 0);
	RSA_SET(WRAP5, 0);
	RSA_SET(WRAP6, 0);
	RSA_SET(WRAP7, 0);
	RSA_SET(CLIPPING, TRUE);
	RSA_SET(LIGHTING, FALSE);
	RSA_SET(AMBIENT, 0);
	RSA_SET(FOGVERTEXMODE, D3DFOG_NONE);
	RSA_SET(COLORVERTEX, FALSE);
	RSA_SET(LOCALVIEWER, FALSE);
	RSA_SET(NORMALIZENORMALS, FALSE);
	RSA_SET(DIFFUSEMATERIALSOURCE, D3DMCS_COLOR1);
	RSA_SET(SPECULARMATERIALSOURCE, D3DMCS_COLOR2);
	RSA_SET(AMBIENTMATERIALSOURCE, D3DMCS_COLOR2);
	RSA_SET(EMISSIVEMATERIALSOURCE, D3DMCS_MATERIAL);
	RSA_SET(VERTEXBLEND, D3DVBF_DISABLE);
	RSA_SET(CLIPPLANEENABLE, FALSE);
	RSA_SET(SOFTWAREVERTEXPROCESSING, FALSE);
	RSA_SET(POINTSIZE, coerce_cast<U32>(1.0f));
	RSA_SET(POINTSIZE_MIN, coerce_cast<U32>(1.0f));
	RSA_SET(POINTSPRITEENABLE, FALSE);
	RSA_SET(POINTSCALEENABLE, FALSE);
	RSA_SET(POINTSCALE_A, coerce_cast<U32>(1.0f));
	RSA_SET(POINTSCALE_B, coerce_cast<U32>(0.0f));
	RSA_SET(POINTSCALE_C, coerce_cast<U32>(0.0f));
	RSA_SET(MULTISAMPLEANTIALIAS, TRUE);
	RSA_SET(MULTISAMPLEMASK, 0xFFFFFFFFu);
	RSA_SET(PATCHEDGESTYLE, D3DPATCHEDGE_DISCRETE);
	RSA_SET(PATCHSEGMENTS, coerce_cast<U32>(0.0f));
	RSA_SET(DEBUGMONITORTOKEN, D3DDMT_ENABLE);
	RSA_SET(POINTSIZE_MAX, coerce_cast<U32>(1.0f));
	RSA_SET(INDEXEDVERTEXBLENDENABLE, FALSE);
	RSA_SET(COLORWRITEENABLE, 0xFu);
	RSA_SET(TWEENFACTOR, coerce_cast<U32>(0.0f));
	RSA_SET(BLENDOP, D3DBLENDOP_ADD);
	RSA_SET(POSITIONORDER, D3DDEGREE_LINEAR);
	RSA_SET(NORMALORDER, D3DDEGREE_LINEAR);
#undef RSA_SET
}

static void rpsi_build_pipeline_state_info(PipelineStateArray& psa)
{
	psa.clear();
#define PSA_SET(enum_suffix, default_value) \
	psa[RP_ ## enum_suffix] = RPSTATEINFO(RP_ ## enum_suffix, # enum_suffix, default_value, 0, true)
	PSA_SET(TEXTURE, TRUE);
	PSA_SET(LIGHTING, TRUE);
	PSA_SET(VIEWSPACE_LIGHTS, TRUE);
	PSA_SET(STATE_CACHE, TRUE);
	PSA_SET(CLEAR_COLOR, 0);
	PSA_SET(CLEAR_ZDEPTH, coerce_cast<U32>(1.0f));
	PSA_SET(CLEAR_STENCIL, 0xFFFFFFFFu);
	PSA_SET(TEXTURE_LOD, TRUE);
	PSA_SET(TEXTURE_ALLOW_8BIT, FALSE);
	PSA_SET(TEXTURE_ALLOW_32BIT, TRUE);
	PSA_SET(TEXTURE_ALLOW_DXT, TRUE);
	PSA_SET(BROKEN_MULTITEXTURE, TRUE);
	PSA_SET(BROKEN_MOD2X, FALSE);
	PSA_SET(BROKEN_FLIP, FALSE);
#undef PSA_SET
}

static void rpsi_build_abilities_info(AbilitiesArray& aa)
{
	aa.clear();
#define AA_SET(enum_suffix) \
	aa[RP_A_ ## enum_suffix] = RPSTATEINFO(RP_A_ ## enum_suffix, # enum_suffix, 0, 0, false)
	AA_SET(DEVICE_GEOMETRY);
	AA_SET(TEXTURE_SQUARE_ONLY);
	AA_SET(TEXTURE_MAX_WIDTH);
	AA_SET(TEXTURE_MAX_HEIGHT);
	AA_SET(TEXTURE_CUBEMAPS);
	AA_SET(DEPTH_BIAS);
	AA_SET(FOG_VERTEX);
	AA_SET(FOG_PIXEL);
	AA_SET(FOG_RANGE);
	AA_SET(FOG_W);
	AA_SET(RASTER_ANTIALIASEDGES);
	AA_SET(DEVICE_SUPPORT_LEVEL);
	AA_SET(TEXTURE_TRILINEAR);
	AA_SET(DEVICE_BAD_MODE);
	AA_SET(DEVICE_BAD_4444);
#undef AA_SET
}

// Stage 0 modulates the texture with the diffuse colour, the other stages are
// disabled. (The shipped DLL builds all eight tables with the stage disabled,
// stage 0 included.)
static void rpsi_build_texture_stage_state_info(TextureStageStateArray& tssa, bool enabled)
{
	tssa.clear();
#define TSSA_SET(enum_suffix, default_value) \
	tssa[D3DTSS_ ## enum_suffix] = RPSTATEINFO(D3DTSS_ ## enum_suffix, # enum_suffix, default_value, 0, true)
	if (enabled)
	{
		TSSA_SET(COLOROP, D3DTOP_MODULATE);
		TSSA_SET(ALPHAOP, D3DTOP_SELECTARG1);
	}
	else
	{
		TSSA_SET(COLOROP, D3DTOP_DISABLE);
		TSSA_SET(ALPHAOP, D3DTOP_DISABLE);
	}
	TSSA_SET(COLORARG1, D3DTA_TEXTURE);
	TSSA_SET(COLORARG2, D3DTA_CURRENT);
	TSSA_SET(ALPHAARG1, D3DTA_TEXTURE);
	TSSA_SET(ALPHAARG2, D3DTA_CURRENT);
	TSSA_SET(BUMPENVMAT00, coerce_cast<U32>(0.0f));
	TSSA_SET(BUMPENVMAT01, coerce_cast<U32>(0.0f));
	TSSA_SET(BUMPENVMAT10, coerce_cast<U32>(0.0f));
	TSSA_SET(BUMPENVMAT11, coerce_cast<U32>(0.0f));
	TSSA_SET(TEXCOORDINDEX, 0);
	TSSA_SET(ADDRESSU, D3DTADDRESS_WRAP);
	TSSA_SET(ADDRESSV, D3DTADDRESS_WRAP);
	TSSA_SET(BORDERCOLOR, 0);
	TSSA_SET(MAGFILTER, D3DTEXF_LINEAR);
	TSSA_SET(MINFILTER, D3DTEXF_LINEAR);
	TSSA_SET(MIPFILTER, D3DTEXF_POINT);
	TSSA_SET(MIPMAPLODBIAS, coerce_cast<U32>(0.0f));
	TSSA_SET(MAXMIPLEVEL, 0);
	TSSA_SET(MAXANISOTROPY, 1);
	TSSA_SET(BUMPENVLSCALE, 0);
	TSSA_SET(BUMPENVLOFFSET, 0);
	TSSA_SET(TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	TSSA_SET(ADDRESSW, D3DTADDRESS_WRAP);
	TSSA_SET(COLORARG0, D3DTA_CURRENT);
	TSSA_SET(ALPHAARG0, D3DTA_CURRENT);
	TSSA_SET(RESULTARG, D3DTA_CURRENT);
#undef TSSA_SET
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (RP9/DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_newRenderPipelineFactory = nullptr;

extern "C"
{
	/*
	 * Registers the RenderPipeline9 component factory with the component manager.
	 */
	void Register_RenderPipeline9()
	{
		g_newRenderPipelineFactory = RegisterComponentFactory<DAComponentAggregate<RenderPipeline9>>(DACOM_LIBRARY_NAME, CLSID_RenderPipeline9, DACOM_LOW_PRIORITY);
	}

	/*
	 * Unregisters the RenderPipeline9 component factory.
	 */
	void Shutdown_RenderPipeline9()
	{
		if (g_newRenderPipelineFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_newRenderPipelineFactory, CLSID_RenderPipeline9);
			g_newRenderPipelineFactory = nullptr;
		}
	}
}
