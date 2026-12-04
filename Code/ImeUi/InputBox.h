#pragma once

#ifndef INPUTBOX_H
#define INPUTBOX_H

#include <windows.h>

#include <typedefs.h>

/*
 * InputBox.h
 *
 * The input boxes imeui.dll exports, wrapped around Microsoft's ImeUi library:
 *
 *   CCaret       software caret: position and blink state
 *   CInputBox    single line, wide character input box
 *   IMEInputBox  input box that drives the ImeUi composition window
 *
 * The application derives its edit boxes from IMEInputBox and supplies the
 * drawing. Its code was built against the shipped header, so the layout of
 * these classes, the order of their virtual methods and their exported names
 * are all fixed. Two consequences show in the declarations: the access and
 * the struct / class keyword of everything are as shipped, and wide
 * characters in exported signatures are unsigned short (U16) - the
 * application's compiler had no wchar_t type of its own, and the exported
 * names say so.
 */

class CInputBoxFont;

class IMEUI_DEC CCaret
{
public:
	CCaret(HWND hwnd);
	~CCaret();

	void Show(bool show);
	bool SetPos(int x, int y);

	// True when the caret is to be drawn now. Never while the IME has a
	// composition going on.
	bool UpdateCaret();

	// A caret that does not blink is on all the time.
	void SetBlink(bool blink);

private:
	bool	show;
	DWORD	last_blink;		// GetTickCount of the last blink
	bool	on;
	int		x;
	int		y;
	bool	blink;
};

class IMEUI_DEC CInputBox
{
public:
	CInputBox();
	virtual ~CInputBox();

	U16* GetTitle()						{ return reinterpret_cast<U16*>(title); }

	// (the shipped code copies up to 63 characters into the 32 there is room for)
	void SetTitle(U16* new_title)		{ lstrcpynW(title, reinterpret_cast<const WCHAR*>(new_title), _countof(title)); }
	const RECT* GetRect()				{ return &rect; }
	CCaret* GetCaret()					{ return &caret; }
	DWORD GetMarginX() const			{ return margin_x; }
	DWORD GetMarginY() const			{ return margin_y; }
	void SetMargins(DWORD new_margin_x, DWORD new_margin_y);

	// Changes the number of characters the box can hold, keeping the text.
	void SetInputBufferSize(DWORD size);

	virtual void OnSetFocus();
	virtual void OnKillFocus();
	virtual void Resize(const RECT* new_rect);

	// Editing keys (VK_*). Returns true when the key did something.
	virtual bool HandleKey(UINT key);

	// False for the characters the box does not take (control characters).
	virtual bool CharFilter(U16 ch) const;

	bool HandleWideChar(U16 ch)
	{
		const bool accepted = CharFilter(ch);
		if (accepted)
		{
			AddChar(ch);
		}
		return accepted;
	}

	// Takes ANSI characters; the two bytes of a double byte character come in
	// two calls.
	bool HandleMultiByteChar(char ch);

	// Called with the whole text after every change.
	virtual void UpdatedText(const U16* text) {}

protected:
	int GetFreeInputBufferSize() const	{ return buffer_size - caret_index; }
	void AddChar(U16 ch);
	bool DeleteChar();
	void ResetCaret();
	virtual void ToggleInsertMode();

	// Moves the caret one character, or with end all the way. Returns true
	// when it moved.
	virtual bool MoveCaret(bool right, bool end);
	bool MoveCaretRight(bool end)		{ return MoveCaret(true, end); }
	bool MoveCaretLeft(bool end)		{ return MoveCaret(false, end); }
	bool MoveCaretHead()				{ return MoveCaret(false, true); }
	bool MoveCaretTail()				{ return MoveCaret(true, true); }

	// Works out the extent of the text in front of the caret.
	virtual bool CalcCaretPos(POINT* out_pos) = 0;
	virtual void RecalcCaretPos();

protected:
	CCaret	caret;
	RECT	rect;
	POINT	caret_pos;			// of the caret inside the box
	WCHAR	title[32];
	DWORD	margin_x;
	DWORD	margin_y;
	bool	focus;
	DWORD	buffer_size;		// characters the buffer holds, without the terminator
	WCHAR*	buffer;				// the text
	int		caret_index;		// of the caret in the text
	bool	insert;				// insert mode, as opposed to overwrite
};

struct IMEUI_DEC IMEInputBox : public CInputBox
{
	// Registers the box with the IMEFocus singleton. The font may be NULL and
	// set later.
	IMEInputBox(const LOGFONTA* font);
	virtual ~IMEInputBox();

	virtual void OnSetFocus();
	virtual void OnKillFocus();
	virtual void Resize(const RECT* new_rect);

	HFONT GetHFont();
	const LOGFONTA* GetFont();
	void SetFont(LOGFONTA* new_font);
	bool IsImeOn() const;

	// The application's drawing: the box itself, and a run of text for the
	// composition string and the candidate list.
	virtual void Draw(void* context) = 0;
	virtual void DrawText(int x, int y, DWORD color, const WCHAR* text) = 0;

protected:
	// Hands the look and the rectangle of the focused box to the ImeUi
	// library.
	void UpdateAppearance();
	virtual bool CalcCaretPos(POINT* out_pos);
	virtual void ToggleInsertMode();
	virtual void ImeShowToolbar(bool show) {}

	CInputBoxFont*	font;
};

#endif // INPUTBOX_H
