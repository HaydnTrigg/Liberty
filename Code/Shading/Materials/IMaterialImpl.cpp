#include <DACOM.h>

#include "IMaterialImpl.h"

#include <windows.h>
#include <float.h>
#include <string.h>

#include <ReadFile/FileSys.h>				// IFileSystem, DAFILEDESC
#include <Core/TempStr.h>					// TEMPSTR

/*
 * IMaterialImpl.cpp
 *
 * shading.dll - the implementation shared by every material.
 *
 * Ported from the shipped shading.dll, where this code is the inline
 * IMaterialImpl.h every material is built from.
 */

//--------------------------------------------------------------------------//
// Common tables
//--------------------------------------------------------------------------//

const float g_materialOptionZero[4] = { 0.0f, 0.0f, 0.0f, 0.0f };
const float g_materialOptionOne[4] = { 1.0f, 1.0f, 1.0f, 1.0f };
const float g_materialOptionColorMax[4] = { 10.0f, 10.0f, 10.0f, 10.0f };
const float g_materialOptionFloatMin[4] = { -FLT_MAX, -FLT_MAX, -FLT_MAX, -FLT_MAX };
const float g_materialOptionFloatMax[4] = { FLT_MAX, FLT_MAX, FLT_MAX, FLT_MAX };
const float g_materialOptionTileRate = 4.0f;

const MaterialState g_stageModulate[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_MODULATE },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_DIFFUSE },
	{ D3DTSS_ALPHAOP,	D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_DIFFUSE },
	{ 0, 0 }
};

const MaterialState g_stageSelectTexture[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_SELECTARG1 },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_DIFFUSE },
	{ D3DTSS_ALPHAOP,	D3DTOP_SELECTARG1 },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_DIFFUSE },
	{ 0, 0 }
};

const MaterialState g_stageDetail[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_MODULATE2X },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP,	D3DTOP_MODULATE },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_CURRENT },
	{ 0, 0 }
};

const MaterialState g_stageDisable[] =
{
	{ D3DTSS_COLOROP,	D3DTOP_DISABLE },
	{ D3DTSS_COLORARG1,	D3DTA_TEXTURE },
	{ D3DTSS_COLORARG2,	D3DTA_CURRENT },
	{ D3DTSS_ALPHAOP,	D3DTOP_DISABLE },
	{ D3DTSS_ALPHAARG1,	D3DTA_TEXTURE },
	{ D3DTSS_ALPHAARG2,	D3DTA_CURRENT },
	{ 0, 0 }
};

const MaterialState g_renderOpaque[] =
{
	{ D3DRS_LIGHTING,			TRUE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	FALSE },
	{ 0, 0 }
};

const MaterialState g_renderAlphaBlend[] =
{
	{ D3DRS_LIGHTING,			TRUE },
	{ D3DRS_SPECULARENABLE,		FALSE },
	{ D3DRS_ALPHABLENDENABLE,	TRUE },
	{ D3DRS_SRCBLEND,			D3DBLEND_SRCALPHA },
	{ D3DRS_DESTBLEND,			D3DBLEND_INVSRCALPHA },
	{ 0, 0 }
};

const MaterialState g_renderNoColorVertex[] =
{
	{ D3DRS_COLORVERTEX,	FALSE },
	{ 0, 0 }
};

// Alpha description of each PFenum, from the shipped pixel format table.
struct PixelFormatAlpha
{
	U8		alpha_bits;
	bool	has_alpha;
};

static const PixelFormatAlpha g_pixelFormatAlpha[] =
{
	{ 0, false },	// PF_UNKNOWN
	{ 0, false },	// PF_NEW_P8
	{ 0, false },	// PF_NEW_R8G8B8
	{ 0, false },	// PF_NEW_R5G6B5
	{ 0, false },	// PF_NEW_X1R5G5B5
	{ 4, true },	// PF_NEW_A4R4G4B4
	{ 1, true },	// PF_NEW_A1R5G5B5
	{ 8, true },	// PF_NEW_A8R8G8B8
	{ 0, false },	// PF_NEW_X8R8G8B8
	{ 0, false },	// PF_NEW_MAX_UNCOMPRESSED
	{ 1, true },	// PF_NEW_DXT1
	{ 0, true },	// PF_NEW_DXT2
	{ 0, true },	// PF_NEW_DXT3
	{ 0, true },	// PF_NEW_DXT4
	{ 0, true },	// PF_NEW_DXT5
};

static const PixelFormatAlpha& GetPixelFormatAlpha(PFenum format)
{
	return g_pixelFormatAlpha[(format <= PF_NEW_DXT5) ? format : PF_UNKNOWN];
}

//--------------------------------------------------------------------------//
// Option values
//--------------------------------------------------------------------------//

static char* HeapStringDup(const char* str)
{
	char* copy = static_cast<char*>(HeapAlloc(GetProcessHeap(), 0, strlen(str) + 1));
	strcpy(copy, str);
	return copy;
}

static void SetValueString(MATERIAL_OPTION_VALUE* value, const char* str)
{
	if (value->string != nullptr)
	{
		HeapFree(GetProcessHeap(), 0, value->string);
		value->string = nullptr;
	}
	if (str != nullptr)
	{
		value->string = HeapStringDup(str);
	}
}

static void SetValueComponent(MATERIAL_OPTION_VALUE* value, IDAComponent* component)
{
	IDAComponent* old_component = value->component;
	value->component = component;

	if (component != nullptr)
	{
		component->AddRef();
	}
	if (old_component != nullptr)
	{
		old_component->Release();
	}
}

