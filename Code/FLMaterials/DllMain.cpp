#include <Windows.h>
#include <DACOM.h>

#include <Shading/Material.h>		// REGISTER_MATERIAL / SHUTDOWN_MATERIAL

#include "FLAppearance.h"

/*
 * DllMain.cpp
 *
 * Entry point for flmaterials.dll. The DLL hosts Freelancer's own materials
 * and the FLAppearance engine component; this entry point registers them on
 * attach (the materials with REGISTER_MATERIAL, the Register_ hooks are
 * emitted by DECLARE_MATERIAL in each material's .cpp) and unregisters them
 * on detach.
 *
 * The shipped flmaterials.dll only registered on attach (it did no detach
 * cleanup).
 */

// Marks this as a Liberty-built DLL (read by DACOM's library scan for logging).
extern "C" __declspec(dllexport) void Liberty() {}

BOOL DACOM_API DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpvReserved)
{
	(void)lpvReserved;

	switch (fdwReason)
	{
	case DLL_PROCESS_ATTACH:
		DisableThreadLibraryCalls(hinstDLL);

		REGISTER_MATERIAL(NomadMaterial);
		REGISTER_MATERIAL(NomadMaterialNoBendy);
		REGISTER_MATERIAL(HUDIconMaterial);
		REGISTER_MATERIAL(HUDAnimMaterial);
		REGISTER_MATERIAL(ColorizeMaterial);
		REGISTER_MATERIAL(CloakMaterial);
		REGISTER_MATERIAL(WireMaterial);
		REGISTER_MATERIAL(WireMaterial2);
		REGISTER_MATERIAL(ExclusionZoneMaterial);
		REGISTER_MATERIAL(GlassMaterial);
		REGISTER_MATERIAL(HighGlassMaterial);
		REGISTER_MATERIAL(GFGlassMaterial);
		REGISTER_MATERIAL(EnvMapMaterial);
		REGISTER_MATERIAL(BackdropMaterial);
		REGISTER_MATERIAL(StarsphereMaterial);
		REGISTER_MATERIAL(ShadowMaterial);
		REGISTER_MATERIAL(EngineGlowMaterial);
		REGISTER_MATERIAL(VisibleCounterMaterial);
		REGISTER_MATERIAL(PlanetWaterMaterial);

		Register_FLAppearance();
		break;

	case DLL_PROCESS_DETACH:
		Shutdown_FLAppearance();

		SHUTDOWN_MATERIAL(NomadMaterial);
		SHUTDOWN_MATERIAL(NomadMaterialNoBendy);
		SHUTDOWN_MATERIAL(HUDIconMaterial);
		SHUTDOWN_MATERIAL(HUDAnimMaterial);
		SHUTDOWN_MATERIAL(ColorizeMaterial);
		SHUTDOWN_MATERIAL(CloakMaterial);
		SHUTDOWN_MATERIAL(WireMaterial);
		SHUTDOWN_MATERIAL(WireMaterial2);
		SHUTDOWN_MATERIAL(ExclusionZoneMaterial);
		SHUTDOWN_MATERIAL(GlassMaterial);
		SHUTDOWN_MATERIAL(HighGlassMaterial);
		SHUTDOWN_MATERIAL(GFGlassMaterial);
		SHUTDOWN_MATERIAL(EnvMapMaterial);
		SHUTDOWN_MATERIAL(BackdropMaterial);
		SHUTDOWN_MATERIAL(StarsphereMaterial);
		SHUTDOWN_MATERIAL(ShadowMaterial);
		SHUTDOWN_MATERIAL(EngineGlowMaterial);
		SHUTDOWN_MATERIAL(VisibleCounterMaterial);
		SHUTDOWN_MATERIAL(PlanetWaterMaterial);
		break;
	}

	return TRUE;
}
