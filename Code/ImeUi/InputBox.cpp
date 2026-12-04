#include "InputBox.h"
#include "InputBoxFont.h"
#include "IMEFocus.h"

#include <string.h>

/*
 * InputBox.cpp
 *
 * imeui.dll - CCaret, CInputBox and IMEInputBox.
 *
 * Ported from the shipped imeui.dll.
 */

//--------------------------------------------------------------------------//
// CCaret
//--------------------------------------------------------------------------//

/*
 * The window is not used. The shipped constructor leaves the blink flag
 * unset, so whether the caret of a new box blinks was up to what the memory
 * held before; it blinks here, which is also what SetBlink makes of the insert
 * mode a box starts in.
 */
CCaret::CCaret(HWND hwnd) :
	show(false),
	last_blink(0),
	on(false),
	x(0),
	y(0),
	blink(true)
{
}

CCaret::~CCaret()
{
}

void CCaret::Show(bool new_show)
{
	show = new_show;
}

bool CCaret::SetPos(int new_x, int new_y)
{
	x = new_x;
	y = new_y;
	ImeUi_SetCaretPosition(x, y);
	return true;
}

bool CCaret::UpdateCaret()
{
	if (!ImeUi_GetCaretStatus() || !show)
	{
		return false;
	}

	if (blink)
	{
		const DWORD now = GetTickCount();
		if (now < last_blink)
		{
			last_blink = 0;
		}
		if (now - last_blink > GetCaretBlinkTime())
		{
			last_blink = now;
			on = !on;
		}
	}

	return on;
}

void CCaret::SetBlink(bool new_blink)
{
	on = true;
	blink = new_blink;
}

//--------------------------------------------------------------------------//
// CInputBox
//--------------------------------------------------------------------------//

CInputBox::CInputBox() :
	caret(nullptr),
	rect{},
	caret_pos{},
	title{},
	margin_x(0),
	margin_y(0),
	focus(false),
	buffer_size(0),
	buffer(nullptr),
	caret_index(0),
	insert(true)
{
	SetMargins(1, 1);
	SetInputBufferSize(32);
}

CInputBox::~CInputBox()
{
	delete[] buffer;
}

void CInputBox::SetMargins(DWORD new_margin_x, DWORD new_margin_y)
{
	margin_x = new_margin_x;
	margin_y = new_margin_y;
}

void CInputBox::SetInputBufferSize(DWORD size)
{
	if (size == buffer_size)
	{
		return;
	}

	WCHAR* new_buffer = new WCHAR[size + 1];
	memset(new_buffer, 0, (size + 1) * sizeof(WCHAR));

	const DWORD copy = (buffer_size < size) ? buffer_size : size;
	if (copy != 0)
	{
		wcsncpy(new_buffer, buffer, copy);
		new_buffer[copy] = 0;
	}

	delete[] buffer;
	buffer = new_buffer;
	buffer_size = size;

	// The caret stays inside the text that is left. (The shipped code holds it
	// to the old size, which leaves it behind the end of a buffer that got
	// smaller; the next character then goes in past the end.)
	if (static_cast<DWORD>(caret_index) > copy)
	{
		caret_index = copy;
		RecalcCaretPos();
	}
}

void CInputBox::Resize(const RECT* new_rect)
{
	rect = *new_rect;
	RecalcCaretPos();
}

void CInputBox::OnSetFocus()
{
	focus = true;
	ResetCaret();
	caret.Show(true);
}

void CInputBox::OnKillFocus()
{
	focus = false;
	caret.Show(false);
}

bool CInputBox::HandleKey(UINT key)
{
	switch (key)
	{
	case VK_BACK:
		// Backspace is a step to the left and a delete.
		return MoveCaretLeft(false) && DeleteChar();

	case VK_DELETE:
		return DeleteChar();

	case VK_INSERT:
		ToggleInsertMode();
		return false;

	case VK_RIGHT:
		return MoveCaretRight(false);

	case VK_LEFT:
		return MoveCaretLeft(false);

	case VK_HOME:
		return MoveCaretHead();

	case VK_END:
		return MoveCaretTail();
	}

	return false;
}

bool CInputBox::CharFilter(U16 ch) const
{
	const WCHAR wide = ch;

	WORD type = 0;
	GetStringTypeExW(LOCALE_SYSTEM_DEFAULT, CT_CTYPE1, &wide, 1, &type);
	return (type & C1_CNTRL) == 0;
}

/*
 * A lead byte is kept until its trail byte arrives; the pair is then
 * converted as one character. The pending lead byte is shared by all boxes,
 * as shipped.
 */
bool CInputBox::HandleMultiByteChar(char ch)
{
	static char lead_byte = 0;

	WCHAR wide = 0;

	if (lead_byte != 0)
	{
		const char pair[2] = { lead_byte, ch };
		lead_byte = 0;
		MultiByteToWideChar(CP_ACP, 0, pair, 2, &wide, 1);
	}
	else if (IsDBCSLeadByte(ch))
	{
		lead_byte = ch;
		return false;
	}
	else
	{
		MultiByteToWideChar(CP_ACP, 0, &ch, 1, &wide, 1);
	}

	return HandleWideChar(wide);
}

void CInputBox::RecalcCaretPos()
{
	POINT extent;
	if (CalcCaretPos(&extent))
	{
		caret_pos.x = extent.x;
	}

	if (focus)
	{
		caret.SetPos(rect.left + caret_pos.x + margin_x, rect.top + caret_pos.y + margin_y);
	}
}

