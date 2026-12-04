#pragma once

#ifndef ALCHEMYINTERNAL_H
#define ALCHEMYINTERNAL_H

#include <DACOM.h>
#include <TComponent.h>
#include <TSmartPointer.h>
#include <RP9/RenderPipeline.h>
#include <RP9/RPVertexBuffer.h>
#include <RP9/RPIndexBuffer.h>
#include <RP9/RPDraw.h>
#include <Shading/ITextureLibrary.h>

#include "IAlchemy.h"

/*
 * AlchemyInternal.h
 *
 * What the units of alchemy.dll share: the render services every appearance
 * draws through, the draw state of the frame, the registration of the
 * library's DACOM classes and the set-up of the appearances' particle pools.
 */

//--------------------------------------------------------------------------//
// Render services
//--------------------------------------------------------------------------//
//
// The Alchemy component takes them from its outer object when it is created
// (Alchemy::init) and keeps no reference: the outer object owns them for the
// life of the process. Defined in ALIL/ImpFxDrawContext.cpp.
//

extern IAlchemy*			g_fxAlchemy;			// the component (its vertex buffer handle)
extern ITextureLibraryA*	g_fxTextures;
extern IRenderPipeline8B*	g_fxPipeline;
extern IRPVertexBuffer*		g_fxVertexBuffer;
extern IRPIndexBuffer*		g_fxIndexBuffer;
extern IRPDraw*				g_fxDraw;

// The handle of the dynamic vertex buffer the last ALDrawContext::Begin
// locked, and the most vertices / indices one batch may lock (the largest
// appearance pool needs that many; FxSetMaxVertices / FxSetMaxIndices).
extern uintptr_t			g_fxVertexBufferHandle;
extern int					g_fxMaxVertices;
extern int					g_fxMaxIndices;

//--------------------------------------------------------------------------//
// The draw state of the frame (Alchemy.cpp)
//--------------------------------------------------------------------------//

// What the appearances drew since IAlchemy::begin (IAlchemy::get_statistics).
extern FxDrawStatistics		g_fxStatistics;

// The camera IAlchemy::draw / IFxEffect::draw is drawing for.
extern ICamera*				g_fxCamera;

// IAlchemy::set_batch_particles: the appearances queue themselves
// (FxAddToBatch) instead of drawing.
extern bool					g_fxBatching;

// Puts an appearance at the end of one of the four batch queues; returns 0.
int FxAddToBatch(int queue, IFxAppearance* appearance);

// The size of the dynamic vertex buffer and the limits of one batch.
void FxSetMaxVertices(int count);
void FxSetMaxIndices(int count);

//--------------------------------------------------------------------------//
// Class registration
//--------------------------------------------------------------------------//
//
// Every class of the library is a DACOM component, registered under its class
// name ("FxGravityField" ...) when the DLL is loaded: the node library makes
// the nodes of an .ale file by their class names. Each unit registers its
// classes in its Register function; DllMain.cpp calls them in the shipped
// order and unregisters every factory when the DLL is unloaded.
//

// Registers the factory under the name (and keeps it for FxUnregisterClasses).
void FxRegisterClass(IComponentFactory* factory, const char* name);
void FxUnregisterClasses();

// The factory of DAComponent<Class>, created with a DACOMDESC of the name.
template <class Class>
void FxRegisterClass(const char* name)
{
	FxRegisterClass(new DAComponentFactory<DAComponent<Class>, DACOMDESC>(name), name);
}

// ALIL
void RegisterFxNode();						// "FxNode"
void RegisterFxNodePropertySet();			// "FxNodePropertySet"
void RegisterFxAnimatedTransform();
void RegisterFxAnimatedSingle();
void RegisterFxRampSingle();
void RegisterFxRampColor();
void RegisterFxAnimatedSingleRamp();
void RegisterFxRampSingleRamp();
void RegisterFxRampColorRamp();

// libraries and effects
void RegisterFxNodeLibrary();
void RegisterFxEffectArchetype();
void RegisterFxEffect();
void RegisterFxEffectLibrary();

// emitters
void RegisterFxSphereEmitter();
void RegisterFxConeEmitter();
void RegisterFxCubeEmitter();

// fields
void RegisterFxAirField();
void RegisterFxGravityField();
void RegisterFxCollideField();
void RegisterFxRadialField();
void RegisterFxTurbulenceField();
void RegisterFLDustField();
void RegisterFLBeamField();

// appearances
void RegisterFxBasicAppearance();
void RegisterFxParticleAppearance();
void RegisterFxRectAppearance();
void RegisterFxPerpAppearance();
void RegisterFxMeshAppearance();
void RegisterFxOrientedAppearance();
void RegisterFLDustAppearance();
void RegisterFLBeamAppearance();

//--------------------------------------------------------------------------//
// Particle pools
//--------------------------------------------------------------------------//
//
// The particles of each appearance class come from a pool of the class whose
// size is the [Alchemy] option "<Class>.poolSize" of dacom.ini (1000 by
// default). The pools are made when the DLL is loaded and freed when it is
// unloaded.
//

void CreateFxBasicAppearancePool(int count);
void CreateFxParticleAppearancePool(int count);
void CreateFxRectAppearancePool(int count);
void CreateFxPerpAppearancePool(int count);
void CreateFxMeshAppearancePool(int count);
void CreateFxOrientedAppearancePool(int count);
void CreateFLDustAppearancePool(int count);
void CreateFLBeamAppearancePool(int count);

void DestroyFxBasicAppearancePool();
void DestroyFxParticleAppearancePool();
void DestroyFxRectAppearancePool();
void DestroyFxPerpAppearancePool();
void DestroyFxMeshAppearancePool();
void DestroyFxOrientedAppearancePool();
void DestroyFLDustAppearancePool();
void DestroyFLBeamAppearancePool();

#endif // ALCHEMYINTERNAL_H
