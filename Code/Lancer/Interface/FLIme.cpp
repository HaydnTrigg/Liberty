#include <windows.h>

#include <DALib/DALib.h>
#include <ImeUi/IMEFocus.h>
#include <ImeUi/ImeUi.h>
#include <RP9/RenderPipeline.h>

#include "Main.h"
#include "cmn/Font.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RGBA.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "Interface/FLIme.h"
#include "Interface/RichTextEditWin.h"

/*
 * Interface/FLIme.cpp
 *
 * The game's side of imeui.dll's IME aware input boxes. The focus object
 * (FLImeFocus) gives the library its drawing primitives: the IME's
 * rectangles go through the quad cache ("IMEbkground"), its symbols are a
 * triangle fan with a text of the "ConfirmPlayerText" font ("IMEtext"). The
 * input box of an edit control (FLImeInputBox, made by RichTextEditWin)
 * passes its text on to the control and draws the composition with that
 * font. FLIme_Init makes the focus object if imeui.dll loads and an IME is
 * installed; FLIme_Draw draws the IME's windows over everything.
 */

// imeui.dll's drawing primitives.
struct FLImeFocus : public IMEFocus
{
	FLImeFocus(HWND hwnd);
	~FLImeFocus() override;

	// A rectangle of the IME, moved left by the width of the focused box's
	// text.
	void DrawRect(int x1, int y1, int x2, int y2, DWORD color) override;

	// A polygon (a triangle fan around the first vertex, in the colours of
	// the others) with the text centred on the first vertex.
	void DrawSymbol(const WCHAR* text, DWORD color, const IMEUI_VERTEX* vertices, UINT count) override;

	Font::String* symbol;		// DrawSymbol's text
};

namespace
{
	QuadGroup imeText("IMEtext");
	QuadGroup imeBkground("IMEbkground");

	IFont* imeFont = nullptr;
	FLImeFocus* imeFocus = nullptr;

	// The font of the IME's texts, looked up on first use.
	IFont* GetImeFont()
	{
		if (imeFont == nullptr)
		{
			imeFont = Font::FindFont("ConfirmPlayerText");
		}
		return imeFont;
	}

	// A string of the IME's font, without a shadow.
	Font::String* CreateImeString()
	{
		Font::String* string = Font::CreateString();
		string->set_font(GetImeFont());
		string->set_shadow(false);
		return string;
	}
}

FLImeFocus::FLImeFocus(HWND hwnd) : IMEFocus(hwnd)
{
	symbol = CreateImeString();
}

FLImeFocus::~FLImeFocus()
{
	if (symbol != nullptr)
	{
		symbol->Release();
	}
}

void FLImeFocus::DrawSymbol(const WCHAR* text, DWORD color, const IMEUI_VERTEX* vertices, UINT count)
{
	glBegin(GL_TRIANGLE_FAN);
	glVertex3f(vertices[0].sx, vertices[0].sy, 0.0f);
	for (UINT i = 1; i < count; i++)
	{
		DWORD vertexColor = vertices[i].color;
		glColor3ub(static_cast<BYTE>(vertexColor >> 16), static_cast<BYTE>(vertexColor >> 8),
			static_cast<BYTE>(vertexColor));
		glVertex3f(vertices[i].sx, vertices[i].sy, 0.0f);
		UINT next = (i == count - 1) ? 1 : i + 1;
		glVertex3f(vertices[next].sx, vertices[next].sy, 0.0f);
	}
	glEnd();

	QuadGroup old = Font::SetGroup(imeText);
	int x = static_cast<int>(vertices[0].sx);
	int y = static_cast<int>(vertices[0].sy);
	Font::SetColor(ColorToRGBA(color));
	symbol->set_text(text);
	TextSize size = symbol->get_size();

	float pos[2];
	pos[0] = static_cast<float>(x - static_cast<int>(size.width / 2));
	pos[1] = static_cast<float>(y - static_cast<int>(size.height / 2));
	symbol->draw(pos, 0.0f, 0.0f);
	Font::SetGroup(old);
}

