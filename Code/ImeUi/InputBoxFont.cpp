#include "InputBoxFont.h"
#include "InputBox.h"

#include <string.h>

#include <objbase.h>
#include <msctf.h>					// CLSID_TF_LangBarMgr
#include <ctfutb.h>					// ITfLangBarMgr, TF_SFT_*

/*
 * InputBoxFont.cpp
 *
 * imeui.dll - the GDI font of an IMEInputBox, and the language bar helpers.
 */

//--------------------------------------------------------------------------//
// Language bar
//--------------------------------------------------------------------------//

// How the language bar was shown before it was hidden.
static DWORD g_prevLangBarFloat = 0;

static ITfLangBarMgr* CreateLangBarMgr()
{
	ITfLangBarMgr* manager = nullptr;
	if (FAILED(CoCreateInstance(CLSID_TF_LangBarMgr, nullptr, CLSCTX_INPROC_SERVER, IID_ITfLangBarMgr, (void**)&manager)))
	{
		return nullptr;
	}
	return manager;
}

void HideLanguageBar()
{
	ITfLangBarMgr* manager = CreateLangBarMgr();
	if (manager == nullptr)
	{
		return;
	}

	DWORD current;
	if (SUCCEEDED(manager->GetShowFloatingStatus(&current)))
	{
		g_prevLangBarFloat = current;
	}

	// A language bar docked in the task bar stays where it is.
	if ((g_prevLangBarFloat & TF_SFT_DESKBAND) == 0)
	{
		manager->ShowFloating(TF_SFT_HIDDEN);
	}

	manager->Release();
}

void RestoreLanguageBar()
{
	ITfLangBarMgr* manager = CreateLangBarMgr();
	if (manager == nullptr)
	{
		return;
	}

	if (g_prevLangBarFloat != 0)
	{
		manager->ShowFloating(g_prevLangBarFloat);
	}

	manager->Release();
}

//--------------------------------------------------------------------------//
// CInputBoxFont
//--------------------------------------------------------------------------//

CInputBoxFont::CInputBoxFont(IMEInputBox* _box) :
	dc(nullptr),
	hfont(nullptr),
	log_font{},
	dirty(false),
	color(0),
	x(0),
	y(0),
	box(_box)
{
}

CInputBoxFont::~CInputBoxFont()
{
	if (dc != nullptr)
	{
		SelectObject(dc, nullptr);
	}
	if (hfont != nullptr)
	{
		DeleteObject(hfont);
	}
	if (dc != nullptr)
	{
		DeleteObject(dc);
	}
}

void CInputBoxFont::Update()
{
	if (!dirty)
	{
		return;
	}

	if (hfont != nullptr)
	{
		DeleteObject(hfont);
	}
	if (dc != nullptr)
	{
		DeleteObject(dc);
	}

	dc = CreateCompatibleDC(nullptr);
	hfont = CreateFontIndirectA(&log_font);
	SelectObject(dc, hfont);
	dirty = false;
}

void CInputBoxFont::SetLogFont(const LOGFONTA* new_log_font)
{
	if (memcmp(&log_font, new_log_font, sizeof(log_font)) != 0)
	{
		log_font = *new_log_font;
		dirty = true;
	}
}

HFONT CInputBoxFont::GetHFont()
{
	Update();
	return hfont;
}

bool CInputBoxFont::GetTextExtentPoint(LPCWSTR text, int count, SIZE* out_size)
{
	if (text == nullptr || *text == 0)
	{
		return false;
	}

	Update();
	return GetTextExtentPoint32W(dc, text, count, out_size) != 0;
}

void CInputBoxFont::SetHeight(UINT height)
{
	const LONG new_height = -static_cast<LONG>(height);
	if (log_font.lfHeight != new_height)
	{
		log_font.lfHeight = new_height;
		dirty = true;
	}
}

void CInputBoxFont::SetColor(DWORD new_color)
{
	color = new_color;
}

void CInputBoxFont::SetPosition(int new_x, int new_y)
{
	x = new_x;
	y = new_y;
}

void CInputBoxFont::GetTextExtent(LPCWSTR text, DWORD* out_width, DWORD* out_height)
{
	*out_height = 0;
	*out_width = 0;

	if (text == nullptr || *text == 0)
	{
		return;
	}

	Update();

	SIZE size;
	if (dc != nullptr && hfont != nullptr && GetTextExtentPoint32W(dc, text, lstrlenW(text), &size))
	{
		*out_width = size.cx;
		*out_height = size.cy;
	}
}

void CInputBoxFont::DrawText(LPCWSTR text)
{
	Update();
	box->DrawText(x, y, color, text);
}
