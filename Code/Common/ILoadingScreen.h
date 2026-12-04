#pragma once

#ifndef ILOADINGSCREEN_H
#define ILOADINGSCREEN_H

/*
 * ILoadingScreen.h
 *
 * The loading screen Common.dll refreshes while it loads the game data
 * (RegisterLoadingScreen / RefreshLoadingProgress in Common.h). The client
 * implements it; Common.dll calls only refresh().
 */

class ILoadingScreen
{
public:
	virtual void refresh() = 0;
};

#endif // ILOADINGSCREEN_H
