#pragma once

#ifndef IMATERIALIMPL_H
#define IMATERIALIMPL_H

#include <IMaterial.h>
#include <ITextureLibrary.h>

#include <RP9/RenderPipeline.h>
#include <RP9/RPDraw.h>
#include <RP9/VertexBufferManager.h>

/*
 * IMaterialImpl.h
 *
 * The implementation shared by every shading.dll material (dalibs
 * include/IMaterialImpl.h in the shipped build). A material is described by a
 * static table of MATERIAL_OPTIONs (get_material_options) plus a pointer to the
 * member each option is stored in (get_material_option_ptr); loading, saving,
 * the option accessors and the texture bookkeeping are all driven by that
 * table. A material class supplies the table, its type name and flags and the
 * render state it needs (verify / apply / unapply / render).
 *
 * The virtual methods after IMaterial keep the order of the shipped vtable.
 */

// One texture of a material: one MOV_TEXTURE_NAME option, in option order.
struct MaterialTexture
{
	char*					name;			// texture name option value (operator new)
	ITL_TEXTURE_REF_ID		ref;			// texture library reference, ITL_INVALID_REF_ID when unconnected
	ITL_TEXTUREFRAME_IRP	frame;			// current frame; rp_texture_id is 0 when unconnected
	U32						wrap_mode;		// "Texture Wrap Mode" option; apply uses (wrap_mode - 4) as the texcoord set
	U32						address_u;		// D3DTADDRESS_* - 1
	U32						address_v;		// D3DTADDRESS_* - 1
	bool					static_frame;	// single-frame texture: frame is fetched once in verify_textures
};

// A list of render states (or texture stage states), ended by a zero state.
struct MaterialState
{
	U32 state;
	U32 value;
};

// Sets a render state and puts the previous value back when it goes out of
// scope.
struct ScopedRenderState
{
	ScopedRenderState(IRenderPipeline8B* render_pipeline, D3DRENDERSTATETYPE state, U32 value) :
		render_pipeline(render_pipeline),
		state(state),
		old_value(0)
	{
		render_pipeline->get_render_state(state, &old_value);
		render_pipeline->set_render_state(state, value);
	}

	~ScopedRenderState()
	{
		render_pipeline->set_render_state(state, old_value);
	}

	IRenderPipeline8B*	render_pipeline;
	D3DRENDERSTATETYPE	state;
	U32					old_value;
};

struct IMaterialImpl : public IMaterial
{
	IMaterialImpl();

	// *** IMaterial methods ***

	DEFMETHOD(initialize)(IDAComponent* system_container) override;
	DEFMETHOD(load_from_filesystem)(IFileSystem* IFS) override;
	DEFMETHOD(write_to_filesystem)(IFileSystem* IFS) override;
	DEFMETHOD(verify)(U32 max_num_passes, float max_detail_level) override;
	DEFMETHOD(update)(float dt) override;
	DEFMETHOD(apply)(MaterialContext* context) override;
	DEFMETHOD(unapply)(MaterialContext* context) override;
	DEFMETHOD(render)(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags) override;
	DEFMETHOD(set_name)(const char* new_name) override;
	DEFMETHOD(get_name)(char* out_name, U32 max_name_len) override;
	DEFMETHOD(get_type)(char* out_type, U32 max_type_len) override;
	DEFMETHOD(get_num_passes)(U32* out_num_passes) override;
	DEFMETHOD(get_num_material_options)(U32* out_num_options) override;
	DEFMETHOD(get_material_option)(U32 option_index, MATERIAL_OPTION* out_option) override;
	DEFMETHOD(get_material_option_value)(U32 option_index, MATERIAL_OPTION_VALUE* out_value) override;
	DEFMETHOD(set_material_option_value)(U32 option_index, const MATERIAL_OPTION_VALUE* value) override;

	// *** IMaterialImpl methods (shipped vtable order) ***

	// Releases the texture references and frees the textures and the name.
	virtual ~IMaterialImpl();

	// Called by the DACOM factory immediately after construction.
	virtual GENRESULT init(AGGDESC* desc);

	// Sets the material's render and texture stage states for a check by the
	// render pipeline (WireMaterial2's verify). Does nothing here.
	DEFMETHOD(set_states)(void);

	// Connects every texture to the texture library and works out the alpha
	// flags from the first texture.
	virtual GENRESULT verify_textures(void);

