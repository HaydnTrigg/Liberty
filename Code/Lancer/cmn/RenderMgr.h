#pragma once

#ifndef LANCER_CMN_RENDERMGR_H
#define LANCER_CMN_RENDERMGR_H

#include <windows.h>

/*
 * cmn/RenderMgr.h
 *
 * The game window and the render pipeline's device (DALib::Pipeline): the
 * window's style and size, the render buffers in the display mode of the
 * configuration (and the fallbacks when they cannot be made), the frame
 * (begin and end of the scene, the flip), the screen shots, and the
 * performance options gamma_ramp, DitherControl and MipFilterControlCallback.
 * DisplayMode::parse (Config.h) is defined with these.
 */

struct DisplayMode;

// The size of the screen in pixels (640 x 480 until the buffers are made).
extern int screenWidth;
extern int screenHeight;

HWND RenderMgr_CreateWindow(const char* class_name, const DisplayMode& mode, const char* title);
// The pipeline's startup.
bool RenderMgr_Startup();
// A small window; with 'release' the buffers go (after the desktop's mode is
// back).
void RenderMgr_Shutdown(bool release);
// The window was activated or deactivated.
void RenderMgr_Activate(bool active);
// Active, the device ready and in a scene.
bool RenderMgr_IsInScene();
// The render buffers in the mode, else the fallbacks.
bool RenderMgr_SetDisplayMode(HWND hwnd, const DisplayMode& mode);
// The mode (a default one for a mode without a size), else two fallbacks.
bool RenderMgr_Init(HWND hwnd, const DisplayMode& mode, bool fullscreen);
// The frame's scene; false: nothing is drawn (inactive, or the buffers are
// being made again after a second's pause).
bool RenderMgr_BeginScene();
// The scene's end: the batched materials drawn, the OpenGL-like layer's
// states back to their defaults.
void RenderMgr_EndScene();
// The flip.
void RenderMgr_SwapBuffers();
bool RenderMgr_IsDeviceReady();
// The screen as the next free screen<n>.BMP in the screen shot directory;
// its number (-1: no directory).
int RenderMgr_ScreenShot();

#endif // LANCER_CMN_RENDERMGR_H
