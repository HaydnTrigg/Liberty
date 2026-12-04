#pragma once

#ifndef RENDCOMP_H
#define RENDCOMP_H

/*
 * RendComp.h
 *
 * What every source file of rendcomp.dll includes.
 *
 * rendcomp.dll holds the render components of the DA libraries as Freelancer
 * shipped them (dalibs Src/RendComp): the RenderManager engine component and
 * the render components it drives - TriMesh, SphereMesh and VMesh - plus the
 * VMeshLibrary and VMeshWire components.
 */

#include <Windows.h>
#include <limits.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <DACOM.h>
#include <TSmartPointer.h>				// COMPTR
#include <Core/TempStr.h>				// TEMPSTR

#include <x86math/3dMath.h>				// Vector, Matrix, Transform
#include <ReadFile/FileSys.h>			// IFileSystem
#include <RP9/RenderPipeline.h>			// IRenderPipeline8B, IRPVertexBuffer, IRPIndexBuffer
#include <RP9/RPDraw.h>					// IRPDraw
#include <RP9/VertexBufferManager.h>	// IVertexBufferManager
#include <Shading/IMaterial.h>
#include <Shading/IMaterialLibrary.h>

#include <EngBase/IEngine.h>
#include "ICamera.h"
#include "IRenderComponent.h"

#ifndef RENDCOMP_DEC
#define RENDCOMP_DEC
#endif

//--------------------------------------------------------------------------//
// Services shared by the components of the DLL
//--------------------------------------------------------------------------//

// Acquired by the RenderManager when the engine initializes it (RenderMgr.cpp)
// and used by every render component of the DLL. The RenderManager holds a
// reference on each of them except the engine, which aggregates it.
extern IEngine*					g_engine;
extern IRenderPipeline8B*		g_renderpipeline;
extern IMaterialLibrary*		g_materiallibrary;
extern IRPVertexBuffer*			g_rpvertexbuffer;
extern IRPIndexBuffer*			g_rpindexbuffer;
extern IRPDraw*					g_rpdraw;
extern IVertexBufferManager*	g_vbuffermanager;

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//

/*
 * Component registration hooks, invoked from rendcomp.dll's entry point
 * (DllMain.cpp). RENDCOMP_DEC is the host module's export/import decoration.
 */
extern "C"
{
	RENDCOMP_DEC void Register_RenderManager();		// RenderMgr.cpp
	RENDCOMP_DEC void Shutdown_RenderManager();

	RENDCOMP_DEC void Register_TriMesh();			// TriMesh/TriMesh.cpp
	RENDCOMP_DEC void Shutdown_TriMesh();

	RENDCOMP_DEC void Register_SphereMesh();		// SphereMesh/SphereMesh.cpp
	RENDCOMP_DEC void Shutdown_SphereMesh();

	RENDCOMP_DEC void Register_VMesh();				// VMesh/VMesh.cpp (VMesh, VMeshLibrary and VMeshWire)
	RENDCOMP_DEC void Shutdown_VMesh();
}

#endif // RENDCOMP_H