	// Checks an option value against the option's type and min / max.
	virtual bool validate_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value);

	// Stores an option value in the member get_material_option_ptr names.
	virtual BOOL set_material_option(U32 option_index, const MATERIAL_OPTION* option, const MATERIAL_OPTION_VALUE* value);

	// Returns the option count and, when out_options is not NULL, the table.
	virtual U32 get_material_options(MATERIAL_OPTION** out_options);

	// Returns the member an option is stored in (NULL when out of range).
	virtual void* get_material_option_ptr(U32 option_index);

protected:

	// Recomputes alpha_blend / alpha_test from the diffuse alpha and the pixel
	// format of the first texture. Returns alpha_blend.
	BOOL update_alpha_flags(void);

	// Applies a zero-terminated state list.
	void set_render_states(const MaterialState* states);
	void set_texture_stage_states(U32 stage, const MaterialState* states);

	// Binds a material texture to a stage: texture, texcoord set, address modes.
	void set_stage_texture(U32 stage, const MaterialTexture& texture);

	// Scales the texture coordinates of a stage by a detail texture's tile rate.
	void set_stage_tile_rate(U32 stage, float tile_rate);

	// Undoes what a detail texture stage leaves behind: stage 1 disabled and
	// back on its own texture coordinate set, the texture transforms of stages
	// 0 and 1 off.
	void reset_detail_stage(void);

	// Gives a texture's library reference back, leaving it unconnected.
	void disconnect_texture(MaterialTexture& texture);

	// Turns per-vertex colour on / off when the context's vertices carry one.
	void set_color_vertex(MaterialContext* context, U32 enable);

	// The shared draw path of render: IRPDraw when the buffers are prebound,
	// the context's vertex buffer otherwise, falling back to copying the
	// vertices into an acquired vertex buffer.
	GENRESULT draw(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags);

	// The second pass of the two-sided ("Two") materials: the vertices are
	// copied with their normals negated and drawn with the cull mode reversed.
	GENRESULT draw_back_faces(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices);

	// draw(), followed by draw_back_faces() when it worked and the context has
	// a vertex description: the render of most two-sided materials.
	GENRESULT draw_two_sided(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags);

	// Wraps draw() in the alpha test 1-bit alpha textures need (alpha_test set
	// and IM_RF_NO_ALPHA_TEST clear): ALPHAREF 128, ALPHAFUNC GREATER.
	GENRESULT draw_alpha_tested(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags);

	IRenderPipeline8B*		render_pipeline;	// held without a reference, like the others
	ITextureLibraryA*		texture_library;
	IVertexBufferManager*	vbuffer_manager;
	IRPDraw*				render_pipeline_draw;

	char*					name;				// lowercased, at most 63 characters
	MaterialTexture*		textures;
	U32						num_textures;

	D3DMATERIAL8			d3d_material;

	bool					alpha_blend;		// translucent: diffuse alpha < 1 or a texture with real alpha
	bool					alpha_test;			// first texture has 1-bit alpha
};

//--------------------------------------------------------------------------//
// Option table helpers
//--------------------------------------------------------------------------//

// Frees a value's string / releases its component and zeroes its data. The
// type is left alone.
void MaterialOptionValue_Clear(MATERIAL_OPTION_VALUE* value);

// Deep copy (strings are duplicated on the process heap, components AddRef'd).
void MaterialOptionValue_Copy(MATERIAL_OPTION_VALUE* dst, const MATERIAL_OPTION_VALUE* src);

// Sets a value from "raw" data the way the shipped tables are built: the data
// is the value itself for MOV_U32 / MOV_U32_EX / MOV_WRAP_MODE /
// MOV_ADDRESS_MODE, a pointer to float(s) for MOV_FLOAT / MOV_FLOAT3 /
// MOV_FLOAT4, the string for MOV_STRING / MOV_TEXTURE_NAME and the component
// for MOV_COMPONENT.
void MaterialOptionValue_Set(MATERIAL_OPTION_VALUE* value, U32 type, const void* data);

// Fills one option of a table.
void MaterialOption_Set(MATERIAL_OPTION* option, U32 type, U32 flags, const char* name, const char* description, const void* default_data, const void* min_data, const void* max_data);

// A material's static option table. The values own heap strings, so the
// table clears them when the module unloads.
template <U32 COUNT>
struct MaterialOptionTable
{
	MATERIAL_OPTION options[COUNT];

