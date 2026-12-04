#pragma once

#ifndef TEXTURELIBRARY_H
#define TEXTURELIBRARY_H

#include <map>
#include <vector>
#include <string>
#include <string.h>

#include "ITextureLibrary.h"

/*
 * TextureLibrary.h
 *
 * The DACOM "TextureLibrary" component, implementing ITextureLibrary2 (and thus
 * ITextureLibraryA). A plain DACOM component (the IDAComponent / aggregation
 * plumbing is supplied by the DAComponentAggregate<> wrapper); the registration
 * hooks are the hand-written Register_/Shutdown_TextureLibrary in
 * TextureLibrary.cpp (declared in ITextureLibrary.h).
 *
 * The implementation was ported from the original Freelancer-era TextureLibrary
 * (preserved in the Conquest tree). The texture database structs and the
 * archetype/instance bookkeeping live here because the component stores them
 * by value; the loader-only structs (ITL_TEXTUREIMAGEDATA / ITL_TEXTUREFORMATMAP)
 * are file-local to TextureLibrary.cpp and only forward declared here.
 */
#define CLSID_TextureLibrary "TextureLibrary"

// Render pipeline interface (RP9) - only ever referenced through a pointer here.
struct IRenderPipeline8B;

// Loader-only helper structs; full definitions are in TextureLibrary.cpp.
struct ITL_TEXTUREIMAGEDATA;
struct ITL_TEXTUREFORMATMAP;

// ------------------------------------------------------------------
// ITL_TEXTUREFRAME
//
// Textures are made up of at least one frame.  This is the internal frame
// record (distinct from the public ITL_TEXTUREFRAME_IRP).
//
struct ITL_TEXTUREFRAME
{
	U32		texture_id_idx;		// index into list of renderpipeline texture ids for this frame.
	float	u0, v0;
	float	u1, v1;

	ITL_TEXTUREFRAME( U32 id = 0, float _u0 = 0.00F, float _v0 = 0.00F, float _u1 = 1.00F, float _v1 = 1.00F )
	{
		set_id( id );
		set_rect( _u0, _v0, _u1, _v1 );
	}

	void set( ITL_TEXTUREFRAME &frame )
	{
		texture_id_idx = frame.texture_id_idx;
		u0 = frame.u0;
		v0 = frame.v0;
		u1 = frame.u1;
		v1 = frame.v1;
	}

	void set_id( U32 id = 0 )
	{
		texture_id_idx = id;
	}

	void set_rect( float _u0 = 0.00F, float _v0 = 0.00F, float _u1 = 1.00F, float _v1 = 1.00F )
	{
		u0 = _u0;
		v0 = _v0;
		u1 = _u1;
		v1 = _v1;
	}
};

struct ITL_TEXTUREOBJECT;

typedef std::vector<ITL_TEXTUREOBJECT*> OBJPTR_VECTOR;
typedef std::vector<ITL_TEXTUREFRAME>   FRAME_VECTOR;

// ------------------------------------------------------------------
// ITL_TEXTUREOBJECT
//
// Each texture has an associated texture object.  This holds the
// instance invariant (archetype) data.
//
struct ITL_TEXTUREOBJECT
{
	ITL_TEXTUREOBJECT();
	~ITL_TEXTUREOBJECT();

	HRESULT set_name( const char *name );
	HRESULT set_frame_rate( float fps );

	HRESULT set_frame_id( U32 frame_num, U32 texture_id_idx );
	HRESULT set_frame_rect( U32 frame_num, float _u0 = 0.00F, float _v0 = 0.00F, float _u1 = 1.00F, float _v1 = 1.00F );
	HRESULT set_frame_texture( U32 tcount, ITL_TEXTUREOBJECT* texture_object );

	ITL_TEXTUREOBJECT( const ITL_TEXTUREOBJECT& other )
	{
		texture_name = NULL;
		*this = other;
	}

	const ITL_TEXTUREOBJECT& operator = ( const ITL_TEXTUREOBJECT& other );

	char				*texture_name;
	int					ref_count;
	uintptr_t			rp_texture_id;			// if num_frames==1, this is the rp texture id
	float				frames_per_sec;			// default framerate

	FRAME_VECTOR		frames;
	OBJPTR_VECTOR		frame_texture_objs;

	void addref( void );
};

// ------------------------------------------------------------------
// ITL_TEXTUREOBJECTREF
//
// Each managed reference to a texture has an associated object reference.
// This holds the instance specific info for animated textures.
//
struct ITL_TEXTUREOBJECTREF
{
	ITL_TEXTUREOBJECTREF( void );

