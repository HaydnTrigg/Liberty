#pragma once

#ifndef DEFORMABLE2_H
#define DEFORMABLE2_H

#include <Windows.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <DACOM.h>
#include <TSmartPointer.h>				// COMPTR
#include <Core/TempStr.h>				// TEMPSTR

#include <x86math/3dMath.h>				// Vector, Matrix, Transform, Quaternion
#include <ReadFile/FileSys.h>			// IFileSystem
#include <RP9/RenderPipeline.h>			// IRenderPipeline8B, IRPVertexBuffer, IRPIndexBuffer
#include <Shading/IMaterial.h>
#include <Shading/IMaterialLibrary.h>

#include <EngBase/IEngine.h>
#include <EngBase/IAnim.h>				// IAnimation2, IChannel
#include <RendComp/IRenderer.h>

/*
 * Deformable2.h
 *
 * What every source file of deformable2.dll includes.
 *
 * deformable2.dll is the skinned mesh component of the DA libraries as
 * Freelancer shipped them (dalibs Src/Deformable2): an engine aggregate that
 * implements IDeformable, the characters of the game. It is the rewrite of
 * Conquest's defcomp: skeletons are compound engine archetypes, meshes are
 * skinned into vertex buffers of the render pipeline and drawn through
 * IMaterial.
 */

#ifndef DEFORMABLE2_DEC
#define DEFORMABLE2_DEC
#endif

//--------------------------------------------------------------------------//
// Services shared by the units of the DLL
//--------------------------------------------------------------------------//

// Acquired by the Deformable component (Deformable.cpp) and used by every unit
// of the DLL. The component holds a reference on what comes from the system
// container; the engine and what is queried off of it aggregate the component
// and are held without one.
namespace Deform
{
	extern IDAComponent*		SYSTEM;
	extern IMaterialLibrary*	MATLIB;
	extern IRenderPipeline8B*	PIPE;
	extern IEngine*				ENG;
	extern IAnimation2*			ANIM;
	extern IChannel*			CHANNEL;
	extern IRenderer*			RENDERER;
	extern IRPVertexBuffer*		VB;
	extern IRPIndexBuffer*		IB;

	// 1 / [Deformable] DeformRate of the DACOM profile: how long a deformable
	// waits before it skins its vertices again. 0 = every frame.
	extern float				deform_period;

	// The engine tells its components about every instance it creates. While a
	// skeleton is being instanced the component hands those calls on to this
	// callback.
	typedef BOOL32 (__cdecl* CreateInstanceCallback)(INSTANCE_INDEX inst_index, ARCHETYPE_INDEX arch_index, void* context);

	void set_create_instance_callback(CreateInstanceCallback callback, void* context);
}

using namespace Deform;

//--------------------------------------------------------------------------//
// RefPtr
//--------------------------------------------------------------------------//

// A pointer to an object that counts its references with add_ref() / release().
template <class Type>
class RefPtr
{
public:

	Type* ptr;

	RefPtr(void)
	{
		ptr = NULL;
	}

	// Takes over the reference of whoever made the object.
	RefPtr(Type* _ptr)
	{
		ptr = _ptr;
	}

	RefPtr(const RefPtr&) = delete;
	RefPtr& operator = (const RefPtr&) = delete;

	~RefPtr(void)
	{
		free();
	}

	void free(void)
	{
		if (ptr)
		{
			ptr->release();
			ptr = NULL;
		}
	}

	Type* operator = (Type* new_ptr)
	{
		if (ptr != new_ptr)
		{
			free();
			if ((ptr = new_ptr) != NULL)
			{
				ptr->add_ref();
			}
		}
		return ptr;
	}

	operator Type* (void) const
	{
		return ptr;
	}

	Type* operator -> (void) const
	{
		return ptr;
	}
};

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

/*
 * Component registration hooks, invoked from deformable2.dll's entry point
 * (DllMain.cpp). DEFORMABLE2_DEC is the host module's export/import
 * decoration.
 */
extern "C"
{
	DEFORMABLE2_DEC void Register_Deformable();		// Deformable.cpp
	DEFORMABLE2_DEC void Shutdown_Deformable();
}

#endif // DEFORMABLE2_H
