#pragma once

#ifndef LANCER_INTERFACE_LOADINGSCREEN_H
#define LANCER_INTERFACE_LOADINGSCREEN_H

/*
 * Interface/LoadingScreen.h
 *
 * The loading screen (Interface/LoadingScreen.cpp): the one object Common.dll's
 * RefreshLoadingProgress refreshes while data loads - an image (the screen
 * cleared to black without one) and, two seconds after a loading started, a
 * progress bar window (an animated model and a text).
 */

// Registered with Common.dll (main.cpp's start-up).
void LoadingScreen_Register();

// The progress bar window made (once).
void LoadingScreen_CreateBar();

// A loading starts: the bar comes after two seconds.
void LoadingScreen_Start();

// The bar shown now.
void LoadingScreen_Show();

// The image of a file (false: not loaded) / released.
bool LoadingScreen_SetImage(const char* file);
void LoadingScreen_ReleaseImage();

// Without an image, the screen is cleared.
void LoadingScreen_SetClear(bool clear);

// (main.cpp's shutdown) the image and the bar window destroyed; no more
// updates.
void LoadingScreen_Destroy();

#endif // LANCER_INTERFACE_LOADINGSCREEN_H
