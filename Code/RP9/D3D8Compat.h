#pragma once
#ifndef __D3D8COMPAT_H__
#define __D3D8COMPAT_H__

#include <d3d9.h>

#include <stddef.h>

/*
 * D3D8Compat.h
 *
 * The Direct3D 8 names of the render pipeline's vocabulary that Direct3D 9
 * no longer has. The pipeline's interfaces (RenderPipeline.h and the headers
 * that come with it) and their clients speak Direct3D 8: lights, materials and
 * viewports of version 8, the render states and texture stage states of
 * version 8 with their version 8 numbers. RP9.dll draws with Direct3D 9 and
 * translates; this header gives the clients the names they use on top of the
 * Windows SDK's d3d9.h.
 *
 * - Structures with the same layout in Direct3D 9 are its types under the old
 *   names. The others (the device caps and the adapter identifier of
 *   RPDEVICEINFO) are defined as Direct3D 8 had them; the pipeline converts.
 * - The render states and texture stage states Direct3D 9 dropped or moved
 *   keep their Direct3D 8 numbers. Direct3D 9 left those numbers unused, so
 *   the pipeline tells them apart from its own states by number.
 */

//--------------------------------------------------------------------------//
// Structures
//--------------------------------------------------------------------------//

// The same layout in both versions.
typedef D3DLIGHT9 D3DLIGHT8;
typedef D3DMATERIAL9 D3DMATERIAL8;
typedef D3DVIEWPORT9 D3DVIEWPORT8;

// Direct3D packs its structures to 4 bytes.
#pragma pack(push, 4)

// The description of an adapter (Direct3D 9 added DeviceName after
// Description).
struct D3DADAPTER_IDENTIFIER8
{
	char Driver[MAX_DEVICE_IDENTIFIER_STRING];
	char Description[MAX_DEVICE_IDENTIFIER_STRING];
	LARGE_INTEGER DriverVersion;
	DWORD VendorId;
	DWORD DeviceId;
	DWORD SubSysId;
	DWORD Revision;
	GUID DeviceIdentifier;
	DWORD WHQLLevel;
};

// The device caps: the first members of D3DCAPS9 (whose last one,
// PixelShader1xMaxValue, was MaxPixelShaderValue).
struct D3DCAPS8
{
	// Device Info
	D3DDEVTYPE DeviceType;
	UINT AdapterOrdinal;

	// Caps from DX7 Draw
	DWORD Caps;
	DWORD Caps2;
	DWORD Caps3;
	DWORD PresentationIntervals;

	// Cursor Caps
	DWORD CursorCaps;

	// 3D Device Caps
	DWORD DevCaps;

	DWORD PrimitiveMiscCaps;
	DWORD RasterCaps;
	DWORD ZCmpCaps;
	DWORD SrcBlendCaps;
	DWORD DestBlendCaps;
	DWORD AlphaCmpCaps;
	DWORD ShadeCaps;
	DWORD TextureCaps;
	DWORD TextureFilterCaps;			// D3DPTFILTERCAPS for textures
	DWORD CubeTextureFilterCaps;		// D3DPTFILTERCAPS for cube textures
	DWORD VolumeTextureFilterCaps;		// D3DPTFILTERCAPS for volume textures
	DWORD TextureAddressCaps;			// D3DPTADDRESSCAPS for textures
	DWORD VolumeTextureAddressCaps;		// D3DPTADDRESSCAPS for volume textures

	DWORD LineCaps;						// D3DLINECAPS

	DWORD MaxTextureWidth, MaxTextureHeight;
	DWORD MaxVolumeExtent;

	DWORD MaxTextureRepeat;
	DWORD MaxTextureAspectRatio;
	DWORD MaxAnisotropy;
	float MaxVertexW;

	float GuardBandLeft;
	float GuardBandTop;
	float GuardBandRight;
	float GuardBandBottom;

	float ExtentsAdjust;
	DWORD StencilCaps;

	DWORD FVFCaps;
	DWORD TextureOpCaps;
	DWORD MaxTextureBlendStages;
	DWORD MaxSimultaneousTextures;

	DWORD VertexProcessingCaps;
	DWORD MaxActiveLights;
	DWORD MaxUserClipPlanes;
	DWORD MaxVertexBlendMatrices;
	DWORD MaxVertexBlendMatrixIndex;

	float MaxPointSize;

