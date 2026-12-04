#pragma once

#ifndef LANCER_INTERFACE_FLIME_H
#define LANCER_INTERFACE_FLIME_H

#include <windows.h>

#include <ImeUi/InputBox.h>

/*
 * Interface/FLIme.h
 *
 * The game's side of imeui.dll's IME aware input boxes (Interface/FLIme.cpp):
 * the focus object (FLImeFocus, private to FLIme.cpp) that draws the IME's
 * rectangles and symbols over everything, and the input box of an edit
 * control (FLImeInputBox, made by RichTextEditWin while it has the IME on)
 * that draws the composition text with the game's fonts. The class names are
 * the shipped ones.
 */

class RichTextEditWin;
struct FLImeFocus;

namespace Font
{
	struct String;
}

// The input box of an edit control.
struct FLImeInputBox : public IMEInputBox
{
	FLImeInputBox(RichTextEditWin* owner);
	~FLImeInputBox() override;

	// The box placed at the origin (only the size is kept).
	void Resize(const RECT* rect) override;

	// The box's text changed: the owner's text set to it.
	void UpdatedText(const U16* string) override;

	void Draw(void* context) override
	{
	}

	// The composition text, at the left of the box's text.
	void DrawText(int x, int y, DWORD color, const WCHAR* string) override;

	RichTextEditWin* owner;
	Font::String* composition;			// the text DrawText draws
	Font::String* text;					// the box's text (its width: where the composition goes)
};

// The IME's windows drawn, over everything (Interface/Win3D.cpp).
void FLIme_Draw();

// (main.cpp) the focus object, if imeui.dll loads and an IME is installed
// (NULL otherwise) / deleted again.
FLImeFocus* FLIme_Init();
void FLIme_Shutdown();

#endif // LANCER_INTERFACE_FLIME_H
