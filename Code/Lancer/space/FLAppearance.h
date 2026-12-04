#pragma once

#ifndef LANCER_SPACE_FLAPPEARANCE_H
#define LANCER_SPACE_FLAPPEARANCE_H

#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <FLMaterials/IFLAppearance.h>

/*
 * space/FLAppearance.h
 *
 * The game's use of the engine's appearance interface (IFLAppearance,
 * <FLMaterials/IFLAppearance.h>): DALib::Engine's appearance asked for one
 * call.
 */

struct IMaterial;

// The instance's own look given back (false: the engine has no IFLAppearance
// or refuses).
inline bool Appearance_Restore(INSTANCE_INDEX instance)
{
	COMPTR<IFLAppearance> appearance;
	if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) >= GR_OK)
	{
		return appearance->restore(instance) >= GR_OK;
	}
	return false;
}

// IFLAppearance::set_value on DALib::Engine's appearance.
bool Appearance_SetValue(INSTANCE_INDEX instance, uintptr_t value);

// IFLAppearance::get_material on DALib::Engine's appearance.
bool Appearance_GetMaterial(int type, IMaterial** material);

#endif // LANCER_SPACE_FLAPPEARANCE_H