	HRESULT update( float dt );
	HRESULT get_frame( U32 the_frame_num, ITL_TEXTUREFRAME_IRP *out_frame );
	HRESULT set_frame_number( U32 frame_num );
	HRESULT set_frame_rate( float fps );
	HRESULT set_frame_time( float frame_time );

	void init( ITL_TEXTUREOBJECT* );

	// target 'texture' must persist as long as this object persists.
	ITL_TEXTUREOBJECT*	texture;
	float				local_frames_per_sec;
	const float			*frames_per_sec;		// either points to local_frames_per_sec, or texture->frames_per_sec
	float				frames_per_sec_mul;
	U32					frame_num;
	double				frame_running_time;
	double				total_running_time;
	int					ref_count;
	ITL_PLAYCOMMAND		play_mode;
};

// Case-insensitive ordering predicate for the texture-name map.
struct StrPred
{
	bool operator () ( const std::string& lhs, const std::string& rhs ) const
	{
		return _stricmp( lhs.c_str(), rhs.c_str() ) < 0;
	}
};

typedef std::map<ITL_TEXTURE_ID, ITL_TEXTUREOBJECT, std::less<ITL_TEXTURE_ID> >		ID_MAP;
typedef std::string																	TXM_NAME;
typedef std::map<TXM_NAME, ITL_TEXTURE_ID, StrPred>									NAME_MAP;
typedef std::map<U32, ITL_TEXTURE_ID, std::less<U32> >								CRC_MAP;
typedef std::map<ITL_TEXTURE_REF_ID, ITL_TEXTUREOBJECTREF, std::less<ITL_TEXTURE_REF_ID> > REF_ID_MAP;

// ------------------------------------------------------------------
// TextureLibrary
//
struct TextureLibrary : public ITextureLibrary2, public IAggregateComponent
{
	BEGIN_DACOM_MAP_INBOUND(TextureLibrary)
	DACOM_INTERFACE_ENTRY2(IID_ITextureLibraryA, ITextureLibraryA)
	DACOM_INTERFACE_ENTRY2(IID_ITextureLibrary2, ITextureLibrary2)
	DACOM_INTERFACE_ENTRY2(IID_IAggregateComponent, IAggregateComponent)
	END_DACOM_MAP()

	TextureLibrary( void );
	~TextureLibrary( void );

	// Called by the DACOM factory immediately after construction.
	GENRESULT init(AGGDESC* info);

	// ITextureLibraryA

