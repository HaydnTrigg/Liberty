#include "IMEFocus.h"
#include "InputBoxFont.h"
#include "resource.h"

#include <imm.h>
#include <stdlib.h>
#include <string.h>

/*
 * IMEFocus.cpp
 *
 * imeui.dll - IMEFocus, and the glue between it and the ImeUi library.
 *
 * Ported from the shipped imeui.dll.
 */

//--------------------------------------------------------------------------//
// InputBoxList
//--------------------------------------------------------------------------//

InputBoxList::InputBoxList() :
	allocator(0),
	head(new Node),
	count(0)
{
	head->next = head;
	head->prev = head;
	head->box = nullptr;
}

InputBoxList::InputBoxList(const InputBoxList& other) :
	InputBoxList()
{
	*this = other;
}

InputBoxList::~InputBoxList()
{
	clear();
	delete head;
}

InputBoxList& InputBoxList::operator=(const InputBoxList& other)
{
	if (this != &other)
	{
		clear();
		for (Node* node = other.begin(); node != other.end(); node = node->next)
		{
			push_back(node->box);
		}
	}
	return *this;
}

void InputBoxList::push_back(IMEInputBox* box)
{
	Node* node = new Node;
	node->box = box;
	node->next = head;
	node->prev = head->prev;
	head->prev->next = node;
	head->prev = node;
	count++;
}

void InputBoxList::erase(Node* node)
{
	node->prev->next = node->next;
	node->next->prev = node->prev;
	delete node;
	count--;
}

void InputBoxList::clear()
{
	while (begin() != end())
	{
		erase(begin());
	}
}

//--------------------------------------------------------------------------//
// Local helpers
//--------------------------------------------------------------------------//

// True when at least one of the installed keyboard layouts is an IME.
static bool HasImeKeyboardLayout()
{
	const UINT layout_count = GetKeyboardLayoutList(0, nullptr);
	if (layout_count == 0)
	{
		return false;
	}

	bool has_ime = false;

	HKL* layouts = new HKL[layout_count];
	const UINT filled = GetKeyboardLayoutList(layout_count, layouts);
	for (UINT i = 0; i < filled; i++)
	{
		if (ImmIsIME(layouts[i]))
		{
			has_ime = true;
			break;
		}
	}
	delete[] layouts;

	return has_ime;
}

// As shipped: numbers are "0x..." or decimal, parsing stops at the first
// character that is not a decimal digit, and a character that is not a hex
// digit repeats the digit before it.
static DWORD StringToNumber(const WCHAR* str)
{
	DWORD value = 0;

	if (str[0] == L'0' && (str[1] == L'x' || str[1] == L'X'))
	{
		DWORD digit = 0;

		for (str += 2; *str != 0; str++)
		{
			if (*str >= L'0' && *str <= L'9')
			{
				digit = *str - L'0';
			}
			else if (*str >= L'A' && *str <= L'F')
			{
				digit = *str - L'A' + 10;
			}
			else if (*str >= L'a' && *str <= L'f')
			{
				digit = *str - L'a' + 10;
			}

			value = value * 16 + digit;
		}
	}
	else
	{
		for (; *str >= L'0' && *str <= L'9'; str++)
		{
			value = value * 10 + (*str - L'0');
		}
	}

	return value;
}

// The number in one of the DLL's string resources. A string that is missing
// counts as its own id, as shipped (there the text "<id> Not defined" is
// parsed).
static DWORD LoadResourceNumber(HINSTANCE instance, UINT id)
{
	if (instance == nullptr)
	{
		return 0;
	}

	WCHAR text[1024];
	if (LoadStringW(instance, id, text, _countof(text)) == 0)
	{
		return id;
	}

	return StringToNumber(text);
}

/*
 * The "font" handed to the ImeUi library for the IME indicator. It only
 * remembers what the library wanted to draw; IMEFocus::DrawSymbol does the
 * drawing, together with the indicator's triangle fan.
 */
class CSymbolFont : public CImeUiFont_Base
{
public:
	CSymbolFont() :
		text{},
		color(0xFFFFFFFF)
	{
	}

	virtual void SetColor(DWORD new_color)			{ color = new_color; }
	virtual void SetPosition(int x, int y)			{}
	virtual void GetTextExtent(LPCWSTR str, DWORD* out_width, DWORD* out_height)
	{
		*out_width = 0;
		*out_height = 0;
	}
	virtual void DrawText(LPCWSTR str)
	{
		wcsncpy(text, str, _countof(text));
		text[_countof(text) - 1] = 0;
	}

	WCHAR	text[5];
	DWORD	color;
};

static CSymbolFont g_symbolFont;
static IMEFocus* g_focus = nullptr;

