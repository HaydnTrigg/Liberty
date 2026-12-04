#pragma once

#ifndef ENGBASE_H
#define ENGBASE_H

/*
 * EngBase.h
 *
 * What every source file of engbase.dll includes.
 *
 * engbase.dll is the engine DLL of the DA libraries as Freelancer shipped
 * them (dalibs Src/EngBase): the Engine component (IEngine, IEngine2) and the
 * components that are linked into the same DLL - Animation (with its channel
 * instances and the motion stack), ChannelArchetype and Hardpoint.
 *
 * The shipped DLL is a final release build: its asserts compiled to nothing,
 * and none of them is carried over.
 */

#include <Windows.h>
#include <limits.h>
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <DACOM.h>
#include <TSmartPointer.h>			// COMPTR
#include <Core/TempStr.h>			// TEMPSTR
#include <Core/stddat.h>			// LList

#include <x86math/3dMath.h>			// Vector, Matrix, Transform, Quaternion
#include <x86math/Tfuncs.h>			// Tmin, Tmax
#include <ReadFile/FileSys.h>		// IFileSystem, DAFILEDESC

#include "IEngine.h"
#include "IEngineComponent.h"
#include "SysConsumerDesc.h"

#ifndef ENGBASE_DEC
#define ENGBASE_DEC
#endif

/*
 * Component registration hooks, one pair per component, called from DllMain
 * (DllMain.cpp). ENGBASE_DEC is the host module's export/import decoration.
 */
extern "C"
{
	ENGBASE_DEC void Register_Animation();			// Anim/AnimComponent.cpp
	ENGBASE_DEC void Shutdown_Animation();

	ENGBASE_DEC void Register_ChannelArchetype();	// Channel/ChannelArch.cpp
	ENGBASE_DEC void Shutdown_ChannelArchetype();

	ENGBASE_DEC void Register_Hardpoint();			// Hardpoint/HardPoint.cpp
	ENGBASE_DEC void Shutdown_Hardpoint();

	ENGBASE_DEC void Register_Engine();				// Engine/Engine.cpp
	ENGBASE_DEC void Shutdown_Engine();
}

// Archetypes, parts, hardpoints and scripts are told apart by the CRC of their
// names; a name that is missing counts as the empty string.
inline const char* SafeName(const char* name)
{
	return name ? name : "";
}

#endif // ENGBASE_H
