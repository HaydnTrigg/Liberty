#include <Windows.h>
#include <DACOM.h>
#include <DACOM/IProfileParser_Utility.h>

#include <algorithm>
#include <utility>
#include <vector>

#include "AlchemyInternal.h"
#include "Alchemy.h"
#include "FxRuntime.h"

/*
 * DllMain.cpp
 *
 * Entry point for alchemy.dll. On attach it registers the two components of
 * the system container ("Alchemy" and "FxRuntime"), makes the appearances'
 * particle pools in the sizes the [Alchemy] section of dacom.ini asks for,
 * sizes the dynamic vertex and index buffers for the largest of them and
 * registers every other class of the library with DACOM (the node library
 * makes the nodes of an .ale file by their class names). On detach it frees
 * the pools and unregisters everything again.
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

//--------------------------------------------------------------------------//
// Class registration (AlchemyInternal.h)
//--------------------------------------------------------------------------//

// The factories registered so far, with their names.
static std::vector<std::pair<IComponentFactory*, const char*>>& RegisteredClasses()
{
	static std::vector<std::pair<IComponentFactory*, const char*>>& classes = *new std::vector<std::pair<IComponentFactory*, const char*>>;
	return classes;
}

void FxRegisterClass(IComponentFactory* factory, const char* name)
{
	if (factory == nullptr)
	{
		return;
	}
	// The manager keeps its own reference; ours goes, the pointer is kept for
	// FxUnregisterClasses.
	DACOM_Acquire()->RegisterComponent(factory, name, DACOM_NORMAL_PRIORITY);
	factory->Release();
	RegisteredClasses().emplace_back(factory, name);
}

void FxUnregisterClasses()
{
	std::vector<std::pair<IComponentFactory*, const char*>>& classes = RegisteredClasses();
	ICOManager* dacom = DACOM_Acquire();
	if (dacom != nullptr)
	{
		for (auto it = classes.rbegin(); it != classes.rend(); ++it)
		{
			dacom->UnregisterComponent(it->first, it->second);
		}
	}
	classes.clear();
}

//--------------------------------------------------------------------------//
// Start-up and shut-down
//--------------------------------------------------------------------------//

static void Startup()
{
	Register_Alchemy();
	Register_FxRuntime();

	// The pool sizes ([Alchemy] of dacom.ini, 1000 particles each).
	// "Alchemy.useMaterialBatcher" is read, and nothing uses it.
	ICOManager* dacom = DACOM_Acquire();
	int basicPool = opt_get_u32(dacom, nullptr, "Alchemy", "FxBasicAppearance.poolSize", 1000, nullptr);
	int particlePool = opt_get_u32(dacom, nullptr, "Alchemy", "FxParticleAppearance.poolSize", 1000, nullptr);
	int rectPool = opt_get_u32(dacom, nullptr, "Alchemy", "FxRectAppearance.poolSize", 1000, nullptr);
	int perpPool = opt_get_u32(dacom, nullptr, "Alchemy", "FxPerpAppearance.poolSize", 1000, nullptr);
	int meshPool = opt_get_u32(dacom, nullptr, "Alchemy", "FxMeshAppearance.poolSize", 1000, nullptr);
	int orientedPool = opt_get_u32(dacom, nullptr, "Alchemy", "FxOrientedAppearance.poolSize", 1000, nullptr);
	int dustPool = opt_get_u32(dacom, nullptr, "Alchemy", "FLDustAppearance.poolSize", 1000, nullptr);
	int beamPool = opt_get_u32(dacom, nullptr, "Alchemy", "FLBeamAppearance.poolSize", 1000, nullptr);
	opt_get_u32(dacom, nullptr, "Alchemy", "Alchemy.useMaterialBatcher", 1, nullptr);

	CreateFxBasicAppearancePool(basicPool);
	CreateFxParticleAppearancePool(particlePool);
	CreateFxRectAppearancePool(rectPool);
	CreateFxPerpAppearancePool(perpPool);
	CreateFxMeshAppearancePool(meshPool);
	CreateFxOrientedAppearancePool(orientedPool);
	CreateFLDustAppearancePool(dustPool);
	CreateFLBeamAppearancePool(beamPool);

	// One batch of the dynamic buffers holds a whole pool of the quad
	// appearances (4 vertices and 6 indices a particle) and of the beams (5
	// vertices and 24 indices a segment). The particle and mesh appearances
	// draw otherwise.
	int maxVertices = (std::max)({ 4 * basicPool, 4 * rectPool, 4 * perpPool, 4 * orientedPool, 4 * dustPool, 5 * beamPool });
	int maxIndices = (std::max)({ 6 * basicPool, 6 * rectPool, 6 * perpPool, 6 * orientedPool, 6 * dustPool, 24 * beamPool });
	FxSetMaxVertices(maxVertices);
	FxSetMaxIndices(maxIndices);

	RegisterFxNodeLibrary();
	RegisterFxAnimatedTransform();
	RegisterFxAnimatedSingle();
	RegisterFxRampSingle();
	RegisterFxRampColor();
	RegisterFxAnimatedSingleRamp();
	RegisterFxRampSingleRamp();
	RegisterFxRampColorRamp();
	RegisterFxEffectArchetype();
	RegisterFxEffect();
	RegisterFxEffectLibrary();
	RegisterFxNodePropertySet();
	RegisterFxNode();
	RegisterFxSphereEmitter();
	RegisterFxConeEmitter();
	RegisterFxCubeEmitter();
	RegisterFxAirField();
	RegisterFxGravityField();
	RegisterFxCollideField();
	RegisterFxRadialField();
	RegisterFxTurbulenceField();
	RegisterFLDustField();
	RegisterFLBeamField();
	RegisterFxBasicAppearance();
	RegisterFxParticleAppearance();
	RegisterFxRectAppearance();
	RegisterFxPerpAppearance();
	RegisterFxMeshAppearance();
	RegisterFxOrientedAppearance();
	RegisterFLDustAppearance();
	RegisterFLBeamAppearance();
}

static void Shutdown()
{
	DestroyFxOrientedAppearancePool();
	DestroyFxMeshAppearancePool();
	DestroyFxRectAppearancePool();
	DestroyFxPerpAppearancePool();
	DestroyFxParticleAppearancePool();
	DestroyFxBasicAppearancePool();
	DestroyFLDustAppearancePool();
	DestroyFLBeamAppearancePool();

	FxUnregisterClasses();
	Shutdown_FxRuntime();
	Shutdown_Alchemy();
}

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	(void)lpvReserved;

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		DisableThreadLibraryCalls(hinstDLL);
		Startup();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown();
		break;
	}

	return TRUE;
}