//--------------------------------------------------------------------------//
// Callbacks of the ImeUi library
//--------------------------------------------------------------------------//

static void DrawRectCallback(int x1, int y1, int x2, int y2, DWORD color)
{
	if (g_focus != nullptr)
	{
		g_focus->DrawRect(x1, y1, x2, y2, color);
	}
}

// The library draws the fan first and the character afterwards, so the
// character handed to the application is the one of the frame before.
static void DrawFansCallback(const IMEUI_VERTEX* vertices, UINT count)
{
	if (g_focus != nullptr)
	{
		g_focus->DrawSymbol(g_symbolFont.text, g_symbolFont.color, vertices, count);
	}
}

static void OnCharCallback(WCHAR ch)
{
	if (g_focus != nullptr)
	{
		g_focus->OnChar(ch);
	}
}

static void OnKeyCallback(UINT vk)
{
	if (g_focus != nullptr)
	{
		g_focus->OnKeyDown(vk);
	}
}

//--------------------------------------------------------------------------//
// IMEFocus
//--------------------------------------------------------------------------//

IMEFocus* IMEFocus::GetSingleton()
{
	return g_focus;
}

IMEFocus::IMEFocus(HWND hwnd) :
	focus(nullptr),
	unused(false),
	revert_level3_drawing(false)
{
	g_focus = this;

	ImeUiCallback_DrawRect = DrawRectCallback;
	ImeUiCallback_Malloc = malloc;
	ImeUiCallback_Free = free;
	ImeUiCallback_DrawFans = DrawFansCallback;
	ImeUiCallback_OnChar = OnCharCallback;
	ImeUiCallback_OnKey = OnKeyCallback;

	ime_available = ImeUi_Initialize(hwnd, false) && HasImeKeyboardLayout();

	ImeUi_SetSupportLevel(2);
	HideLanguageBar();

	unicode_window = IsWindowUnicode(hwnd) != 0;

	RECT client;
	GetClientRect(hwnd, &client);
	ImeUi_SetScreenDimension(client.right, client.bottom);
}

IMEFocus::~IMEFocus()
{
	SetFocus(nullptr, false);
	input_boxes.clear();
	g_focus = nullptr;
	RestoreLanguageBar();
}

void IMEFocus::Draw(void* context)
{
	if (revert_level3_drawing)
	{
		ImeUi_RenderUI(true, false);
	}

	for (InputBoxList::Node* node = input_boxes.begin(); node != input_boxes.end(); node = node->next)
	{
		node->box->Draw(context);
	}

	if (revert_level3_drawing)
	{
		ImeUi_RenderUI(false, true);
	}
	else
	{
		ImeUi_RenderUI(true, true);
	}
}

CImeUiFont_Base* IMEFocus::GetSymbolFont()
{
	return &g_symbolFont;
}

void IMEFocus::SetSupportLevel(int level)
{
	ImeUi_SetSupportLevel(level);
}

void IMEFocus::RevertLevel3Drawing(bool revert)
{
	revert_level3_drawing = revert;
}

bool IMEFocus::IgnoreHotKey(const MSG* msg) const
{
	return input_boxes.size() != 0 && ImeUi_IgnoreHotKey(msg);
}

IMEInputBox* IMEFocus::RegisterInputBox(IMEInputBox* box)
{
	if (box != nullptr)
	{
		if (focus == nullptr)
		{
			SetFocus(box, false);
		}

		input_boxes.push_back(box);
	}
	return box;
}

IMEInputBox* IMEFocus::GetFocus() const
{
	return focus;
}

void IMEFocus::SetFocus(IMEInputBox* box, bool force)
{
	if (!force && focus == box)
	{
		return;
	}

	if (focus != nullptr)
	{
		focus->OnKillFocus();
	}

	focus = box;

	if (box != nullptr)
	{
		box->OnSetFocus();
	}
}

int IMEFocus::NumInputBoxes() const
{
	return input_boxes.size();
}

IMEInputBox* IMEFocus::GetInputBox(int index) const
{
	if (index < 0)
	{
		return nullptr;
	}

	for (InputBoxList::Node* node = input_boxes.begin(); node != input_boxes.end(); node = node->next)
	{
		if (index-- == 0)
		{
			return node->box;
		}
	}

	return nullptr;
}

// A box that is removed loses the focus; no other box gets it.
IMEInputBox* IMEFocus::RemoveInputBox(int index)
{
	return RemoveInputBox(GetInputBox(index));
}

IMEInputBox* IMEFocus::RemoveInputBox(IMEInputBox* box)
{
	for (InputBoxList::Node* node = input_boxes.begin(); node != input_boxes.end(); node = node->next)
	{
		if (node->box != box)
		{
			continue;
		}

		if (focus == box)
		{
			focus->OnKillFocus();
			focus = nullptr;
		}

		input_boxes.erase(node);
		return box;
	}

	return nullptr;
}