	MaterialOptionTable() : options{}
	{
	}

	~MaterialOptionTable()
	{
		for (MATERIAL_OPTION& option : options)
		{
			MaterialOptionValue_Clear(&option.default_value);
			MaterialOptionValue_Clear(&option.min_value);
			MaterialOptionValue_Clear(&option.max_value);
		}
	}

	// The shipped tables are filled on first use, keyed on the first option.
	bool initialized() const
	{
		return options[0].default_value.type != MOV_NONE;
	}
};

// Name of a texture option that is not set.
#define MATERIAL_TEXTURE_NONE			"(None)"

// MaterialTexture::wrap_mode default: the first texture coordinate set.
#define MATERIAL_WRAP_MODE_DEFAULT		4

// MaterialTexture::address_u / address_v are D3DTADDRESS_* - 1; zero is wrap.
#define MATERIAL_ADDRESS_CLAMP			2

// MaterialOption_Set data for the option types whose data is the value itself.
#define MATERIAL_OPTION_U32(value)		reinterpret_cast<const void*>(static_cast<UINT_PTR>(value))

// Common option defaults and ranges.
extern const float g_materialOptionZero[4];		// 0, 0, 0, 0
extern const float g_materialOptionOne[4];		// 1, 1, 1, 1
extern const float g_materialOptionColorMax[4];	// 10, 10, 10, 10: a colour that may be overbright
extern const float g_materialOptionFloatMin[4];	// -FLT_MAX: no lower limit
extern const float g_materialOptionFloatMax[4];	// FLT_MAX: no upper limit
extern const float g_materialOptionTileRate;	// 4: default tile rate of a detail texture

//--------------------------------------------------------------------------//
// Common state lists
//--------------------------------------------------------------------------//

// Stage states: modulate texture with diffuse (colour and alpha).
extern const MaterialState g_stageModulate[];
// Stage states: the texture alone (colour and alpha).
extern const MaterialState g_stageSelectTexture[];
// Stage states: a detail texture multiplied over the stage below, doubled.
extern const MaterialState g_stageDetail[];
// Stage states: stage disabled.
extern const MaterialState g_stageDisable[];
// Render states: lit, no specular, opaque.
extern const MaterialState g_renderOpaque[];
// Render states: lit, no specular, SRCALPHA / INVSRCALPHA blending.
extern const MaterialState g_renderAlphaBlend[];
// Render states: per-vertex colour off.
extern const MaterialState g_renderNoColorVertex[];

// Apply a zero-terminated state list to a render pipeline (the members
// set_render_states / set_texture_stage_states use the material's own).
void MaterialState_SetRenderStates(IRenderPipeline8B* render_pipeline, const MaterialState* states);
void MaterialState_SetTextureStageStates(IRenderPipeline8B* render_pipeline, U32 stage, const MaterialState* states);

//--------------------------------------------------------------------------//
// File helpers
//--------------------------------------------------------------------------//

// Read / write an option file in a material's file system. Each returns S_OK
// only when the whole value was transferred.
HRESULT MaterialFile_ReadU32(IFileSystem* IFS, const char* file_name, U32* out_value);
HRESULT MaterialFile_ReadFloat(IFileSystem* IFS, const char* file_name, float* out_value);
HRESULT MaterialFile_ReadFloats(IFileSystem* IFS, const char* file_name, U32 count, float* out_values, U32* out_count = nullptr);
// Reads a whole file (size 0) or its first size bytes into a new[] buffer.
HRESULT MaterialFile_ReadAlloc(IFileSystem* IFS, const char* file_name, U32 size, void** out_buffer);
HRESULT MaterialFile_WriteU32(IFileSystem* IFS, const char* file_name, const U32* value);
HRESULT MaterialFile_WriteFloats(IFileSystem* IFS, const char* file_name, U32 count, const float* values);
HRESULT MaterialFile_Write(IFileSystem* IFS, const char* file_name, U32 size, const void* buffer);

// Size in bytes of a vertex of the given FVF, computed as the shipped code
// does (XYZB2 / XYZB3 positions come out as zero bytes).
U32 MaterialFVF_SizeOf(U32 fvf);
// The texture coordinate part of MaterialFVF_SizeOf.
U32 MaterialFVF_SizeOfTexCoords(U32 fvf);

#endif // IMATERIALIMPL_H