	DWORD MaxPrimitiveCount;			// max number of primitives per DrawPrimitive call
	DWORD MaxVertexIndex;
	DWORD MaxStreams;
	DWORD MaxStreamStride;				// max stride for SetStreamSource

	DWORD VertexShaderVersion;
	DWORD MaxVertexShaderConst;			// number of vertex shader constant registers

	DWORD PixelShaderVersion;
	float MaxPixelShaderValue;			// max value of pixel shader arithmetic component
};
static_assert(offsetof(D3DCAPS8, MaxPixelShaderValue) == offsetof(D3DCAPS9, PixelShader1xMaxValue));

#pragma pack(pop)

// Every Direct3D 9 device can render to a window; Direct3D 8 reported it.
#define D3DCAPS2_CANRENDERWINDOWED 0x00080000L

//--------------------------------------------------------------------------//
// Render states
//--------------------------------------------------------------------------//

inline constexpr D3DRENDERSTATETYPE D3DRS_LINEPATTERN = D3DRENDERSTATETYPE(10);				// D3DLINEPATTERN
inline constexpr D3DRENDERSTATETYPE D3DRS_ZVISIBLE = D3DRENDERSTATETYPE(30);				// TRUE to enable z checking
inline constexpr D3DRENDERSTATETYPE D3DRS_EDGEANTIALIAS = D3DRENDERSTATETYPE(40);			// TRUE to antialias lines (D3DRS_ANTIALIASEDLINEENABLE)
inline constexpr D3DRENDERSTATETYPE D3DRS_ZBIAS = D3DRENDERSTATETYPE(47);					// 0 - 16 (D3DRS_DEPTHBIAS)
inline constexpr D3DRENDERSTATETYPE D3DRS_SOFTWAREVERTEXPROCESSING = D3DRENDERSTATETYPE(153);	// (SetSoftwareVertexProcessing)
inline constexpr D3DRENDERSTATETYPE D3DRS_PATCHSEGMENTS = D3DRENDERSTATETYPE(164);			// float segments of N-patches (SetNPatchMode)
inline constexpr D3DRENDERSTATETYPE D3DRS_POSITIONORDER = D3DRS_POSITIONDEGREE;
inline constexpr D3DRENDERSTATETYPE D3DRS_NORMALORDER = D3DRS_NORMALDEGREE;

//--------------------------------------------------------------------------//
// Texture stage states
//--------------------------------------------------------------------------//

// The sampler states of Direct3D 9 (D3DSAMP_*), set per texture stage in
// Direct3D 8.
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_ADDRESSU = D3DTEXTURESTAGESTATETYPE(13);		// D3DTEXTUREADDRESS for U coordinate
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_ADDRESSV = D3DTEXTURESTAGESTATETYPE(14);		// D3DTEXTUREADDRESS for V coordinate
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_BORDERCOLOR = D3DTEXTURESTAGESTATETYPE(15);	// D3DCOLOR
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MAGFILTER = D3DTEXTURESTAGESTATETYPE(16);		// D3DTEXTUREFILTER filter to use for magnification
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MINFILTER = D3DTEXTURESTAGESTATETYPE(17);		// D3DTEXTUREFILTER filter to use for minification
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MIPFILTER = D3DTEXTURESTAGESTATETYPE(18);		// D3DTEXTUREFILTER filter to use between mipmaps during minification
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MIPMAPLODBIAS = D3DTEXTURESTAGESTATETYPE(19);	// float Mipmap LOD bias
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MAXMIPLEVEL = D3DTEXTURESTAGESTATETYPE(20);	// DWORD 0..(n-1) LOD index of largest map to use (0 == largest)
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_MAXANISOTROPY = D3DTEXTURESTAGESTATETYPE(21);	// DWORD maximum anisotropy
inline constexpr D3DTEXTURESTAGESTATETYPE D3DTSS_ADDRESSW = D3DTEXTURESTAGESTATETYPE(25);		// D3DTEXTUREADDRESS for W coordinate

//--------------------------------------------------------------------------//
// Presentation
//--------------------------------------------------------------------------//

// Copies the back buffer at the vertical retrace (Direct3D 9: D3DSWAPEFFECT_COPY
// with a presentation interval).
inline constexpr D3DSWAPEFFECT D3DSWAPEFFECT_COPY_VSYNC = D3DSWAPEFFECT(4);

#endif // __D3D8COMPAT_H__