void MaterialOptionValue_Clear(MATERIAL_OPTION_VALUE* value)
{
	switch (value->type)
	{
	case MOV_STRING:
	case MOV_TEXTURE_NAME:
		if (value->string != nullptr)
		{
			HeapFree(GetProcessHeap(), 0, value->string);
		}
		break;

	case MOV_COMPONENT:
		if (value->component != nullptr)
		{
			IDAComponent* component = value->component;
			value->component = nullptr;
			component->Release();
		}
		break;
	}

	value->u = 0;
}

// Changing a value's type drops whatever the old type owned.
static void SetValueType(MATERIAL_OPTION_VALUE* value, U32 type)
{
	if (value->type != type)
	{
		MaterialOptionValue_Clear(value);
	}
	value->type = type;
}

void MaterialOptionValue_Copy(MATERIAL_OPTION_VALUE* dst, const MATERIAL_OPTION_VALUE* src)
{
	SetValueType(dst, src->type);

	switch (src->type)
	{
	case MOV_U32:
	case MOV_FLOAT:
	case MOV_WRAP_MODE:
	case MOV_ADDRESS_MODE:
	case MOV_U32_EX:
		dst->u = src->u;
		break;

	case MOV_FLOAT4:
		dst->v[3] = src->v[3];
		// fall through
	case MOV_FLOAT3:
		dst->v[2] = src->v[2];
		dst->v[1] = src->v[1];
		dst->v[0] = src->v[0];
		break;

	case MOV_STRING:
	case MOV_TEXTURE_NAME:
		SetValueString(dst, src->string);
		break;

	case MOV_COMPONENT:
		SetValueComponent(dst, src->component);
		break;
	}
}

void MaterialOptionValue_Set(MATERIAL_OPTION_VALUE* value, U32 type, const void* data)
{
	SetValueType(value, type);

	switch (type)
	{
	case MOV_U32:
	case MOV_U32_EX:
	case MOV_WRAP_MODE:
	case MOV_ADDRESS_MODE:
		value->u = static_cast<U32>(reinterpret_cast<UINT_PTR>(data));
		break;

	case MOV_FLOAT:
		value->f = *static_cast<const float*>(data);
		break;

	case MOV_FLOAT4:
		value->v[3] = static_cast<const float*>(data)[3];
		// fall through
	case MOV_FLOAT3:
		value->v[2] = static_cast<const float*>(data)[2];
		value->v[1] = static_cast<const float*>(data)[1];
		value->v[0] = static_cast<const float*>(data)[0];
		break;

	case MOV_STRING:
	case MOV_TEXTURE_NAME:
		SetValueString(value, static_cast<const char*>(data));
		break;

	case MOV_COMPONENT:
		SetValueComponent(value, static_cast<IDAComponent*>(const_cast<void*>(data)));
		break;
	}
}

void MaterialOption_Set(MATERIAL_OPTION* option, U32 type, U32 flags, const char* name, const char* description, const void* default_data, const void* min_data, const void* max_data)
{
	static const U32 reserved[16] = {};

	option->flags = flags;
	option->name = name;
	option->description = description;
	option->reserved = reserved;

	MaterialOptionValue_Set(&option->default_value, type, default_data);
	MaterialOptionValue_Set(&option->min_value, type, min_data);
	MaterialOptionValue_Set(&option->max_value, type, max_data);
}

// Which bits of a texture flags file an address mode option is stored in.
static bool IsAddressV(const MATERIAL_OPTION* option)
{
	return (option->flags & MOF_ADDRESS_U) == 0 && (option->flags & MOF_ADDRESS_V) != 0;
}

//--------------------------------------------------------------------------//
// File helpers
//--------------------------------------------------------------------------//

static HANDLE OpenForRead(IFileSystem* IFS, const char* file_name)
{
	DAFILEDESC desc(file_name);
	return IFS->OpenChild(&desc);
}

static HANDLE OpenForWrite(IFileSystem* IFS, const char* file_name)
{
	DAFILEDESC desc(file_name);
	desc.lpImplementation = "UTF";
	desc.dwDesiredAccess = GENERIC_READ | GENERIC_WRITE;
	desc.dwCreationDistribution = CREATE_ALWAYS;
	return IFS->OpenChild(&desc);
}

static HRESULT ReadExact(IFileSystem* IFS, const char* file_name, void* buffer, U32 size)
{
	bool ok = false;

	HANDLE file = OpenForRead(IFS, file_name);
	if (file != INVALID_HANDLE_VALUE)
	{
		DWORD bytes_read = 0;
		ok = IFS->ReadFile(file, buffer, size, &bytes_read, 0) && bytes_read == size;
		IFS->CloseHandle(file);
	}

	return ok ? S_OK : E_FAIL;
}

static HRESULT WriteExact(IFileSystem* IFS, const char* file_name, const void* buffer, U32 size)
{
	bool ok = false;

	HANDLE file = OpenForWrite(IFS, file_name);
	if (file != INVALID_HANDLE_VALUE)
	{
		DWORD bytes_written = 0;
		ok = IFS->WriteFile(file, buffer, size, &bytes_written, 0) && bytes_written == size;
		IFS->CloseHandle(file);
	}

	return ok ? S_OK : E_FAIL;
}

HRESULT MaterialFile_ReadU32(IFileSystem* IFS, const char* file_name, U32* out_value)
{
	U32 value;
	if (FAILED(ReadExact(IFS, file_name, &value, sizeof(value))))
	{
		return E_FAIL;
	}

	*out_value = value;
	return S_OK;
}