	DEFMETHOD(set_library_state)(ITL_STATE state, U32 value);
	DEFMETHOD(get_library_state)(ITL_STATE state, U32* out_value);
	DEFMETHOD(load_library)(IFileSystem* IFS, U32* out_library_id);
	DEFMETHOD(load_texture)(IFileSystem* IFS, const char* texture_name);
	DEFMETHOD(free_library)(U32 library_id);
	DEFMETHOD(update)(U32 library_id, SINGLE dt);
	DEFMETHOD(set_library_name)(U32 library_id, const char* name);
	DEFMETHOD(get_library_name)(U32 library_id, char* out_name, U32 max_buf_size);
	DEFMETHOD(get_texture_id)(const char* texture_name, ITL_TEXTURE_ID* out_texture_id);
	DEFMETHOD(get_texture_id2)(CRCString* crc_texture_name /* $todo correct type here */, ITL_TEXTURE_ID* out_texture_id);
	DEFMETHOD(has_texture_id)(const char* texture_name);
	DEFMETHOD(add_ref_texture_id)(ITL_TEXTURE_ID texture_id, ITL_TEXTURE_REF_ID* out_texture_ref_id);
	DEFMETHOD(release_texture_id)(ITL_TEXTURE_ID texture_id);
	DEFMETHOD(add_ref_texture_ref)(ITL_TEXTURE_REF_ID texture_id);
	DEFMETHOD(release_texture_ref)(ITL_TEXTURE_REF_ID texture_ref_id);
	DEFMETHOD(get_texture_name)(ITL_TEXTURE_ID texture_id, char* out_texture_name, U32 max_buf_size);
	DEFMETHOD(set_texture_name)(ITL_TEXTURE_ID texture_id, const char* texture_name);
	DEFMETHOD(set_texture_frame_texture)(ITL_TEXTURE_ID texture_id, U32 txm_id_idx, uintptr_t rp_texture_id);
	DEFMETHOD(set_texture_frame_id)(ITL_TEXTURE_ID texture_id, U32 frame_num, U32 txm_id_idx);
	DEFMETHOD(set_texture_frame_rect)(ITL_TEXTURE_ID texture_id, U32 frame_num, float u0, float v0, float u1, float v1);
	DEFMETHOD(get_texture_frame)(ITL_TEXTURE_ID texture_id, U32 frame_num, ITL_TEXTUREFRAME_IRP* out_frame);
	DEFMETHOD(get_texture_format)(ITL_TEXTURE_ID texture_id, U32 frame_num, PFenum* out_texture_format);
	DEFMETHOD(set_texture_frame_rate)(ITL_TEXTURE_ID texture_id, float fps_rate);
	DEFMETHOD(get_texture_frame_rate)(ITL_TEXTURE_ID texture_id, float* out_fps_rate);
	DEFMETHOD(get_texture_frame_count)(ITL_TEXTURE_ID texture_id, U32* out_frame_count);
	DEFMETHOD(get_texture_ref_texture_id)(ITL_TEXTURE_REF_ID texture_ref_id, ITL_TEXTURE_ID* out_texture_id);
	DEFMETHOD(get_texture_ref_frame)(ITL_TEXTURE_REF_ID texture_ref_id, U32 frame_num, ITL_TEXTUREFRAME_IRP* out_frame);
	DEFMETHOD(set_texture_ref_frame_time)(ITL_TEXTURE_REF_ID texture_ref_id, float frame_time);
	DEFMETHOD(get_texture_ref_frame_time)(ITL_TEXTURE_REF_ID texture_ref_id, float* out_frame_time);
	DEFMETHOD(set_texture_ref_frame_num)(ITL_TEXTURE_REF_ID texture_ref_id, U32 frame_num);
	DEFMETHOD(get_texture_ref_frame_num)(ITL_TEXTURE_REF_ID texture_ref_id, U32* out_frame_num);
	DEFMETHOD(set_texture_ref_frame_rate)(ITL_TEXTURE_REF_ID texture_ref_id, float fps_rate);
	DEFMETHOD(get_texture_ref_frame_rate)(ITL_TEXTURE_REF_ID texture_ref_id, float* out_fps_rate);
	DEFMETHOD(set_texture_ref_play_mode)(ITL_TEXTURE_REF_ID texture_ref_id, ITL_PLAYCOMMAND play_command);
	DEFMETHOD(get_texture_ref_play_mode)(ITL_TEXTURE_REF_ID texture_ref_id, ITL_PLAYCOMMAND* out_play_command);
	DEFMETHOD(update_texture_ref)(ITL_TEXTURE_REF_ID texture_ref_id, SINGLE dt);
	DEFMETHOD(get_texture_count)(U32* out_num_textures);
	DEFMETHOD(get_texture)(U32 texture_num, ITL_TEXTURE_ID* out_texture_id);

	// ITextureLibrary2

	DEFMETHOD(sub_6EC2300)(ITL_TEXTURE_REF_ID texture_ref_id, void*);
	DEFMETHOD(sub_6EC23A0)(ITL_TEXTURE_REF_ID texture_ref_id, DWORD, void*);
	DEFMETHOD(sub_6EC2490)(ITL_TEXTURE_REF_ID texture_ref_id, DWORD);
	DEFMETHOD(sub_6EC2680)(ITL_TEXTURE_REF_ID texture_ref_id, void*);
	DEFMETHOD(choose_texture_format)(const PFenum* src_format, PFenum* out_format);
	DEFMETHOD(sub_6EC1950)(void*);

	// IAggregateComponent

	DEFMETHOD(Initialize)(void);

protected:	// internal texture-loading and bookkeeping helpers

	HRESULT massage_texture_dimension( U32 width, U32 height, U32 &out_width, U32 &out_height );
	HRESULT choose_texture_format( ITL_TEXTUREIMAGEDATA *data, PFenum *out_pf );
	HRESULT choose_texture_format( PFenum src_pf, PFenum *out_pf );

	U32 get_lod_load_skip( U32 &width, U32 &height );

	HRESULT load_texture_format( IFileSystem *IFS, PixelFormat *out_format, char *out_format_dir, U32 max_len );
	HRESULT load_texture_mipmap_count( IFileSystem *IFS, U32 *out_mipmap_count );
	HRESULT load_texture_image( IFileSystem *IFS, ITL_TEXTUREIMAGEDATA &defaults, ITL_TEXTUREIMAGEDATA **out_data );

