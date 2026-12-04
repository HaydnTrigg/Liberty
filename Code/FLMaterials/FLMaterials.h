#pragma once

#ifndef FLMATERIALS_H
#define FLMATERIALS_H

#include <DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <EngBase/IEngine.h>
#include <Shading/Materials/IMaterialImpl.h>

/*
 * FLMaterials.h
 *
 * What the parts of flmaterials.dll share: the engine and the instance values
 * of the FLAppearance component (FLAppearance.cpp), which the materials read,
 * the forwarding of an override material to the material of the face group it
 * draws (FLMaterials.cpp), the visible counter (VisibleCounterMaterial.cpp)
 * and the state lists and vertex layout helpers the materials use on top of
 * the ones of IMaterialImpl.
 *
 * The materials are built on the base every Freelancer material shares
 * (Shading's IMaterialImpl, compiled into this DLL as well).
 */

//--------------------------------------------------------------------------//
// FLAppearance (FLAppearance.cpp)
//--------------------------------------------------------------------------//

// The engine the FLAppearance component was initialised by (NULL before).
IEngine* GetAppearanceEngine(void);

// The value IFLAppearance::set_value gave the root of the instance (the root
// is looked up when the engine is known). False when it has none.
bool GetRootInstanceValue(INSTANCE_INDEX instance, uintptr_t* value);

//--------------------------------------------------------------------------//
// The face group's own material (FLMaterials.cpp)
//--------------------------------------------------------------------------//

/*
 * The override materials draw a face group with the material it was built
 * with (MaterialContext::material) and change the render state around it. A
 * batched material's own apply / unapply / render only queue the draw, so its
 * wrapped material is called instead (IBatchedMaterial::super_*). The context
 * and its material must be set.
 */
bool IsBatchedMaterial(IMaterial* material);
GENRESULT ApplyGroupMaterial(MaterialContext* context);
GENRESULT UnapplyGroupMaterial(MaterialContext* context);
GENRESULT RenderGroupMaterial(MaterialContext* context, D3DPRIMITIVETYPE type, U32 start_vertex, U32 num_vertices, U32 start_index, U32 num_indices, U32 im_rf_flags);

//--------------------------------------------------------------------------//
// VisibleCounterMaterial (VisibleCounterMaterial.cpp)
//--------------------------------------------------------------------------//

// What the visible counter material was asked to draw since the last reset:
// counts[0] the draw calls, counts[1] the indices, counts[2] the vertices.
void ResetVisibleCounts(void);
void GetVisibleCounts(U32* counts);

//--------------------------------------------------------------------------//
// State lists (FLMaterials.cpp; the others are IMaterialImpl's)
//--------------------------------------------------------------------------//

// Render states: unlit, no specular, opaque.
extern const MaterialState g_renderUnlitOpaque[];
// Render states: unlit, no specular, SRCALPHA / INVSRCALPHA blending.
extern const MaterialState g_renderUnlitAlphaBlend[];
// Stage states: the texture multiplied over the stage below (colour and alpha).
extern const MaterialState g_stageModulateCurrent[];

//--------------------------------------------------------------------------//
// Vertex layout
//--------------------------------------------------------------------------//

// Where the diffuse colour and the texture coordinates of a vertex of the
// format start (the sizes of the parts before them, MaterialFVF_SizeOf).
inline U32 MaterialFVF_ColorOffset(U32 fvf)
{
	return MaterialFVF_SizeOf(fvf & (D3DFVF_POSITION_MASK | D3DFVF_NORMAL));
}

inline U32 MaterialFVF_TexCoordOffset(U32 fvf)
{
	return MaterialFVF_SizeOf(fvf & (D3DFVF_POSITION_MASK | D3DFVF_NORMAL | D3DFVF_DIFFUSE | D3DFVF_SPECULAR));
}

#endif // FLMATERIALS_H
