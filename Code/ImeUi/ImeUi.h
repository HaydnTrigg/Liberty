#pragma once

#ifndef IMEUI_H
#define IMEUI_H

#include <windows.h>

/*
 * ImeUi.h
 *
 * Interface of Microsoft's ImeUi library as imeui.dll was built with it (the
 * 2002 version; a later one shipped with the DirectX SDK's DXUT). The library
 * takes over the IME windows of an application that draws its own user
 * interface: it tracks the composition string, the candidate list and the
 * reading window from the IME messages and draws them through the callbacks
 * and the font the application supplies.
 *
 * Next to the DXUT version, this one has a sixth callback
 * (ImeUiCallback_OnKey), an IMEUI_APPEARANCE without the caret fields and an
 * ImeUi_ProcessMessage that takes lParam by value.
 */

// The font the library measures and draws text with.
class CImeUiFont_Base
{
public:
	virtual void SetHeight(UINT height) {}
	virtual void SetColor(DWORD color) = 0;
	virtual void SetPosition(int x, int y) = 0;
	virtual void GetTextExtent(LPCWSTR text, DWORD* out_width, DWORD* out_height) = 0;
	virtual void DrawText(LPCWSTR text) = 0;
};

// Colours are 0xAARRGGBB; the library replaces the alpha of the symbol and
// composition colours with the translucence values. The tag is part of the
// name IMEFocus::GetDefaultAppearance is exported under.
typedef struct _IMEUI_APPEARANCE
{
	// The IME indicator: a pie of symbolHeight pixels with a character on it.
	DWORD				symbolColor;				// 0 for the rainbow
	DWORD				symbolColorOff;
	DWORD				symbolColorText;
	BYTE				symbolHeight;
	BYTE				symbolTranslucence;
	BYTE				symbolPlacement;			// 0 next to the input box, 1 .. 4 a screen corner
	CImeUiFont_Base*	symbolFont;

	// The candidate list and the reading window.
	DWORD				candColorBase;
	DWORD				candColorBorder;
	DWORD				candColorText;				// 0 for the colour of the input box

	// The composition string, by the attribute of each character.
	DWORD				compColorInput;
	DWORD				compColorTargetConv;
	DWORD				compColorConverted;
	DWORD				compColorTargetNotConv;
	DWORD				compColorInputErr;
	BYTE				compTranslucence;
	DWORD				compColorText;				// 0 for the colour of the input box
} IMEUI_APPEARANCE;

// A vertex of the indicator's triangle fan; laid out as a D3DTLVERTEX.
typedef struct _IMEUI_VERTEX
{
	float	sx;
	float	sy;
	float	sz;
	float	rhw;
	DWORD	color;
	DWORD	specular;
	float	tu;
	float	tv;
} IMEUI_VERTEX;

// ImeUi_GetState
#define IMEUI_STATE_OFF			0
#define IMEUI_STATE_ON			1
#define IMEUI_STATE_ENGLISH		2

// Most candidates shown at once.
#define MAX_CANDLIST			10

// Hooks the library up to a window. Returns false when the IME cannot be
// used; the callbacks have to be set first.
bool ImeUi_Initialize(HWND hwnd, bool disable = false);

// The window the IME messages are for.
void ImeUi_SetWindow(HWND hwnd);

// To be called with every message of the window. *out_trapped is set when the
// message must not go on to DefWindowProc.
LPARAM ImeUi_ProcessMessage(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam, bool* out_trapped);

// True for the key presses an active IME uses itself; to be asked before
// TranslateMessage.
bool ImeUi_IgnoreHotKey(const MSG* msg);

// Draws the IME user interface. An application that draws its text over the
// composition string attributes (level 3) calls this twice per frame: with
// (true, false) before its text and with (false, true) after it.
void ImeUi_RenderUI(bool draw_comp_attr = true, bool draw_other_ui = true);

void ImeUi_SetAppearance(const IMEUI_APPEARANCE* appearance);
void ImeUi_SetScreenDimension(UINT width, UINT height);

// Where the text of the focused input box is entered, and how it is drawn.
void ImeUi_SetCaretPosition(UINT x, UINT y);
void ImeUi_SetCompStringAppearance(CImeUiFont_Base* font, DWORD color, const RECT* rect);
void ImeUi_SetInsertMode(bool insert);

// True while the application's own caret may show (no composition going on).
bool ImeUi_GetCaretStatus();

DWORD ImeUi_GetState();
void ImeUi_EnableIme(bool enable);

// Ends the composition; with send, a level 2 composition string is delivered
// to the application first.
void ImeUi_FinalizeString(bool send = false);

// Level 2: the library draws the composition string in a window of its own
// look. Level 3: the string is sent to the application as it changes and the
// library only draws the attributes. Korean always runs at level 3.
void ImeUi_SetSupportLevel(DWORD level);

// Hides (FALSE) or brings back (TRUE) the language bar and the IME status
// window.
void ImeUi_ToggleLanguageBar(BOOL restore);

// Callbacks, to be set before ImeUi_Initialize. OnChar and OnKey are optional:
// without them the library sends WM_CHAR / WM_KEYDOWN messages instead.
extern void (*ImeUiCallback_DrawRect)(int x1, int y1, int x2, int y2, DWORD color);
extern void* (*ImeUiCallback_Malloc)(size_t bytes);
extern void (*ImeUiCallback_Free)(void* ptr);
extern void (*ImeUiCallback_DrawFans)(const IMEUI_VERTEX* vertices, UINT count);
extern void (*ImeUiCallback_OnChar)(WCHAR ch);
extern void (*ImeUiCallback_OnKey)(UINT vk);

#endif // IMEUI_H