HRESULT MaterialFile_ReadFloat(IFileSystem* IFS, const char* file_name, float* out_value)
{
	float value;
	if (FAILED(ReadExact(IFS, file_name, &value, sizeof(value))))
	{
		return E_FAIL;
	}

	*out_value = value;
	return S_OK;
}

HRESULT MaterialFile_ReadFloats(IFileSystem* IFS, const char* file_name, U32 count, float* out_values, U32* out_count)
{
	bool ok = false;

	HANDLE file = OpenForRead(IFS, file_name);
	if (file != INVALID_HANDLE_VALUE)
	{
		if (out_count != nullptr)
		{
			const U32 file_count = IFS->GetFileSize(file, 0) / sizeof(float);
			if (file_count < count)
			{
				count = file_count;
			}
			*out_count = count;
		}

		const U32 size = count * sizeof(float);
		DWORD bytes_read = 0;
		ok = IFS->ReadFile(file, out_values, size, &bytes_read, 0) && bytes_read == size;
		IFS->CloseHandle(file);
	}

	return ok ? S_OK : E_FAIL;
}

/*
 * The buffer is one byte longer than the data and NUL terminated so a string
 * file that is missing its terminator is still safe to use (the shipped code
 * allocated exactly the file size).
 */
HRESULT MaterialFile_ReadAlloc(IFileSystem* IFS, const char* file_name, U32 size, void** out_buffer)
{
	bool ok = false;

	HANDLE file = OpenForRead(IFS, file_name);
	if (file != INVALID_HANDLE_VALUE)
	{
		if (size == 0)
		{
			size = IFS->GetFileSize(file, 0);
		}

		char* buffer = new char[size + 1];
		buffer[size] = 0;
		*out_buffer = buffer;

		DWORD bytes_read = 0;
		ok = IFS->ReadFile(file, buffer, size, &bytes_read, 0) && bytes_read == size;
		IFS->CloseHandle(file);
	}

	return ok ? S_OK : E_FAIL;
}

HRESULT MaterialFile_WriteU32(IFileSystem* IFS, const char* file_name, const U32* value)
{
	return WriteExact(IFS, file_name, value, sizeof(*value));
}

HRESULT MaterialFile_WriteFloats(IFileSystem* IFS, const char* file_name, U32 count, const float* values)
{
	return WriteExact(IFS, file_name, values, count * sizeof(float));
}

HRESULT MaterialFile_Write(IFileSystem* IFS, const char* file_name, U32 size, const void* buffer)
{
	return WriteExact(IFS, file_name, buffer, size);
}

//--------------------------------------------------------------------------//
// FVF helpers
//--------------------------------------------------------------------------//

U32 MaterialFVF_SizeOfTexCoords(U32 fvf)
{
	U32 size = 0;

	const U32 count = (fvf >> 8) & 0xF;
	for (U32 i = 0; i < count; i++)
	{
		switch ((fvf >> (16 + 2 * i)) & 3)
		{
		case D3DFVF_TEXTUREFORMAT2:	size += 8;	break;
		case D3DFVF_TEXTUREFORMAT3:	size += 12;	break;
		case D3DFVF_TEXTUREFORMAT4:	size += 16;	break;
		case D3DFVF_TEXTUREFORMAT1:	size += 4;	break;
		}
	}

	return size;
}

U32 MaterialFVF_SizeOf(U32 fvf)
{
	U32 size = 0;

	if ((fvf & 0xC) == 0xC)
	{
		size = 28;
	}
	else if ((fvf & 4) == 4)
	{
		size = 16;
	}
	else if ((fvf & 2) == 2)
	{
		size = 12;
	}

	if ((fvf & D3DFVF_NORMAL) != 0)
	{
		size += 12;
	}
	if ((fvf & D3DFVF_DIFFUSE) != 0)
	{
		size += 4;
	}
	if ((fvf & D3DFVF_SPECULAR) != 0)
	{
		size += 4;
	}

	return size + MaterialFVF_SizeOfTexCoords(fvf);
}

//--------------------------------------------------------------------------//
// IMaterialImpl
//--------------------------------------------------------------------------//

IMaterialImpl::IMaterialImpl() :
	render_pipeline(nullptr),
	texture_library(nullptr),
	vbuffer_manager(nullptr),
	render_pipeline_draw(nullptr),
	name(nullptr),
	textures(nullptr),
	num_textures(0),
	d3d_material{},
	alpha_blend(false),
	alpha_test(false)
{
	d3d_material.Ambient.r = 1.0f;
	d3d_material.Ambient.g = 1.0f;
	d3d_material.Ambient.b = 1.0f;
	d3d_material.Ambient.a = 1.0f;

	d3d_material.Diffuse.r = 1.0f;
	d3d_material.Diffuse.g = 1.0f;
	d3d_material.Diffuse.b = 1.0f;
	d3d_material.Diffuse.a = 1.0f;
}

IMaterialImpl::~IMaterialImpl()
{
	for (U32 i = 0; i < num_textures; i++)
	{
		disconnect_texture(textures[i]);
	}

	if (textures != nullptr)
	{
		for (U32 i = 0; i < num_textures; i++)
		{
			delete[] textures[i].name;
			textures[i].name = nullptr;
		}
		delete[] textures;
		textures = nullptr;
	}

	texture_library = nullptr;
	render_pipeline = nullptr;
	vbuffer_manager = nullptr;

	delete[] name;
	name = nullptr;
}

GENRESULT IMaterialImpl::init(AGGDESC* desc)
{
	return GR_OK;
}

GENRESULT IMaterialImpl::set_states(void)
{
	return GR_OK;
}

U32 IMaterialImpl::get_material_options(MATERIAL_OPTION** out_options)
{
	if (out_options != nullptr)
	{
		*out_options = nullptr;
	}
	return 0;
}