/*
 * As shipped, text ends at the caret: DeleteChar cuts it off there, in
 * overwrite mode and when the buffer is full. When there is no room even
 * then, the composition the character came from is ended.
 *
 * The text behind the caret moves up without its terminator, also as shipped:
 * what a DeleteChar cut off shows again once the gap in front of it is filled.
 * A buffer that is full loses its last character. (The shipped code moves all
 * of it, past the end of the buffer.)
 */
void CInputBox::AddChar(U16 ch)
{
	if (!insert)
	{
		DeleteChar();
	}

	if (GetFreeInputBufferSize() == 0)
	{
		DeleteChar();
		if (GetFreeInputBufferSize() == 0)
		{
			ImeUi_FinalizeString();
			return;
		}
	}

	int tail = lstrlenW(buffer + caret_index);
	const int room = buffer_size - caret_index - 1;
	if (tail > room)
	{
		tail = room;
	}
	if (tail > 0)
	{
		memmove(buffer + caret_index + 1, buffer + caret_index, tail * sizeof(WCHAR));
	}

	buffer[caret_index] = ch;
	buffer[buffer_size] = 0;
	caret_index++;

	RecalcCaretPos();
	UpdatedText(reinterpret_cast<const U16*>(buffer));
}

bool CInputBox::DeleteChar()
{
	// (a box without a buffer has nothing to cut; the shipped code does not check)
	if (caret_index < 0 || buffer_size == 0)
	{
		caret_index = 0;
		return false;
	}
	if (static_cast<DWORD>(caret_index) >= buffer_size)
	{
		caret_index = buffer_size - 1;
	}

	buffer[caret_index] = 0;

	RecalcCaretPos();
	UpdatedText(reinterpret_cast<const U16*>(buffer));
	return true;
}

void CInputBox::ResetCaret()
{
	RecalcCaretPos();
}

void CInputBox::ToggleInsertMode()
{
	insert = !insert;
}

bool CInputBox::MoveCaret(bool right, bool end)
{
	const int old_index = caret_index;

	if (right)
	{
		if (end)
		{
			caret_index = lstrlenW(buffer);
		}
		else if (static_cast<DWORD>(old_index) < buffer_size && buffer[old_index] != 0)
		{
			caret_index = old_index + 1;
		}
	}
	else if (end || --caret_index < 0)
	{
		caret_index = 0;
	}

	const bool moved = (caret_index != old_index);
	if (moved)
	{
		RecalcCaretPos();
	}
	return moved;
}

//--------------------------------------------------------------------------//
// IMEInputBox
//--------------------------------------------------------------------------//

IMEInputBox::IMEInputBox(const LOGFONTA* new_font)
{
	font = new CInputBoxFont(this);

	IMEFocus* ime_focus = IMEFocus::GetSingleton();
	if (ime_focus != nullptr)
	{
		UpdateAppearance();
		ime_focus->RegisterInputBox(this);
	}

	if (new_font != nullptr)
	{
		SetFont(const_cast<LOGFONTA*>(new_font));
	}
}

IMEInputBox::~IMEInputBox()
{
	IMEFocus* ime_focus = IMEFocus::GetSingleton();
	if (ime_focus != nullptr)
	{
		ime_focus->RemoveInputBox(this);
	}

	delete font;
	font = nullptr;
}

void IMEInputBox::UpdateAppearance()
{
	if (!focus)
	{
		return;
	}

	IMEFocus* ime_focus = IMEFocus::GetSingleton();
	if (ime_focus != nullptr)
	{
		ImeUi_SetAppearance(ime_focus->GetDefaultAppearance());
	}
	ImeUi_SetCompStringAppearance(font, 0, &rect);
}

HFONT IMEInputBox::GetHFont()
{
	return (font != nullptr) ? font->GetHFont() : nullptr;
}

const LOGFONTA* IMEInputBox::GetFont()
{
	return (font != nullptr) ? font->GetLogFont() : nullptr;
}

void IMEInputBox::SetFont(LOGFONTA* new_font)
{
	if (font != nullptr)
	{
		font->SetLogFont(new_font);
	}

	UpdateAppearance();
	ResetCaret();
}

bool IMEInputBox::IsImeOn() const
{
	return focus && ImeUi_GetState() == IMEUI_STATE_ON;
}

// The extent goes into the POINT as it comes: width in x, height in y.
bool IMEInputBox::CalcCaretPos(POINT* out_pos)
{
	return font != nullptr && font->GetTextExtentPoint(buffer, caret_index, reinterpret_cast<SIZE*>(out_pos));
}

void IMEInputBox::OnSetFocus()
{
	ImeUi_EnableIme(true);
	CInputBox::OnSetFocus();
	UpdateAppearance();
}

void IMEInputBox::OnKillFocus()
{
	CInputBox::OnKillFocus();
	ImeUi_FinalizeString(true);
	ImeUi_EnableIme(false);
}

void IMEInputBox::Resize(const RECT* new_rect)
{
	CInputBox::Resize(new_rect);
	UpdateAppearance();
}

// The caret blinks in insert mode and stays on in overwrite mode.
void IMEInputBox::ToggleInsertMode()
{
	CInputBox::ToggleInsertMode();
	ImeUi_SetInsertMode(insert);
	caret.SetBlink(insert);
}