	HRESULT load_texture_normal( IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID&, bool boost_ref );
	HRESULT load_texture_normal_old( IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID&, bool boost_ref );
	HRESULT load_texture_normal_new( IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID&, bool boost_ref );
	HRESULT load_texture_normal_1_6( IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID&, bool boost_ref );

	// Freelancer's formats. These only create the render pipeline texture and
	// return GR_DATA_NOT_FOUND when the texture is not in that format.
	GENRESULT load_texture_dds( IFileSystem *IFS, const char* texture_name, uintptr_t& rp_id );
	GENRESULT load_dds_mips( const char* texture_name, const void* file_data, U32 file_size, uintptr_t& rp_id );
	GENRESULT load_texture_cube( IFileSystem *IFS, uintptr_t& rp_id );

	HRESULT load_texture_extref( IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID& hndl, bool boost_ref );
	HRESULT load_texture_extref_normal( const char *filename, const char *fullpath, IFileSystem *IFS, const char*, ITL_TEXTURE_ID&, bool boost_ref );
	HRESULT load_texture_extref_animated( const char *filename, const char *fullpath, IFileSystem *IFS, const char* texture_name, ITL_TEXTURE_ID& hndl, bool boost_ref );

	HRESULT load_texture_animated( IFileSystem *Parent_IFS, IFileSystem *Anim_IFS, const char* texture_name, ITL_TEXTURE_ID&, bool boost_ref );

	HRESULT initialize_texture_format_maps( void );
	HRESULT clear_texture_format_maps( void );
	HRESULT add_texture_format_map( int bpp, int r, int g, int b, int a, int alpha, U32 texture_class_fourcc, ITL_TEXTUREFORMATMAP **out );

	void relref_texture( ITL_TEXTUREOBJECT* texture, bool remove_at_zero );
	int  _release_texture_ref( ITL_TEXTURE_REF_ID texture_ref_id );

	HRESULT get_pipe_info( void );
	HRESULT load_guts( U32 uMipLevelSet, IFileSystem* IFS, ITL_TEXTUREIMAGEDATA& overrides, U32 uM, uintptr_t& rp_id );
	bool build_normal_object( uintptr_t rp_id, const char* tname, ITL_TEXTURE_ID& result, bool boost_ref );

	GENRESULT load_texture( IFileSystem *IFS, const char *texture_name, ITL_TEXTURE_ID& hndl, bool boost_ref );

	void insert_name( const char* name, ITL_TEXTURE_ID hndl );

#ifndef NDEBUG
	void dump( void );
	void walk( void );
#endif

#ifndef FINAL_RELEASE
	void report( void ) const;
#endif

protected:	// component state

	bool					got_pipe_info;
	IRenderPipeline8B		*render_pipe;

	IDAComponent			*system_services;

	char					*extref_path;

	U32						library_state[ITL_STATE_MAX];

	U32						irp_needs_square;
	U32						irp_max_texture_width;
	U32						irp_max_texture_height;

	ITL_TEXTUREFORMATMAP	*texture_format_maps;
	U32						num_texture_format_maps;

	mutable ID_MAP			id_map;		// maps ITL_TEXTURE_IDs to ITL_TEXTUREOBJECTs
	NAME_MAP				name_map;	// maps strings to ITL_TEXTURE_IDs
	CRC_MAP					crc_map;	// maps the CRC of each name in name_map to its ITL_TEXTURE_ID

	U32						next_texture_id;	// ever-increasing ID generator

	REF_ID_MAP				ref_map;	// maps ITL_TEXTURE_REF_IDs to reference objects
	U32						next_ref_id;		// ever-increasing ID generator

	// A library returned by load_library: the references it holds on the
	// textures it loaded.
	struct Library
	{
		std::string						name;
		std::vector<ITL_TEXTURE_REF_ID>	refs;
	};

	std::map<U32, Library>	libraries;			// keyed by library id
	U32						next_library_id;	// ever-increasing ID generator, starts at 1
};

/*
 * Component registration hooks, invoked from shading.dll's entry point
 * (DllMain.cpp). SHADING_DEC is the host module's export/import decoration.
 */
extern "C"
{
	SHADING_DEC void Register_TextureLibrary();
	SHADING_DEC void Shutdown_TextureLibrary();
}

#endif // TEXTURELIBRARY_H