void* IMaterialImpl::get_material_option_ptr(U32 option_index)
{
	return nullptr;
}

/*
 * The system services are held without a reference: they outlive every
 * material. Each MOV_TEXTURE_NAME option gets a MaterialTexture, then every
 * option is set to its default.
 */
GENRESULT IMaterialImpl::initialize(IDAComponent* system_container)
{
	if (system_container == nullptr)
	{
		return GR_GENERIC;
	}

	if (system_container->QueryInterface(IID_ITextureLibraryA, (void**)&texture_library) < GR_OK)
	{
		return GR_GENERIC;
	}
	texture_library->Release();

	if (system_container->QueryInterface(IID_IRenderPipeline8B, (void**)&render_pipeline) < GR_OK)
	{
		return GR_GENERIC;
	}
	render_pipeline->Release();

	if (system_container->QueryInterface(IID_IRPDraw, (void**)&render_pipeline_draw) < GR_OK)
	{
		return GR_GENERIC;
	}
	render_pipeline_draw->Release();

	if (system_container->QueryInterface(IID_IVertexBufferManager, (void**)&vbuffer_manager) < GR_OK)
	{
		return GR_GENERIC;
	}
	vbuffer_manager->Release();

	MATERIAL_OPTION* options = nullptr;
	const U32 num_options = get_material_options(&options);

	num_textures = 0;
	for (U32 i = 0; i < num_options; i++)
	{
		if (options[i].default_value.type == MOV_TEXTURE_NAME)
		{
			num_textures++;
		}
	}

	if (num_textures != 0)
	{
		textures = new MaterialTexture[num_textures];
		for (U32 i = 0; i < num_textures; i++)
		{
			textures[i].name = nullptr;
			textures[i].ref = ITL_INVALID_REF_ID;
			textures[i].frame = {};
			textures[i].wrap_mode = MATERIAL_WRAP_MODE_DEFAULT;
			textures[i].address_u = 0;
			textures[i].address_v = 0;
			textures[i].static_frame = false;
		}
	}

	for (U32 i = 0; i < num_options; i++)
	{
		set_material_option(i, &options[i], &options[i].default_value);
	}

	return GR_OK;
}

/*
 * Every persisted option is read from the file named after it. An option
 * whose file is missing or short keeps its current value.
 */
GENRESULT IMaterialImpl::load_from_filesystem(IFileSystem* IFS)
{
	MATERIAL_OPTION* options = nullptr;
	const U32 num_options = get_material_options(&options);

	for (U32 i = 0; i < num_options; i++)
	{
		const MATERIAL_OPTION* option = &options[i];
		if ((option->flags & MOF_NOT_PERSISTED) != 0)
		{
			continue;
		}

		MATERIAL_OPTION_VALUE value = {};
		value.type = option->default_value.type;

		bool loaded = true;
		switch (value.type)
		{
		case MOV_U32:
			loaded = SUCCEEDED(MaterialFile_ReadU32(IFS, option->name, &value.u));
			break;

		case MOV_FLOAT:
			loaded = SUCCEEDED(MaterialFile_ReadFloat(IFS, option->name, &value.f));
			break;

		case MOV_FLOAT3:
			loaded = SUCCEEDED(MaterialFile_ReadFloats(IFS, option->name, 3, value.v));
			break;

		case MOV_FLOAT4:
			loaded = SUCCEEDED(MaterialFile_ReadFloats(IFS, option->name, 4, value.v));
			break;

		case MOV_STRING:
		case MOV_TEXTURE_NAME:
		{
			void* buffer = nullptr;
			loaded = SUCCEEDED(MaterialFile_ReadAlloc(IFS, option->name, 0, &buffer));
			if (loaded)
			{
				SetValueString(&value, static_cast<const char*>(buffer));
			}
			delete[] static_cast<char*>(buffer);
			break;
		}

		case MOV_WRAP_MODE:
		{
			U32 flags;
			loaded = SUCCEEDED(MaterialFile_ReadU32(IFS, option->name, &flags));
			if (loaded)
			{
				value.u = static_cast<U8>(flags) >> 4;
			}
			break;
		}

		case MOV_ADDRESS_MODE:
		{
			U32 flags;
			loaded = SUCCEEDED(MaterialFile_ReadU32(IFS, option->name, &flags));
			if (loaded)
			{
				value.u = IsAddressV(option) ? ((flags >> 2) & 3) : (flags & 3);
			}
			break;
		}
		}

		if (loaded)
		{
			set_material_option(i, option, &value);
		}

		MaterialOptionValue_Clear(&value);
	}

	return GR_OK;
}

/*
 * Wrap and address modes share one flags file, so those are merged into the
 * file's current value.
 */