void FLImeFocus::DrawRect(int x1, int y1, int x2, int y2, DWORD color)
{
	FLImeInputBox* box = static_cast<FLImeInputBox*>(GetFocus());
	TextSize size = box->text->get_size();
	x1 -= size.width;
	x2 -= size.width;
	QuadCache::SetGroup(imeBkground);

	QuadRect rect;
	rect.x0 = static_cast<float>(x1);
	rect.y0 = static_cast<float>(y1);
	rect.x1 = static_cast<float>(x2);
	rect.y1 = static_cast<float>(y2);
	QuadRect uv;
	uv.x0 = 0.0f;
	uv.y0 = 0.0f;
	uv.x1 = 1.0f;
	uv.y1 = 1.0f;
	float width = rect.x1 - rect.x0 + 1.0f;
	float height = rect.y1 - rect.y0 + 1.0f;
	if (QuadCache::Clip(&rect.x0, &rect.x1, &uv.x0, &uv.x1, 0.0f, static_cast<float>(screenWidth - 1), width) &&
		QuadCache::Clip(&rect.y0, &rect.y1, &uv.y0, &uv.y1, 0.0f, static_cast<float>(screenHeight - 1), height))
	{
		QuadCache::GetBatch(QuadCache::defaultImage, 0, true)->add_quad(rect, uv, color);
	}
}

void FLIme_Draw()
{
	IMEFocus* focus = IMEFocus::GetSingleton();
	if (focus != nullptr && focus->NumInputBoxes() != 0)
	{
		glMatrixMode(GL_PROJECTION);
		glPushProjection();
		glOrthoScreen();

		U32 magFilter, minFilter;
		DALib::Pipeline->get_texture_stage_state(0, D3DTSS_MAGFILTER, &magFilter);
		DALib::Pipeline->get_texture_stage_state(0, D3DTSS_MINFILTER, &minFilter);
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MAGFILTER, D3DTEXF_POINT);
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MINFILTER, D3DTEXF_POINT);

		ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);
		ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
		glDisable(GL_CULL_FACE);

		focus->Draw(nullptr);
		QuadCache::Flush(DALib::Pipeline, imeBkground);
		QuadCache::Flush(DALib::Pipeline, imeText);

		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MAGFILTER, magFilter);
		DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MINFILTER, minFilter);
		glEnable(GL_CULL_FACE);
		glPopProjection();
	}
}

FLImeFocus* FLIme_Init()
{
	if (LoadLibraryA("ImeUi.dll"))
	{
		imeFocus = new FLImeFocus(mainWindow);
		if (!imeFocus->IsImeAvailable())
		{
			delete imeFocus;
			imeFocus = nullptr;
		}
	}
	return imeFocus;
}

void FLIme_Shutdown()
{
	delete imeFocus;
	imeFocus = nullptr;
}

FLImeInputBox::FLImeInputBox(RichTextEditWin* owner) : IMEInputBox(GetImeFont()->get_logfont()), owner(owner),
	composition(nullptr), text(nullptr)
{
	composition = CreateImeString();
	text = CreateImeString();
}

FLImeInputBox::~FLImeInputBox()
{
	if (composition != nullptr)
	{
		composition->Release();
	}
	if (text != nullptr)
	{
		text->Release();
	}
}

void FLImeInputBox::UpdatedText(const U16* string)
{
	const wchar_t* value = reinterpret_cast<const wchar_t*>(string);
	owner->set_text(value, nullptr);
	text->set_text(value);
}

void FLImeInputBox::Resize(const RECT* rect)
{
	RECT origin;
	origin.left = 0;
	origin.top = 0;
	origin.right = rect->right;
	origin.bottom = rect->bottom;
	IMEInputBox::Resize(&origin);
}

void FLImeInputBox::DrawText(int x, int y, DWORD color, const WCHAR* string)
{
	QuadGroup old = Font::SetGroup(imeText);
	TextSize size = text->get_size();
	x -= size.width;
	Font::SetColor(ColorToRGBA(color));
	composition->set_text(string);
	float pos[2];
	pos[0] = static_cast<float>(GetMarginX() + x);
	pos[1] = static_cast<float>(GetMarginY() + y);
	composition->draw(pos, 0.0f, 0.0f);
	Font::SetGroup(old);
	QuadCache::Flush(DALib::Pipeline, imeBkground);
	QuadCache::Flush(DALib::Pipeline, imeText);
}
