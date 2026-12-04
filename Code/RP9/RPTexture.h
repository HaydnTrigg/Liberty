#pragma once

#ifndef __RPTEXTURE_H__
#define __RPTEXTURE_H__

#include <DACOM.h>
#include "D3D8Compat.h"
//--------------------------------------------------------------------------//
//----------------------------IRPTexture Interface--------------------------//
//--------------------------------------------------------------------------//

typedef struct IRPTexture* LPRPTEXTURE;
DECLARE_HANDLE(IRP_TEXTUREHANDLE);
#define IRP_INVALID_TEXURE_HANDLE ((IRP_TEXTUREHANDLE)-1)

struct IFileSystem;

// The information of an image file in memory (load_dds_info): D3DX's
// D3DXIMAGE_INFO, which the shipped DLL fills in.
struct DDSInfo
{
	U32 Width;
	U32 Height;
	U32 Depth;
	DWORD MipMapCount;
	D3DFORMAT Format;
	DWORD ResourceType;		// D3DRTYPE_TEXTURE or D3DRTYPE_CUBETEXTURE
	DWORD ImageFileFormat;	// D3DXIFF_DDS (4)
};

#define IID_IRPTexture DACOM_MAKE_IID("IRPTexture")
struct DACOM_NO_VTABLE IRPTexture : public IDAComponent
{
	// IDAComponent methods

	DEFMETHOD(QueryInterface)(const C8* interface_name, void** instance) = 0;
	DEFMETHOD_(U32, AddRef)(void) = 0;
	DEFMETHOD_(U32, Release)(void) = 0;

	// IRPTexture methods

	DEFMETHOD(print_screen)(IFileSystem* IFS, const char* child);
	DEFMETHOD(load_texture)(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture);
	DEFMETHOD(load_surface_from_file)(UNKNOWN* a2_interface, UNKNOWN a3, UNKNOWN a4, UNKNOWN a5);
	DEFMETHOD(load_dds_info)(DDSInfo* out_info, DWORD membytesize, void* mapped_file_mem);
	DEFMETHOD(load_cubemap)(IFileSystem* IFS, const char* child, IRP_TEXTUREHANDLE* out_htexture);
};

#endif