GENRESULT IMaterialImpl::write_to_filesystem(IFileSystem* IFS)
{
	GENRESULT result = GR_OK;

	MATERIAL_OPTION* options = nullptr;
	const U32 num_options = get_material_options(&options);

	for (U32 i = 0; i < num_options; i++)
	{
		const MATERIAL_OPTION* option = &options[i];
		if ((option->flags & MOF_NOT_PERSISTED) != 0)
		{
			continue;
		}

		MATERIAL_OPTION_VALUE value = {};
		value.type = option->default_value.type;

		const void* ptr = get_material_option_ptr(i);
		if (ptr == nullptr)
		{
			result = GR_GENERIC;
			continue;
		}

		switch (value.type)
		{
		case MOV_U32:
		case MOV_FLOAT:
		case MOV_WRAP_MODE:
		case MOV_ADDRESS_MODE:
		case MOV_U32_EX:
			value.u = *static_cast<const U32*>(ptr);
			break;

		case MOV_FLOAT4:
			value.v[3] = static_cast<const float*>(ptr)[3];
			// fall through
		case MOV_FLOAT3:
			value.v[2] = static_cast<const float*>(ptr)[2];
			value.v[1] = static_cast<const float*>(ptr)[1];
			value.v[0] = static_cast<const float*>(ptr)[0];
			break;

		case MOV_STRING:
		case MOV_TEXTURE_NAME:
			SetValueString(&value, *static_cast<const char* const*>(ptr));
			break;

		case MOV_COMPONENT:
			SetValueComponent(&value, *static_cast<IDAComponent* const*>(ptr));
			break;
		}

		HRESULT hr = S_OK;
		switch (value.type)
		{
		case MOV_U32:
		case MOV_FLOAT:
			hr = MaterialFile_WriteU32(IFS, option->name, &value.u);
			break;

		case MOV_FLOAT3:
			hr = MaterialFile_WriteFloats(IFS, option->name, 3, value.v);
			break;

		case MOV_FLOAT4:
			hr = MaterialFile_WriteFloats(IFS, option->name, 4, value.v);
			break;

		case MOV_STRING:
		case MOV_TEXTURE_NAME:
			if (value.string != nullptr)
			{
				hr = MaterialFile_Write(IFS, option->name, static_cast<U32>(strlen(value.string)) + 1, value.string);
			}
			break;

		case MOV_WRAP_MODE:
		{
			U32 flags = 0;
			MaterialFile_ReadU32(IFS, option->name, &flags);
			flags = (flags & ~0xF0u) | ((value.u << 4) & 0xF0);
			hr = MaterialFile_WriteU32(IFS, option->name, &flags);
			break;
		}

		case MOV_ADDRESS_MODE:
		{
			// As shipped: a U option also overwrites the V bits with its value.
			U32 flags = 0;
			MaterialFile_ReadU32(IFS, option->name, &flags);
			if (!IsAddressV(option))
			{
				flags = (flags & ~0x3u) | (value.u & 0x3);
			}
			flags = (flags & ~0xCu) | ((value.u << 2) & 0xC);
			hr = MaterialFile_WriteU32(IFS, option->name, &flags);
			break;
		}
		}

		if (FAILED(hr))
		{
			result = GR_GENERIC;
		}

		MaterialOptionValue_Clear(&value);
	}

	return result;
}

GENRESULT IMaterialImpl::verify(U32 max_num_passes, float max_detail_level)
{
	verify_textures();

	apply(nullptr);
	const GENRESULT result = render_pipeline->verify_state();
	unapply(nullptr);

	return result;
}

/*
 * Animated textures track the texture library's current frame.
 */
GENRESULT IMaterialImpl::update(float dt)
{
	for (U32 i = 0; i < num_textures; i++)
	{
		MaterialTexture& texture = textures[i];
		if (texture.ref == ITL_INVALID_REF_ID)
		{
			texture.frame.rp_texture_id = 0;
		}
		else if (!texture.static_frame)
		{
			texture_library->get_texture_ref_frame(texture.ref, ITL_FRAME_CURRENT, &texture.frame);
		}
	}

	return GR_OK;
}

GENRESULT IMaterialImpl::apply(MaterialContext* context)
{
	render_pipeline->set_material(&d3d_material);
	set_color_vertex(context, TRUE);
	return GR_OK;
}

GENRESULT IMaterialImpl::unapply(MaterialContext* context)
{
	set_color_vertex(context, FALSE);
	return GR_OK;
}

GENRESULT IMaterialImpl::render(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	return draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
}

GENRESULT IMaterialImpl::set_name(const char* new_name)
{
	delete[] name;
	name = nullptr;

	if (new_name != nullptr)
	{
		U32 length = static_cast<U32>(strlen(new_name)) + 1;
		if (length > MATERIAL_NAME_LEN)
		{
			length = MATERIAL_NAME_LEN;
		}

		name = new char[length];
		strncpy(name, new_name, length);
		name[length - 1] = 0;
		_strlwr(name);
	}

	return GR_OK;
}

GENRESULT IMaterialImpl::get_name(char* out_name, U32 max_name_len)
{
	if (name == nullptr)
	{
		return GR_GENERIC;
	}

	strncpy(out_name, name, max_name_len);
	out_name[max_name_len - 1] = 0;
	return GR_OK;
}

GENRESULT IMaterialImpl::get_type(char* out_type, U32 max_type_len)
{
	const char* type_name = get_type_name();
	if (type_name == nullptr)
	{
		return GR_GENERIC;
	}

	strncpy(out_type, type_name, max_type_len);
	out_type[max_type_len - 1] = 0;
	return GR_OK;
}

GENRESULT IMaterialImpl::get_num_passes(U32* out_num_passes)
{
	*out_num_passes = 1;
	return GR_OK;
}

GENRESULT IMaterialImpl::get_num_material_options(U32* out_num_options)
{
	*out_num_options = get_material_options(nullptr);
	return GR_OK;
}

/*
 * out_option must hold valid values on entry (zeroed, or a previous result):
 * whatever its values own is released before the copy.
 */
GENRESULT IMaterialImpl::get_material_option(U32 option_index, MATERIAL_OPTION* out_option)
{
	MATERIAL_OPTION* options = nullptr;
	if (get_material_options(&options) <= option_index)
	{
		return GR_GENERIC;
	}

	const MATERIAL_OPTION* option = &options[option_index];

	out_option->flags = option->flags;
	out_option->name = option->name;
	out_option->description = option->description;
	out_option->reserved = option->reserved;

	MaterialOptionValue_Copy(&out_option->default_value, &option->default_value);
	MaterialOptionValue_Copy(&out_option->min_value, &option->min_value);
	MaterialOptionValue_Copy(&out_option->max_value, &option->max_value);
	return GR_OK;
}

