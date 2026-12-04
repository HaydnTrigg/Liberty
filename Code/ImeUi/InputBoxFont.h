#pragma once

#ifndef INPUTBOXFONT_H
#define INPUTBOXFONT_H

#include <windows.h>

#include "ImeUi.h"

/*
 * InputBoxFont.h
 *
 * What the exported classes of imeui.dll share behind the scenes: the GDI font
 * of an IMEInputBox and the language bar helpers.
 */

struct IMEInputBox;

// Hides the floating language bar of the Text Services Framework, and puts it
// back the way it was.
void HideLanguageBar();
void RestoreLanguageBar();

/*
 * The font of an IMEInputBox as the ImeUi library sees it. It measures text
 * with a GDI font made from the box's LOGFONT and hands the drawing on to the
 * box (IMEInputBox::DrawText). The GDI objects are created on demand.
 */
class CInputBoxFont final : public CImeUiFont_Base
{
public:
	CInputBoxFont(IMEInputBox* box);
	~CInputBoxFont();

	// *** CImeUiFont_Base methods ***

	virtual void SetHeight(UINT height);
	virtual void SetColor(DWORD new_color);
	virtual void SetPosition(int new_x, int new_y);
	virtual void GetTextExtent(LPCWSTR text, DWORD* out_width, DWORD* out_height);
	virtual void DrawText(LPCWSTR text);

	void SetLogFont(const LOGFONTA* new_log_font);
	const LOGFONTA* GetLogFont()	{ return &log_font; }
	HFONT GetHFont();

	// Extent of the first count characters of text. False for no text.
	bool GetTextExtentPoint(LPCWSTR text, int count, SIZE* out_size);

private:
	// Recreates the device context and the font after a change.
	void Update();

	HDC				dc;
	HFONT			hfont;
	LOGFONTA		log_font;
	bool			dirty;
	DWORD			color;
	int				x;
	int				y;
	IMEInputBox*	box;
};

#endif // INPUTBOXFONT_H
