#pragma once

#ifndef LANCER_CMN_MOUSE_H
#define LANCER_CMN_MOUSE_H

#include <windows.h>

/*
 * cmn/Mouse.h
 *
 * The mouse: the cursors of mouse.ini (their shapes, hotspots, blend modes,
 * animations) and the one shown, drawn each frame, and the DirectInput mouse
 * whose state or buffered data become the position, the wheel, the buttons
 * and the key map's mouse events.
 *
 * While the mouse is disabled (Mouse_SetEnabled) the cursor is not drawn and
 * the interface's windows, the HUD and the neural net do not react to it.
 */

// The cursor's position on the screen, pixels.
extern POINT MousePosition;
// The wheel's move this frame.
extern int mouseWheel;
// The buttons down (bit n: button n).
extern int mouseButtons;

// mouse.ini's shapes and cursors loaded, the default cursor shown.
void Mouse_LoadCursors();
// DirectInput released, the cursors and their shapes unloaded.
void Mouse_Shutdown();
// Each frame: the mouse read (the position, the wheel, the events), the
// cursor animated and drawn.
void Mouse_Update();
// The mouse's events to the key map.
void Mouse_HandleEvents();
// The mouse taken by the game / given back.
void Mouse_Activate();
void Mouse_Deactivate();
// The window procedure's WM_MOUSEMOVE: the mouse taken again if it was
// active (the message's parameters are not read).
void Mouse_Reactivate(WPARAM wParam, LPARAM lParam);
// The game's window activated or not: the mouse taken (when the window has
// the focus, or in full screen - then the position is not clipped to it) or
// given back.
void Mouse_SetWindowActive(bool active, int width, int height, bool fullscreen);
// The cursor of that name shown ("DEFAULT": the one remembered; remember: the
// name "DEFAULT" stands for from now on).
void Mouse_SetCursor(const char* name, bool remember);
// The cursor shown is the "Arrow".
bool Mouse_IsArrowCursor();
bool Mouse_IsEnabled();
void Mouse_SetEnabled(bool enabled);

#endif // LANCER_CMN_MOUSE_H