GENRESULT IMaterialImpl::get_material_option_value(U32 option_index, MATERIAL_OPTION_VALUE* out_value)
{
	MATERIAL_OPTION* options = nullptr;
	if (get_material_options(&options) <= option_index)
	{
		return GR_GENERIC;
	}

	SetValueType(out_value, options[option_index].default_value.type);

	const void* ptr = get_material_option_ptr(option_index);
	if (ptr == nullptr)
	{
		return GR_GENERIC;
	}

	switch (out_value->type)
	{
	case MOV_U32:
	case MOV_FLOAT:
	case MOV_WRAP_MODE:
	case MOV_ADDRESS_MODE:
	case MOV_U32_EX:
		out_value->u = *static_cast<const U32*>(ptr);
		break;

	case MOV_FLOAT4:
		out_value->v[3] = static_cast<const float*>(ptr)[3];
		// fall through
	case MOV_FLOAT3:
		out_value->v[2] = static_cast<const float*>(ptr)[2];
		out_value->v[1] = static_cast<const float*>(ptr)[1];
		out_value->v[0] = static_cast<const float*>(ptr)[0];
		break;

	case MOV_STRING:
	case MOV_TEXTURE_NAME:
		SetValueString(out_value, *static_cast<const char* const*>(ptr));
		break;

	case MOV_COMPONENT:
		SetValueComponent(out_value, *static_cast<IDAComponent* const*>(ptr));
		break;
	}

	return GR_OK;
}

GENRESULT IMaterialImpl::set_material_option_value(U32 option_index, const MATERIAL_OPTION_VALUE* value)
{
	MATERIAL_OPTION* options = nullptr;
	if (get_material_options(&options) <= option_index)
	{
		return GR_GENERIC;
	}

	if (!validate_material_option(option_index, &options[option_index], value))
	{
		return GR_GENERIC;
	}

	set_material_option(option_index, &options[option_index], value);
	return GR_OK;
}

/*
 * A texture that cannot be found is only reported when it has a real name;
 * "(None)" is the unset default.
 */
GENRESULT IMaterialImpl::verify_textures(void)
{
	for (U32 i = 0; i < num_textures; i++)
	{
		MaterialTexture& texture = textures[i];

		const ITL_TEXTURE_REF_ID old_ref = texture.ref;
		bool found = true;

		texture.frame.rp_texture_id = 0;
		texture.ref = ITL_INVALID_REF_ID;
		texture.static_frame = true;

		if (texture.name != nullptr)
		{
			CRCString crc_name = { texture.name, DACOM_CRC::GetCRC32(texture.name) };

			ITL_TEXTURE_ID texture_id;
			if (texture_library->get_texture_id2(&crc_name, &texture_id) < GR_OK)
			{
				found = strcmp(MATERIAL_TEXTURE_NONE, texture.name) == 0;
			}
			else
			{
				U32 frame_count = 0;
				texture_library->get_texture_frame_count(texture_id, &frame_count);
				texture.static_frame = (frame_count == 1);

				if (texture_library->add_ref_texture_id(texture_id, &texture.ref) >= GR_OK && texture.static_frame)
				{
					texture_library->get_texture_ref_frame(texture.ref, ITL_FRAME_FIRST, &texture.frame);
				}

				texture_library->release_texture_id(texture_id);
			}
		}

		if (old_ref != ITL_INVALID_REF_ID)
		{
			texture_library->release_texture_ref(old_ref);
		}

		if (!found)
		{
			GENERAL_NOTICE(TEMPSTR("texture verify failed: %s: %s", name, texture.name));
		}
	}

	return static_cast<GENRESULT>(update_alpha_flags());
}

/*
 * Translucent (alpha_blend) when the diffuse alpha is below one or the first
 * texture carries more than one bit of alpha; 1-bit alpha textures are alpha
 * tested instead (alpha_test).
 */
BOOL IMaterialImpl::update_alpha_flags(void)
{
	alpha_blend = d3d_material.Diffuse.a < 1.0f;
	alpha_test = false;

	if (alpha_blend || textures == nullptr || textures[0].frame.rp_texture_id == 0)
	{
		return alpha_blend;
	}

	PFenum format = PF_UNKNOWN;
	if (render_pipeline->get_texture_format(reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(textures[0].frame.rp_texture_id)), &format) < GR_OK)
	{
		return alpha_blend;
	}

	alpha_test = (GetPixelFormatAlpha(format).alpha_bits == 1);

	const bool compressed = (format >= PF_NEW_DXT1 && format <= PF_NEW_DXT5);
	alpha_blend = !alpha_test && (compressed || GetPixelFormatAlpha(format).has_alpha);
	return alpha_blend;
}

bool IMaterialImpl::validate_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	if (value->type != option->default_value.type)
	{
		return false;
	}

	U32 components;
	switch (value->type)
	{
	case MOV_FLOAT:		components = 1;	break;
	case MOV_FLOAT3:	components = 3;	break;
	case MOV_FLOAT4:	components = 4;	break;
	default:			return true;
	}

	for (U32 i = 0; i < components; i++)
	{
		if (!(option->max_value.v[i] + FLT_EPSILON > value->v[i] && option->min_value.v[i] - FLT_EPSILON < value->v[i]))
		{
			return false;
		}
	}

	return true;
}

