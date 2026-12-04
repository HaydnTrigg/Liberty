#include "Common.h"
#include "CostumeHint.h"
#include "ILoadingScreen.h"

/*
 * LoadHint.cpp
 *
 * The hints the loading screen is given (CostumeHint: the costume to show)
 * and the loading screen the long loads refresh.
 */

namespace
{
	ILoadingScreen* loading_screen = nullptr;
}

// The costume clears itself; the hint's kind is 1.
CostumeHint::CostumeHint()
{
	type = 1;
}

void RegisterLoadingScreen(ILoadingScreen* screen)
{
	loading_screen = screen;
}

void RefreshLoadingProgress()
{
	if (loading_screen != nullptr)
	{
		loading_screen->refresh();
	}
}