void IMEFocus::OnSize(HWND hwnd, UINT wParam, LONG lParam)
{
	ImeUi_SetScreenDimension(LOWORD(lParam), HIWORD(lParam));
}

void IMEFocus::OnSetFocus()
{
	if (focus != nullptr)
	{
		focus->OnSetFocus();
	}
}

void IMEFocus::OnKillFocus()
{
	if (focus != nullptr)
	{
		focus->OnKillFocus();
	}
}

bool IMEFocus::OnMouseMove(HWND hwnd, UINT wParam, LONG lParam)
{
	return false;
}

bool IMEFocus::OnLButtonDown(HWND hwnd, UINT wParam, LONG lParam)
{
	return false;
}

bool IMEFocus::OnLButtonUp(HWND hwnd, UINT wParam, LONG lParam)
{
	return false;
}

bool IMEFocus::OnChar(UINT ch)
{
	return focus != nullptr && focus->HandleWideChar(static_cast<U16>(ch));
}

bool IMEFocus::OnKeyDown(UINT key)
{
	return focus != nullptr && focus->HandleKey(key);
}

// Without input boxes the messages are left alone.
bool IMEFocus::WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam, int* out_result)
{
	bool trapped = false;
	LRESULT result = 0;

	if (input_boxes.size() != 0)
	{
		result = ImeUi_ProcessMessage(hwnd, msg, wParam, lParam, &trapped);
		if (!trapped)
		{
			result = 0;
		}

		switch (msg)
		{
		case WM_SIZE:
			OnSize(hwnd, static_cast<UINT>(wParam), static_cast<LONG>(lParam));
			break;

		case WM_ACTIVATE:
			ImeUi_ToggleLanguageBar(LOWORD(wParam) == WA_INACTIVE);
			break;

		case WM_SETFOCUS:
			OnSetFocus();
			break;

		case WM_KILLFOCUS:
			OnKillFocus();
			break;
		}
	}

	*out_result = static_cast<int>(result);	// the IME messages' results fit
	return trapped;
}

const IMEUI_APPEARANCE* IMEFocus::GetDefaultAppearance()
{
	static IMEUI_APPEARANCE appearance;
	static bool initialized = false;

	if (!initialized)
	{
		initialized = true;

		// The DLL this code is in. (The shipped code loads "ImeUi.dll" by
		// name.)
		HINSTANCE instance = nullptr;
		GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
			reinterpret_cast<LPCWSTR>(&g_symbolFont), &instance);

		memset(&appearance, 0, sizeof(appearance));
		appearance.symbolFont = &g_symbolFont;
		appearance.symbolColor = LoadResourceNumber(instance, IDS_SYMBOL_COLOR);
		appearance.symbolColorOff = LoadResourceNumber(instance, IDS_SYMBOL_COLOR_OFF);
		appearance.symbolColorText = LoadResourceNumber(instance, IDS_SYMBOL_COLOR_TEXT);
		appearance.symbolHeight = static_cast<BYTE>(LoadResourceNumber(instance, IDS_SYMBOL_HEIGHT));
		appearance.symbolPlacement = static_cast<BYTE>(LoadResourceNumber(instance, IDS_SYMBOL_PLACEMENT));
		appearance.symbolTranslucence = static_cast<BYTE>(LoadResourceNumber(instance, IDS_SYMBOL_TRANSLUCENCE));
		appearance.candColorBase = LoadResourceNumber(instance, IDS_CAND_COLOR_BASE);
		appearance.candColorBorder = LoadResourceNumber(instance, IDS_CAND_COLOR_BORDER);
		appearance.candColorText = LoadResourceNumber(instance, IDS_CAND_COLOR_TEXT);
		appearance.compColorInput = LoadResourceNumber(instance, IDS_COMP_COLOR_INPUT);
		appearance.compColorTargetConv = LoadResourceNumber(instance, IDS_COMP_COLOR_TARGET_CONV);
		appearance.compColorConverted = LoadResourceNumber(instance, IDS_COMP_COLOR_CONVERTED);
		appearance.compColorTargetNotConv = LoadResourceNumber(instance, IDS_COMP_COLOR_TARGET_NOT_CONV);
		appearance.compColorInputErr = LoadResourceNumber(instance, IDS_COMP_COLOR_INPUT_ERR);
		appearance.compTranslucence = static_cast<BYTE>(LoadResourceNumber(instance, IDS_COMP_TRANSLUCENCE));
		appearance.compColorText = LoadResourceNumber(instance, IDS_COMP_COLOR_TEXT);
	}

	return &appearance;
}