/*
 * Setting the diffuse colour ("Dc") also sets the ambient colour, and setting
 * the opacity ("Oc") refreshes the alpha flags.
 */
BOOL IMaterialImpl::set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value)
{
	void* ptr = get_material_option_ptr(option_index);
	if (ptr != nullptr)
	{
		switch (value->type)
		{
		case MOV_U32:
		case MOV_FLOAT:
		case MOV_WRAP_MODE:
		case MOV_ADDRESS_MODE:
		case MOV_U32_EX:
			*static_cast<U32*>(ptr) = value->u;
			break;

		case MOV_FLOAT4:
			static_cast<float*>(ptr)[3] = value->v[3];
			// fall through
		case MOV_FLOAT3:
			static_cast<float*>(ptr)[2] = value->v[2];
			static_cast<float*>(ptr)[1] = value->v[1];
			static_cast<float*>(ptr)[0] = value->v[0];
			break;

		case MOV_STRING:
		case MOV_TEXTURE_NAME:
		{
			char*& string = *static_cast<char**>(ptr);
			delete[] string;
			string = nullptr;

			if (value->string != nullptr)
			{
				string = new char[strlen(value->string) + 1];
				strcpy(string, value->string);
			}
			break;
		}

		case MOV_COMPONENT:
		{
			IDAComponent*& component = *static_cast<IDAComponent**>(ptr);
			IDAComponent* old_component = component;
			component = value->component;

			if (component != nullptr)
			{
				component->AddRef();
			}
			if (old_component != nullptr)
			{
				old_component->Release();
			}
			break;
		}
		}
	}

	if (strcmp(option->name, "Dc") == 0)
	{
		d3d_material.Ambient = d3d_material.Diffuse;
		return TRUE;
	}

	if (strcmp(option->name, "Oc") == 0)
	{
		return update_alpha_flags();
	}

	return TRUE;
}

//--------------------------------------------------------------------------//
// Render helpers
//--------------------------------------------------------------------------//

void MaterialState_SetRenderStates(IRenderPipeline8B* render_pipeline, const MaterialState* states)
{
	for (; states->state != 0; states++)
	{
		render_pipeline->set_render_state(static_cast<D3DRENDERSTATETYPE>(states->state), states->value);
	}
}

void MaterialState_SetTextureStageStates(IRenderPipeline8B* render_pipeline, U32 stage, const MaterialState* states)
{
	for (; states->state != 0; states++)
	{
		render_pipeline->set_texture_stage_state(stage, static_cast<D3DTEXTURESTAGESTATETYPE>(states->state), states->value);
	}
}

void IMaterialImpl::set_render_states(const MaterialState* states)
{
	MaterialState_SetRenderStates(render_pipeline, states);
}

void IMaterialImpl::set_texture_stage_states(U32 stage, const MaterialState* states)
{
	MaterialState_SetTextureStageStates(render_pipeline, stage, states);
}

void IMaterialImpl::set_stage_texture(U32 stage, const MaterialTexture& texture)
{
	render_pipeline->set_texture_stage_texture(stage, reinterpret_cast<IRP_TEXTUREHANDLE>(static_cast<UINT_PTR>(texture.frame.rp_texture_id)));

	const U32 texcoord_index = (texture.wrap_mode >= MATERIAL_WRAP_MODE_DEFAULT) ? texture.wrap_mode - MATERIAL_WRAP_MODE_DEFAULT : 0;
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXCOORDINDEX, texcoord_index);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_ADDRESSU, texture.address_u + 1);
	render_pipeline->set_texture_stage_state(stage, D3DTSS_ADDRESSV, texture.address_v + 1);
}

void IMaterialImpl::set_stage_tile_rate(U32 stage, float tile_rate)
{
	render_pipeline->set_texture_stage_state(stage, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_COUNT2);

	float transform[16] = {};
	transform[0] = tile_rate;
	transform[5] = tile_rate;
	render_pipeline->set_texture_stage_transform(stage, *reinterpret_cast<const Matrix4*>(transform));
}

void IMaterialImpl::reset_detail_stage(void)
{
	set_texture_stage_states(1, g_stageDisable);

	render_pipeline->set_texture_stage_state(0, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	render_pipeline->set_texture_stage_state(1, D3DTSS_TEXTURETRANSFORMFLAGS, D3DTTFF_DISABLE);
	render_pipeline->set_texture_stage_state(1, D3DTSS_TEXCOORDINDEX, 1);
}

void IMaterialImpl::disconnect_texture(MaterialTexture& texture)
{
	if (texture.ref != ITL_INVALID_REF_ID)
	{
		texture_library->release_texture_ref(texture.ref);
		texture.ref = ITL_INVALID_REF_ID;
	}
}

void IMaterialImpl::set_color_vertex(MaterialContext* context, U32 enable)
{
	if (context != nullptr && context->vertices != nullptr && context->vertices->C0s.data != nullptr)
	{
		render_pipeline->set_render_state(D3DRS_COLORVERTEX, enable);
	}
}

GENRESULT IMaterialImpl::draw(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	if ((im_rf_flags & IM_RF_PREBOUND) != 0)
	{
		const GENRESULT result = static_cast<GENRESULT>(render_pipeline_draw->draw_indexed_primitive(type, start_vertex, num_vertices, start_index + context->index_buffer->base_index, num_indices));
		if (result >= GR_OK)
		{
			return result;
		}
	}

	const U16* indices = context->indices + start_index;

	GENRESULT result = GR_GENERIC;
	if (context->vertex_buffer != nullptr)
	{
		const MaterialContextVB* vertex_buffer = context->vertex_buffer;
		result = render_pipeline->draw_indexed_primitive_vb(type, vertex_buffer->handle, start_vertex + vertex_buffer->base_vertex, num_vertices, indices, num_indices, 0);
	}

	if (result >= GR_OK || context->vertices == nullptr || num_vertices == 0 || num_indices == 0)
	{
		return result;
	}

	// The vertices are not in a vertex buffer: copy them into an acquired one.
	// The copy is addressed by absolute vertex number, hence the bias.
	VertexBufferAcquire acquire;
	result = vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(context->vertices->vertex_format), num_vertices, &acquire);
	if (result < GR_OK)
	{
		return result;
	}

	const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
	vbuffer_manager->copy_vertex_data(static_cast<U8*>(acquire.lockptr) - start_vertex * vertex_size, acquire.vertex_format, context->vertices, start_vertex, num_vertices);
	vbuffer_manager->release_vertex_buffer(&acquire);

	return render_pipeline->draw_indexed_primitive_vb(type, acquire.vertex_buffer, acquire.lock_offset, num_vertices, indices, num_indices, 0);
}

GENRESULT IMaterialImpl::draw_two_sided(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	const GENRESULT result = draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);
	if (result < GR_OK || context->vertices == nullptr)
	{
		return result;
	}

	return draw_back_faces(context, type, start_vertex, num_vertices, start_index, num_indices);
}

GENRESULT IMaterialImpl::draw_alpha_tested(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags)
{
	const bool test = alpha_test && (im_rf_flags & IM_RF_NO_ALPHA_TEST) == 0;

	U32 old_ref = 0;
	U32 old_func = 0;
	U32 old_enable = 0;
	if (test)
	{
		render_pipeline->get_render_state(D3DRS_ALPHAREF, &old_ref);
		render_pipeline->set_render_state(D3DRS_ALPHAREF, 128);
		render_pipeline->get_render_state(D3DRS_ALPHAFUNC, &old_func);
		render_pipeline->set_render_state(D3DRS_ALPHAFUNC, D3DCMP_GREATER);
		render_pipeline->get_render_state(D3DRS_ALPHATESTENABLE, &old_enable);
		render_pipeline->set_render_state(D3DRS_ALPHATESTENABLE, TRUE);
	}

	const GENRESULT result = draw(context, type, start_vertex, num_vertices, start_index, num_indices, im_rf_flags);

	if (test)
	{
		render_pipeline->set_render_state(D3DRS_ALPHAREF, old_ref);
		render_pipeline->set_render_state(D3DRS_ALPHAFUNC, old_func);
		render_pipeline->set_render_state(D3DRS_ALPHATESTENABLE, old_enable);
	}

	return result;
}

GENRESULT IMaterialImpl::draw_back_faces(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices)
{
	// D3DCULL_* with the winding reversed.
	static const U32 reversed_cull[] = { 0, D3DCULL_NONE, D3DCULL_CCW, D3DCULL_CW };

	const VertexBufferDesc* vertices = context->vertices;

	VertexBufferAcquire acquire;
	GENRESULT result = vbuffer_manager->acquire_vertex_buffer(static_cast<D3DFORMAT>(vertices->vertex_format), num_vertices, &acquire);
	if (result < GR_OK)
	{
		return result;
	}

	const U32 vertex_size = MaterialFVF_SizeOf(acquire.vertex_format);
	vbuffer_manager->copy_vertex_data(static_cast<U8*>(acquire.lockptr) - start_vertex * vertex_size, acquire.vertex_format, context->vertices, start_vertex, num_vertices);

	if ((vertices->vertex_format & D3DFVF_NORMAL) != 0)
	{
		// The normal follows the position in the copied vertices.
		const U32 position_size = vertex_size - MaterialFVF_SizeOf(acquire.vertex_format & ~0xEu);
		U8* dst = static_cast<U8*>(acquire.lockptr) + position_size;

		if ((vertices->flags & VBD_F_INDEXED) != 0)
		{
			const U32* index = vertices->Ns.indices + start_vertex;
			for (U32 i = 0; i < num_vertices; i++, dst += vertex_size)
			{
				const float* src = reinterpret_cast<const float*>(static_cast<const U8*>(vertices->Ns.data) + vertices->Ns.stride * index[i]);
				float* normal = reinterpret_cast<float*>(dst);
				normal[0] = -src[0];
				normal[1] = -src[1];
				normal[2] = -src[2];
			}
		}
		else
		{
			const U32 src_size = MaterialFVF_SizeOf(vertices->vertex_format);
			const U8* src_ptr = static_cast<const U8*>(vertices->Ns.data) + start_vertex * src_size;
			for (U32 i = 0; i < num_vertices; i++, dst += vertex_size, src_ptr += src_size)
			{
				const float* src = reinterpret_cast<const float*>(src_ptr);
				float* normal = reinterpret_cast<float*>(dst);
				normal[0] = -src[0];
				normal[1] = -src[1];
				normal[2] = -src[2];
			}
		}
	}

	vbuffer_manager->release_vertex_buffer(&acquire);

	U32 cull_mode = D3DCULL_NONE;
	render_pipeline->get_render_state(D3DRS_CULLMODE, &cull_mode);
	render_pipeline->set_render_state(D3DRS_CULLMODE, reversed_cull[cull_mode & 3]);

	result = render_pipeline->draw_indexed_primitive_vb(type, acquire.vertex_buffer, acquire.lock_offset, num_vertices, context->indices + start_index, num_indices, 0);

	render_pipeline->set_render_state(D3DRS_CULLMODE, cull_mode);
	return result;
}
