#include "ImeUi.h"

#include <imm.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <objbase.h>
#include <msctf.h>					// CLSID_TF_LangBarMgr
#include <ctfutb.h>					// ITfLangBarMgr, TF_SFT_*
#include <VersionHelpers.h>

#include <vector>

/*
 * ImeUi.cpp
 *
 * imeui.dll - Microsoft's ImeUi library, 2002 version.
 *
 * Ported from the shipped imeui.dll, where it is the third object file; the
 * names are the library's own (a later version ships with the DirectX SDK as
 * DXUT's ImeUi.cpp). The shipped build is a Unicode one that also runs on
 * Windows 95 / 98 / Me through the Microsoft Layer for Unicode and a set of
 * ANSI stand-ins for the IMM calls; that part is left out, the library here
 * always talks to the Unicode IMM.
 */

#define MAX_CANDIDATE_LENGTH	256
#define COUNTOF(a)				(sizeof(a) / sizeof((a)[0]))

#define LANG_CHT				MAKELANGID(LANG_CHINESE, SUBLANG_CHINESE_TRADITIONAL)
#define LANG_CHS				MAKELANGID(LANG_CHINESE, SUBLANG_CHINESE_SIMPLIFIED)

// An IME id is its language in the low word and its major / minor file
// version in the high one. Zero for anything that is not one of the Chinese
// IMEs the library knows.
#define MAKEIMEVERSION(major, minor)	((DWORD)(((BYTE)(major) << 24) | ((BYTE)(minor) << 16)))
#define IMEID_VER(id)					((id) & 0xffff0000)
#define IMEID_LANG(id)					((id) & 0x0000ffff)

// A keyboard layout handle's 32 bits (the layout id the IMEs are known by).
static DWORD HklBits(HKL kl)
{
	return static_cast<DWORD>(reinterpret_cast<uintptr_t>(kl));
}

#define _CHT_HKL_NEW_PHONETIC	0xE0080404			// New Phonetic (the 32 bits of the keyboard layout)
#define _CHT_HKL_NEW_CHANG_JIE	0xE0090404			// New Chang Jie
#define _CHT_IMEFILENAME		"TINTLGNT.IME"		// New Phonetic
#define _CHT_IMEFILENAME2		"CINTLGNT.IME"		// New Chang Jie
#define _CHT_IMEFILENAME3		"MSTCIPHA.IME"		// Phonetic 5.1
#define IMEID_CHT_VER42			(LANG_CHT | MAKEIMEVERSION(4, 2))	// New(Phonetic/ChanJie)IME98  : 4.2.x.x // Win98
#define IMEID_CHT_VER43			(LANG_CHT | MAKEIMEVERSION(4, 3))	// New(Phonetic/ChanJie)IME98a : 4.3.x.x // Win2k
#define IMEID_CHT_VER44			(LANG_CHT | MAKEIMEVERSION(4, 4))	// New ChanJie IME98b          : 4.4.x.x // WinXP
#define IMEID_CHT_VER50			(LANG_CHT | MAKEIMEVERSION(5, 0))	// New(Phonetic/ChanJie)IME5.0 : 5.0.x.x // WinME
#define IMEID_CHT_VER51			(LANG_CHT | MAKEIMEVERSION(5, 1))	// New(Phonetic/ChanJie)IME5.1 : 5.1.x.x // IME2002(w/OfficeXP)
#define IMEID_CHT_VER52			(LANG_CHT | MAKEIMEVERSION(5, 2))	// New(Phonetic/ChanJie)IME5.2 : 5.2.x.x // IME2002a(w/WinXP)
#define IMEID_CHT_VER60			(LANG_CHT | MAKEIMEVERSION(6, 0))	// New(Phonetic/ChanJie)IME6.0 : 6.0.x.x // New IME 6.0(web download)

#define _CHS_HKL				0xE00E0804			// MSPY
#define _CHS_IMEFILENAME		"PINTLGNT.IME"		// MSPY1.5/2/3
#define _CHS_IMEFILENAME2		"MSSCIPYA.IME"		// MSPY3 for OfficeXP
#define IMEID_CHS_VER41			(LANG_CHS | MAKEIMEVERSION(4, 1))	// MSPY1.5	// SCIME97 or MSPY1.5 (w/Win98, Office97)
#define IMEID_CHS_VER42			(LANG_CHS | MAKEIMEVERSION(4, 2))	// MSPY2	// Win2k/WinME
#define IMEID_CHS_VER53			(LANG_CHS | MAKEIMEVERSION(5, 3))	// MSPY3	// WinXP

#define LCID_INVARIANT			MAKELCID(MAKELANGID(LANG_ENGLISH, SUBLANG_ENGLISH_US), SORT_DEFAULT)

// The colours of the composition string, with the translucence of the
// current support level worked in.
struct _SkinCompStr
{
	DWORD colorInput;
	DWORD colorTargetConv;
	DWORD colorConverted;
	DWORD colorTargetNotConv;
	DWORD colorInputErr;
};

// The input context as the IMEs see it (Win98 DDK version of imm.h).
typedef struct tagINPUTCONTEXT2
{
	HWND			hWnd;
	BOOL			fOpen;
	POINT			ptStatusWndPos;
	POINT			ptSoftKbdPos;
	DWORD			fdwConversion;
	DWORD			fdwSentence;
	union
	{
		LOGFONTA	A;
		LOGFONTW	W;
	} lfFont;
	COMPOSITIONFORM	cfCompForm;
	CANDIDATEFORM	cfCandForm[4];
	HIMCC			hCompStr;
	HIMCC			hCandInfo;
	HIMCC			hGuideLine;
	HIMCC			hPrivate;
	DWORD			dwNumMsgBuf;
	HIMCC			hMsgBuf;
	DWORD			fdwInit;
	DWORD			dwReserve[3];
} INPUTCONTEXT2, *LPINPUTCONTEXT2;

// Where and how the text of the focused input box is drawn.
struct CompStringAttribute
{
	UINT				caretX;
	UINT				caretY;
	CImeUiFont_Base*	pFont;
	DWORD				colorComp;
	DWORD				colorCand;
	RECT				margins;
};

// g_aszIndicator
#define INDICATOR_NON_IME		0
#define INDICATOR_CHS			1
#define INDICATOR_CHT			2
#define INDICATOR_KOREAN		3
#define INDICATOR_JAPANESE		4

#define GETLANG()				LOWORD(g_hklCurrent)
#define GETPRIMLANG()			((WORD)PRIMARYLANGID(GETLANG()))
#define GETSUBLANG()			SUBLANGID(GETLANG())

#define _IsLeadByte(x)			(LeadByteTable[(BYTE)(x)])

//--------------------------------------------------------------------------//
// Globals
//--------------------------------------------------------------------------//

void (*ImeUiCallback_DrawRect)(int x1, int y1, int x2, int y2, DWORD color);
void* (*ImeUiCallback_Malloc)(size_t bytes);
void (*ImeUiCallback_Free)(void* ptr);
void (*ImeUiCallback_DrawFans)(const IMEUI_VERTEX* vertices, UINT count);
void (*ImeUiCallback_OnChar)(WCHAR ch);
void (*ImeUiCallback_OnKey)(UINT vk);

static IMEUI_APPEARANCE gSkinIME =
{
	0,			// symbolColor
	0x404040,	// symbolColorOff
	0xff000000,	// symbolColorText
	24,			// symbolHeight
	0xa0,		// symbolTranslucence
	0,			// symbolPlacement
	nullptr,	// symbolFont
	0xffffffff,	// candColorBase
	0xff000000,	// candColorBorder
	0,			// candColorText
	0x00ffff00,	// compColorInput
	0x000000ff,	// compColorTargetConv
	0x0000ff00,	// compColorConverted
	0x00ff0000,	// compColorTargetNotConv
	0x00ff0000,	// compColorInputErr
	0x80,		// compTranslucence
	0,			// compColorText
};
static _SkinCompStr gSkinCompStr;

// The character on the indicator, by language.
static LPCWSTR g_aszIndicator[] =
{
	L"A",
	L"\x4e2d",
	L"\x4e2d",
	L"\xac00",
	L"\x3042",
};
static LPCWSTR g_pszIndicatior = g_aszIndicator[INDICATOR_NON_IME];

static bool g_bInitialized = false;
static DWORD g_bDisableImeCompletely = false;
static bool g_bImeEnabled = false;
static HWND g_hwndMain;
static HWND g_hwndCurr = nullptr;
static HIMC g_himcOrg;
static DWORD g_dwIMELevel;
static DWORD g_dwIMELevelSaved;
static DWORD g_dwState = IMEUI_STATE_OFF;
static bool g_bInsertMode = true;
static bool bIsSendingKeyMessage = false;

// The input locale.
static HKL g_hklCurrent = 0;
static UINT g_uCodePage = 0;
static BYTE LeadByteTable[256];
static bool g_bIme;
static bool g_bChineseIME;

// The composition string.
static WCHAR g_szCompositionString[256];
static BYTE g_szCompAttrString[256];
static WCHAR g_szMultiLineCompString[256];
static DWORD g_IMECursorBytes = 0;
static DWORD g_IMECursorChars = 0;
static CompStringAttribute g_CaretInfo;
static UINT g_uCaretBlinkTime = 0;
static UINT g_uCaretBlinkLast = 0;
static bool g_bCaretDraw = false;

// The candidate list and the reading window, which is shown in its place.
static WCHAR g_szCandidate[MAX_CANDLIST][MAX_CANDIDATE_LENGTH];
static DWORD g_dwSelection;
static DWORD g_dwCount;
static UINT g_uCandPageSize;
static bool g_bCandList = false;
static bool g_bVerticalCand = true;
static bool g_bReadingWindow = false;
static bool g_bHorizontalReading = false;
static WCHAR g_szReadingString[32];
static int g_iReadingError;

// The indicator.
static UINT g_screenWidth;
static UINT g_screenHeight;
static double lastSwirl;
static DWORD swirl = 0;

static DWORD g_dwPrevFloat;

// IMM entry points that are not in imm.h, and the private ones of the IME.
static LPINPUTCONTEXT2 (WINAPI* _ImmLockIMC)(HIMC hIMC);
static BOOL (WINAPI* _ImmUnlockIMC)(HIMC hIMC);
static LPVOID (WINAPI* _ImmLockIMCC)(HIMCC hIMCC);
static BOOL (WINAPI* _ImmUnlockIMCC)(HIMCC hIMCC);
static UINT (WINAPI* _GetReadingString)(HIMC himc, UINT uReadingBufLen, LPWSTR lpwReadingBuf, PINT pnErrorIndex, BOOL* pfIsVertical, PUINT puMaxReadingLen);
static BOOL (WINAPI* _ShowReadingWindow)(HIMC himc, BOOL bShow);

static void DrawCaret(DWORD x, DWORD y, DWORD height);
static void DrawImeIndicator();
static void ComposeCandidateLine(LPWSTR psz, int index, LPCWSTR pszCandidate);
static void SendControlKeys(UINT vk, UINT num);
static void CancelCompString(HWND hwnd, bool bUseBackSpace = true, int iNewStrLen = 0);
static void MoveCaretToEndOfCompString();
static void InitCompStringData();
static void SendCompString();
static DWORD GetCandidateList(HIMC himc, DWORD dwIndex, LPCANDIDATELIST* ppCandList);
static DWORD GetImeId(UINT uIndex = 0);
static void GetReadingString(HWND hWnd);
static void GetReadingWindowOrientation(DWORD dwId);
static void SetSupportLevel(DWORD dwImeLevel);
static void SetCompStringColor();
static void CheckToggleState();
static void CheckInputLocale();
static void SetImeApi();

//--------------------------------------------------------------------------//
// Key messages
//--------------------------------------------------------------------------//

static void SendKeyMsg(HWND hwnd, UINT msg, WPARAM wp)
{
	bIsSendingKeyMessage = true;
	SendMessageA(hwnd, msg, wp, 0);
	bIsSendingKeyMessage = false;
}

// Presses a key num times: through the key callback when there is one, with
// WM_KEYDOWN messages and one final WM_KEYUP otherwise.
static void SendControlKeys(UINT vk, UINT num)
{
	if (num == 0)
	{
		return;
	}

	for (UINT i = 0; i < num; i++)
	{
		if (ImeUiCallback_OnKey)
		{
			ImeUiCallback_OnKey(vk);
		}
		else
		{
			SendKeyMsg(g_hwndCurr, WM_KEYDOWN, vk);
		}
	}

	if (!ImeUiCallback_OnKey)
	{
		SendKeyMsg(g_hwndCurr, WM_KEYUP, vk);
	}
}

// Delivers the composition string to the application, a character at a time.
static void SendCompString()
{
	const int iLen = lstrlenW(g_szCompositionString);

	for (int i = 0; i < iLen; i++)
	{
		if (ImeUiCallback_OnChar)
		{
			ImeUiCallback_OnChar(g_szCompositionString[i]);
		}
		else
		{
			SendMessageW(g_hwndCurr, WM_CHAR, (WPARAM)g_szCompositionString[i], 0);
		}
	}
}

// Level 3: takes the composition string back out of the application's input
// box, with key presses.
//
// The caller clears bUseBackSpace when a new composition string may follow
// right away. If the application is in overwriting mode and the new string is
// shorter than the current one, the current one is only deleted down to the
// length of the new one; the caret then goes to its start and the new string
// overwrites the rest.
static void CancelCompString(HWND hwnd, bool bUseBackSpace, int iNewStrLen)
{
	if (g_dwIMELevel != 3)
	{
		return;
	}

	const int cc = lstrlenW(g_szCompositionString);

	MoveCaretToEndOfCompString();

	if (bUseBackSpace || g_bInsertMode)
	{
		iNewStrLen = 0;
	}

	if (iNewStrLen < cc)
	{
		for (int i = 0; i < cc - iNewStrLen; i++)
		{
			if (ImeUiCallback_OnKey)
			{
				ImeUiCallback_OnKey(VK_BACK);
			}
			else
			{
				SendKeyMsg(hwnd, WM_KEYDOWN, VK_BACK);
				SendMessageA(hwnd, WM_CHAR, 8, 0);	// backspace character
			}
		}

		if (!ImeUiCallback_OnKey)
		{
			SendKeyMsg(hwnd, WM_KEYUP, VK_BACK);
		}
	}
	else
	{
		iNewStrLen = cc;
	}

	SendControlKeys(VK_LEFT, iNewStrLen);
}

static void MoveCaretToEndOfCompString()
{
	SendControlKeys(VK_RIGHT, lstrlenW(g_szCompositionString) - g_IMECursorChars);
}

static void InitCompStringData()
{
	g_IMECursorBytes = 0;
	g_IMECursorChars = 0;
	memset(&g_szCompositionString, 0, sizeof(g_szCompositionString));
	memset(&g_szCompAttrString, 0, sizeof(g_szCompAttrString));
}

//--------------------------------------------------------------------------//
// Rendering
//--------------------------------------------------------------------------//

static void DrawCaret(DWORD x, DWORD y, DWORD height)
{
	if (g_bCaretDraw)
	{
		ImeUiCallback_DrawRect(x, y + 1, x + 2, y + height - 1, g_CaretInfo.colorComp);
	}
}

/*
 * Draws the composition string, the candidate list or reading window and the
 * indicator. In this version of the library that is all one function; only
 * the indicator has one of its own.
 */
void ImeUi_RenderUI(bool bDrawCompAttr, bool bDrawOtherUi)
{
	if (!g_bInitialized || !g_bImeEnabled || !g_CaretInfo.pFont)
	{
		return;
	}
	if (!bDrawCompAttr && !bDrawOtherUi)
	{
		return;	// error case
	}
	if (g_dwIMELevel == 2 && !bDrawOtherUi)
	{
		return;	// 1st call for level 3 support
	}

	if (bDrawOtherUi)
	{
		DrawImeIndicator();
	}

	// Process timer for caret blink
	const UINT uCurrentTime = GetTickCount();
	if (uCurrentTime - g_uCaretBlinkLast > g_uCaretBlinkTime)
	{
		g_uCaretBlinkLast = uCurrentTime;
		g_bCaretDraw = !g_bCaretDraw;
	}

	int i = 0;

	g_CaretInfo.pFont->SetColor(g_CaretInfo.colorComp);

	const int len = lstrlenW(g_szCompositionString);

	DWORD bgX = g_CaretInfo.caretX;
	DWORD bgY = g_CaretInfo.caretY;
	DWORD candX = 0;
	DWORD candY = 0;
	LPWSTR pszMlcs = g_szMultiLineCompString;

	DWORD uDummy;
	DWORD wCompChar = 0;
	DWORD hCompChar;
	g_CaretInfo.pFont->GetTextExtent(L" ", &uDummy, &hCompChar);
	if (g_dwIMELevel == 3 && g_IMECursorBytes && g_szCompositionString[0])
	{
		// shift starting point of drawing composition string according to the current caret position.
		const WCHAR temp = g_szCompositionString[g_IMECursorBytes];
		g_szCompositionString[g_IMECursorBytes] = 0;
		g_CaretInfo.pFont->GetTextExtent(g_szCompositionString, &wCompChar, &hCompChar);
		g_szCompositionString[g_IMECursorBytes] = temp;
		bgX -= wCompChar;
	}

	//
	// Draw the background colors for IME text nuggets
	//
	bool saveCandPos = false;
	const DWORD dwCompLineStart = bgX;
	DWORD bgXnext = bgX;

	// Korean uses composition attribute as blinking block caret
	if (GETPRIMLANG() != LANG_KOREAN || g_bCaretDraw)
	{
		for (i = 0; i < len; i++)
		{
			DWORD bgColor = 0x00000000;

			bgX = bgXnext;
			const WCHAR cSave = g_szCompositionString[i + 1];
			g_szCompositionString[i + 1] = 0;
			g_CaretInfo.pFont->GetTextExtent(g_szCompositionString, &bgXnext, &hCompChar);
			g_szCompositionString[i + 1] = cSave;
			bgXnext += dwCompLineStart;
			wCompChar = bgXnext - bgX;

			switch (g_szCompAttrString[i])
			{
			case ATTR_INPUT:
				bgColor = gSkinCompStr.colorInput;
				break;

			case ATTR_TARGET_CONVERTED:
				bgColor = gSkinCompStr.colorTargetConv;
				if (IMEID_LANG(GetImeId()) != LANG_CHS)
				{
					saveCandPos = true;
				}
				break;

			case ATTR_CONVERTED:
				bgColor = gSkinCompStr.colorConverted;
				break;

			case ATTR_TARGET_NOTCONVERTED:
				// This is the one the user is working with currently
				bgColor = gSkinCompStr.colorTargetNotConv;
				break;

			case ATTR_INPUT_ERROR:
				bgColor = gSkinCompStr.colorInputErr;
				break;
			}

			if (g_dwIMELevel == 3 && bDrawCompAttr)
			{
				if ((LONG)bgX >= g_CaretInfo.margins.left && (LONG)bgX <= g_CaretInfo.margins.right)
				{
					ImeUiCallback_DrawRect(bgX, bgY, bgX + wCompChar, bgY + hCompChar, bgColor);
				}
			}
			else if (g_dwIMELevel == 2)
			{
				// make sure enough buffer space (possible space, NUL for current line, 2 more NUL)
				// are available in multiline composition string buffer
				const bool bWrite = (pszMlcs - g_szMultiLineCompString) < (int)COUNTOF(g_szMultiLineCompString) - 5;

				ImeUiCallback_DrawRect(bgX, bgY, bgX + wCompChar, bgY + hCompChar, bgColor);
				if (bWrite)
				{
					*pszMlcs++ = g_szCompositionString[i];
				}
				if ((DWORD)i == g_IMECursorBytes)
				{
					DrawCaret(bgX, bgY, hCompChar);
				}
			}

			if ((saveCandPos && candX == 0) ||
				(IMEID_LANG(GetImeId()) == LANG_CHS && i == (int)g_IMECursorChars))
			{
				candX = bgX;
				candY = bgY;
			}
			saveCandPos = false;
		}
	}

	bgX = bgXnext;
	if (g_dwIMELevel == 2)
	{
		// in case the caret in composition string is at the end of it, draw it here
		if (len != 0 && (DWORD)i == g_IMECursorBytes)
		{
			DrawCaret(bgX, bgY, hCompChar);
		}

		// Draw composition string.
		*pszMlcs++ = 0;
		*pszMlcs++ = 0;

		DWORD x = g_CaretInfo.caretX;
		DWORD y = g_CaretInfo.caretY;
		pszMlcs = g_szMultiLineCompString;
		while (*pszMlcs && (pszMlcs - g_szMultiLineCompString) < (int)COUNTOF(g_szMultiLineCompString))
		{
			g_CaretInfo.pFont->SetPosition(x, y);
			g_CaretInfo.pFont->DrawText(pszMlcs);
			pszMlcs += lstrlenW(pszMlcs) + 1;
			x = g_CaretInfo.margins.left;
			y += hCompChar;
		}
	}

	if (!bDrawOtherUi)
	{
		return;
	}

	//
	// Draw candidate list / reading window
	//
	if (!g_dwCount || g_szCandidate[0][0] == 0)
	{
		return;
	}

	// If position of candidate list is not initialized yet, set it here.
	if (candX == 0)
	{
		candX = g_CaretInfo.caretX;
		candY = g_CaretInfo.caretY;
	}

	SIZE largest;
	largest.cx = largest.cy = 0;

	DWORD uDigitWidth;
	DWORD uSpaceWidth;
	g_CaretInfo.pFont->GetTextExtent(L"0", &uDigitWidth, (DWORD*)&largest.cy);
	g_CaretInfo.pFont->GetTextExtent(L" ", &uSpaceWidth, (DWORD*)&largest.cy);
	const DWORD dwMarginX = (uSpaceWidth + 1) / 2;
	DWORD adwCandWidth[MAX_CANDLIST];

	// Find out the widest width of the candidate strings
	DWORD dwCandWidth = 0;
	if (g_bReadingWindow && g_bHorizontalReading)
	{
		g_CaretInfo.pFont->GetTextExtent(g_szReadingString, (DWORD*)&largest.cx, (DWORD*)&largest.cy);
	}
	else
	{
		for (i = 0; g_szCandidate[i][0] && (UINT)i < g_uCandPageSize; i++)
		{
			DWORD tx, ty;
			g_CaretInfo.pFont->GetTextExtent(g_szCandidate[i], &tx, &ty);
			if ((signed)tx > largest.cx)
			{
				largest.cx = tx;
			}
			if ((signed)ty > largest.cy)
			{
				largest.cy = ty;
			}
			adwCandWidth[i] = tx;
			dwCandWidth += tx;
		}
	}

	DWORD slotsUsed;
	if (g_bReadingWindow && g_dwCount < g_uCandPageSize)
	{
		slotsUsed = g_dwCount;
	}
	else
	{
		slotsUsed = g_uCandPageSize;
	}

	// Show candidate list above composition string if there isn't enough room below.
	DWORD dwCandHeight;
	if (g_bVerticalCand && !(g_bReadingWindow && g_bHorizontalReading))
	{
		dwCandHeight = slotsUsed * largest.cy + 2;
	}
	else
	{
		dwCandHeight = largest.cy + 2;
	}
	if (candY + hCompChar + dwCandHeight > g_screenHeight)
	{
		candY -= dwCandHeight;
	}
	else
	{
		candY += hCompChar;
	}
	if ((int)candY < 0)
	{
		candY = 0;
	}

	// Move candidate list horizontally to keep it inside of screen
	if (!g_bReadingWindow && IMEID_LANG(GetImeId()) == LANG_CHS)
	{
		dwCandWidth += dwMarginX * slotsUsed;
	}
	else if (g_bReadingWindow && g_bHorizontalReading)
	{
		dwCandWidth = largest.cx + 2 + dwMarginX * 2;
	}
	else if (g_bVerticalCand || g_bReadingWindow)
	{
		dwCandWidth = largest.cx + 2 + dwMarginX * 2;
	}
	else
	{
		dwCandWidth = slotsUsed * (largest.cx + 1) + 1;
	}
	if ((int)candX < 0)
	{
		candX = 0;
	}

	// Draw frame and background of candidate list / reading window
	int left = candX;
	int top = candY;
	int right = candX + dwCandWidth;
	int bottom = candY + dwCandHeight;
	ImeUiCallback_DrawRect(left, top, right, bottom, gSkinIME.candColorBorder);
	left++;
	top++;
	right--;
	bottom--;
	if (g_bReadingWindow || IMEID_LANG(GetImeId()) == LANG_CHS)
	{
		ImeUiCallback_DrawRect(left, top, right, bottom, gSkinIME.candColorBase);
	}
	else if (g_bVerticalCand)
	{
		// uDigitWidth is the max width of all digits.
		const int rightEdge = right;
		right = left + dwMarginX + uDigitWidth + uSpaceWidth / 2 - 1;
		ImeUiCallback_DrawRect(left, top, right, bottom, gSkinIME.candColorBase);
		left = right + 1;
		right = rightEdge;
		ImeUiCallback_DrawRect(left, top, right, bottom, gSkinIME.candColorBase);
	}
	else
	{
		for (i = 0; (DWORD)i < slotsUsed; i++)
		{
			ImeUiCallback_DrawRect(left, top, left + largest.cx, bottom, gSkinIME.candColorBase);
			left += largest.cx + 1;
		}
	}

	// Draw candidates / reading strings
	const DWORD colorSelected = 0xff000000 + (~(0x00ffffff & g_CaretInfo.colorCand));

	candX++;
	candY++;
	if (g_bReadingWindow && g_bHorizontalReading)
	{
		int iStart = -1;
		int iEnd = -1;
		int iDummy;
		candX += dwMarginX;

		// draw background of error character if it exists
		WCHAR szTemp[COUNTOF(g_szReadingString)];
		if (g_iReadingError >= 0)
		{
			lstrcpyW(szTemp, g_szReadingString);
			szTemp[g_iReadingError + 1] = 0;
			g_CaretInfo.pFont->GetTextExtent(szTemp, (DWORD*)&iEnd, (DWORD*)&iDummy);
			const WCHAR cSave = szTemp[g_iReadingError];
			szTemp[g_iReadingError] = 0;
			g_CaretInfo.pFont->GetTextExtent(szTemp, (DWORD*)&iStart, (DWORD*)&iDummy);
			szTemp[g_iReadingError] = cSave;
			ImeUiCallback_DrawRect(candX + iStart, candY, candX + iEnd, candY + largest.cy, gSkinIME.candColorBorder);
		}

		g_CaretInfo.pFont->SetPosition(candX, candY);
		g_CaretInfo.pFont->SetColor(g_CaretInfo.colorCand);
		g_CaretInfo.pFont->DrawText(g_szReadingString);

		// draw error character if it exists
		if (iStart >= 0)
		{
			g_CaretInfo.pFont->SetPosition(candX + iStart, candY);
			g_CaretInfo.pFont->SetColor(colorSelected);
			g_CaretInfo.pFont->DrawText(szTemp + g_iReadingError);
		}
	}
	else
	{
		for (i = 0; i < (int)g_uCandPageSize && (DWORD)i < g_dwCount; i++)
		{
			if (g_dwSelection == (DWORD)i)
			{
				g_CaretInfo.pFont->SetColor(colorSelected);

				if (g_bReadingWindow || g_bVerticalCand)
				{
					ImeUiCallback_DrawRect(candX, candY + i * largest.cy,
						candX - 1 + dwCandWidth, candY + (i + 1) * largest.cy,
						gSkinIME.candColorBorder);
				}
				else
				{
					ImeUiCallback_DrawRect(candX, candY,
						candX + adwCandWidth[i], candY + largest.cy,
						gSkinIME.candColorBorder);
				}
			}
			else
			{
				g_CaretInfo.pFont->SetColor(g_CaretInfo.colorCand);
			}

			if (g_szCandidate[i][0] != 0)
			{
				if (!g_bReadingWindow && !g_bVerticalCand)
				{
					g_CaretInfo.pFont->SetPosition(uSpaceWidth / 2 + candX, candY);
				}
				else
				{
					g_CaretInfo.pFont->SetPosition(dwMarginX + candX, candY + i * largest.cy);
				}
				g_CaretInfo.pFont->DrawText(g_szCandidate[i]);
			}

			if (!g_bReadingWindow && !g_bVerticalCand)
			{
				if (IMEID_LANG(GetImeId()) == LANG_CHS)
				{
					candX += adwCandWidth[i] + dwMarginX;
				}
				else
				{
					candX += largest.cx + 1;
				}
			}
		}
	}
}

/*
 * A pie of sixteen vertices that turns while the IME is on, with the
 * character of the input language on it.
 */
static void DrawImeIndicator()
{
	const bool bOn = g_dwState != IMEUI_STATE_OFF;

	IMEUI_VERTEX PieData[16];
	const float SizeOfPie = (float)gSkinIME.symbolHeight;

	memset(PieData, 0, sizeof(PieData));

	switch (gSkinIME.symbolPlacement)
	{
	case 0:	// vertical centering IME indicator
		if (SizeOfPie + g_CaretInfo.margins.right + 4 > g_screenWidth)
		{
			PieData[0].sx = (-SizeOfPie / 2) + g_CaretInfo.margins.left - 4;
		}
		else
		{
			PieData[0].sx = -(SizeOfPie / 2) + g_CaretInfo.margins.right + gSkinIME.symbolHeight + 4;
		}
		PieData[0].sy = (float)g_CaretInfo.margins.bottom - gSkinIME.symbolHeight / 2;
		break;

	case 1:	// upperleft
		PieData[0].sx = 4 + (SizeOfPie / 2);
		PieData[0].sy = 4 + (SizeOfPie / 2);
		break;

	case 2:	// upperright
		PieData[0].sx = g_screenWidth - (4 + (SizeOfPie / 2));
		PieData[0].sy = 4 + (SizeOfPie / 2);
		break;

	case 3:	// lowerright
		PieData[0].sx = g_screenWidth - (4 + (SizeOfPie / 2));
		PieData[0].sy = g_screenHeight - (4 + (SizeOfPie / 2));
		break;

	case 4:	// lowerleft
		PieData[0].sx = 4 + (SizeOfPie / 2);
		PieData[0].sy = g_screenHeight - (4 + (SizeOfPie / 2));
		break;
	}
	PieData[0].rhw = 1.0f;

	if (bOn)
	{
		if (GetTickCount() - lastSwirl > 250)
		{
			swirl++;
			lastSwirl = GetTickCount();
			if (swirl > 13)
			{
				swirl = 0;
			}
		}
	}
	else
	{
		swirl = 0;
	}

	for (int t1 = 1; t1 < 16; t1++)
	{
		const float radian = 2.0f * 3.1415926f * (t1 - 1 + (bOn * swirl)) / 14.0f;
		PieData[t1].sx = (float)(PieData[0].sx + SizeOfPie / 2 * cos(radian));
		PieData[t1].sy = (float)(PieData[0].sy + SizeOfPie / 2 * sin(radian));
		PieData[t1].rhw = 1.0f;
	}

	const DWORD dwTranslucence = ((DWORD)gSkinIME.symbolTranslucence) << 24;

	PieData[0].color = 0xffffff + dwTranslucence;
	if (!gSkinIME.symbolColor && bOn)
	{
		static const DWORD adwRainbow[15] =
		{
			0xff0000, 0xff3000, 0xff6000, 0xff9000, 0xffC000,
			0xffff00, 0xC0ff00, 0x90ff00, 0x60ff00, 0x30c0ff,
			0x00a0ff, 0x3090ff, 0x6060ff, 0x9030ff, 0xc000ff,
		};

		for (int t1 = 1; t1 < 16; t1++)
		{
			PieData[t1].color = adwRainbow[t1 - 1] + dwTranslucence;
		}
	}
	else
	{
		const DWORD dwColor = bOn ? gSkinIME.symbolColor : gSkinIME.symbolColorOff;
		for (int t1 = 1; t1 < 16; t1++)
		{
			PieData[t1].color = dwColor + dwTranslucence;
		}
	}

	ImeUiCallback_DrawFans(PieData, 16);

	float fHeight = gSkinIME.symbolHeight * 0.625f;

	// fix for Ent Gen #120 - reduce the height of character when Korean IME is on
	if (GETPRIMLANG() == LANG_KOREAN && bOn)
	{
		fHeight *= 0.8f;
	}

	if (gSkinIME.symbolFont)
	{
		// GOS deals height in points that is 1/72nd inch and assumes display device is 96dpi.
		fHeight = fHeight * 96 / 72;
		gSkinIME.symbolFont->SetHeight((UINT)fHeight);
		gSkinIME.symbolFont->SetColor(dwTranslucence | gSkinIME.symbolColorText);

		//
		// draw the proper symbol over the fan
		//
		DWORD w, h;
		LPCWSTR cszSymbol = (g_dwState == IMEUI_STATE_ON) ? g_pszIndicatior : g_aszIndicator[INDICATOR_NON_IME];

		gSkinIME.symbolFont->GetTextExtent(cszSymbol, &w, &h);
		gSkinIME.symbolFont->SetPosition((int)(PieData[0].sx) - w / 2, (int)(PieData[0].sy) - h / 2);
		gSkinIME.symbolFont->DrawText(cszSymbol);
	}
}

//--------------------------------------------------------------------------//
// Message handling
//--------------------------------------------------------------------------//

// A line of the candidate list: its digit and the candidate, with a blank
// between them (vertical list) or behind them (horizontal list).
static void ComposeCandidateLine(LPWSTR psz, int index, LPCWSTR pszCandidate)
{
	*psz++ = (WCHAR)(L'0' + (index % 10));
	if (g_bVerticalCand)
	{
		*psz++ = L' ';
	}
	while (*pszCandidate)
	{
		*psz++ = *pszCandidate++;
	}
	if (!g_bVerticalCand)
	{
		*psz++ = L' ';
	}
	*psz = 0;
}

// Reads one of the strings of the composition; out_str takes COUNTOF(
// g_szCompositionString) characters. Returns the length in characters.
static LONG GetCompositionString(HIMC himc, DWORD dwIndex, LPWSTR out_str)
{
	LONG lRet = ImmGetCompositionStringW(himc, dwIndex, out_str, COUNTOF(g_szCompositionString));
	if (lRet < 0)
	{
		// (the shipped code does not look for errors)
		lRet = 0;
	}

	lRet /= sizeof(WCHAR);
	out_str[lRet] = 0;
	return lRet;
}

// The reading window shows its characters next to each other as one string,
// with the one that is in error marked.
static void ComposeReadingString()
{
	g_iReadingError = -1;
	g_szReadingString[0] = 0;
	for (UINT i = 0; i < g_dwCount; i++)
	{
		if (g_dwSelection == (DWORD)i)
		{
			g_iReadingError = lstrlenW(g_szReadingString);
		}
		lstrcatW(g_szReadingString, g_szCandidate[i]);
	}
}

static void OnImeComposition(HWND hWnd, LPARAM lParam)
{
	HIMC himc = ImmGetContext(hWnd);
	if (!himc)
	{
		return;
	}

	WCHAR szCompStr[COUNTOF(g_szCompositionString)];

	// ResultStr must be processed before composition string.
	if (lParam & GCS_RESULTSTR)
	{
		GetCompositionString(himc, GCS_RESULTSTR, szCompStr);
		CancelCompString(g_hwndCurr, false, lstrlenW(szCompStr));
		lstrcpyW(g_szCompositionString, szCompStr);
		SendCompString();
		InitCompStringData();
	}

	//
	// Reads in the composition string.
	//
	if (lParam & GCS_COMPSTR)
	{
		GetCompositionString(himc, GCS_COMPSTR, szCompStr);

		// Remove the whole of the string
		CancelCompString(g_hwndCurr, false, lstrlenW(szCompStr));

		lstrcpyW(g_szCompositionString, szCompStr);

		// (the shipped code does not look for errors, and lets a full buffer
		// put the terminator one past its end)
		LONG lRet = ImmGetCompositionStringW(himc, GCS_COMPATTR, g_szCompAttrString, COUNTOF(g_szCompAttrString) - 1);
		if (lRet < 0)
		{
			lRet = 0;
		}
		g_szCompAttrString[lRet] = 0;

		// Older CHT IME uses composition string for reading string
		if (GETLANG() == LANG_CHT && !GetImeId())
		{
			const int chars = lstrlenW(g_szCompositionString);
			if (chars)
			{
				g_dwCount = 4;
				g_dwSelection = (DWORD)-1;	// don't select any candidate

				for (int i = 3; i >= 0; i--)
				{
					if (i > chars - 1)
					{
						g_szCandidate[i][0] = 0;
					}
					else
					{
						g_szCandidate[i][0] = g_szCompositionString[i];
						g_szCandidate[i][1] = 0;
					}
				}
				g_uCandPageSize = MAX_CANDLIST;
				memset(g_szCompositionString, 0, 4 * sizeof(WCHAR));
				g_bReadingWindow = true;
				GetReadingWindowOrientation(0);
				if (g_bHorizontalReading)
				{
					ComposeReadingString();
				}
			}
			else
			{
				g_dwCount = 0;
			}
		}

		// get caret position in composition string
		g_IMECursorBytes = ImmGetCompositionStringW(himc, GCS_CURSORPOS, nullptr, 0);
		g_IMECursorChars = g_IMECursorBytes;

		if (g_dwIMELevel == 3)
		{
			// send composition string via WM_CHAR
			SendCompString();
			// move caret to appropreate location
			SendControlKeys(VK_LEFT, lstrlenW(g_szCompositionString + g_IMECursorBytes));
		}
	}

	ImmReleaseContext(hWnd, himc);
}

static void OnImeCandidateList(HWND hWnd)
{
	g_bCandList = true;

	HIMC himc = ImmGetContext(hWnd);
	if (!himc)
	{
		return;
	}

	g_bReadingWindow = false;

	LPCANDIDATELIST lpCandList = nullptr;
	if (GetCandidateList(himc, 0, &lpCandList))
	{
		g_dwSelection = lpCandList->dwSelection;
		g_dwCount = lpCandList->dwCount;

		UINT startOfPage = 0;
		if (GETLANG() == LANG_CHS && GetImeId())
		{
			// MSPY (CHS IME) has variable number of candidates in candidate window
			// find where current page starts, and the size of current page
			const UINT maxCandChar = 18;
			UINT cChars = 0;
			UINT i;
			for (i = 0; i < g_dwCount; i++)
			{
				const UINT uLen = lstrlenW((LPCWSTR)((const BYTE*)lpCandList + lpCandList->dwOffset[i])) + 1;
				if (uLen + cChars > maxCandChar)
				{
					if (i > g_dwSelection)
					{
						break;
					}
					startOfPage = i;
					cChars = uLen;
				}
				else
				{
					cChars += uLen;
				}
			}
			g_uCandPageSize = i - startOfPage;
		}
		else
		{
			g_uCandPageSize = __min(lpCandList->dwPageSize, MAX_CANDLIST);
			if (g_uCandPageSize == 0)
			{
				// (the shipped code divides by this as it comes)
				g_uCandPageSize = MAX_CANDLIST;
			}
			startOfPage = (g_dwSelection / g_uCandPageSize) * g_uCandPageSize;
		}

		g_dwSelection = (GETLANG() == LANG_CHS && !GetImeId()) ? (DWORD)-1 : g_dwSelection - startOfPage;

		memset(&g_szCandidate, 0, sizeof(g_szCandidate));
		for (UINT i = startOfPage, j = 0; i < lpCandList->dwCount && j < g_uCandPageSize; i++, j++)
		{
			ComposeCandidateLine(g_szCandidate[j], j + 1, (LPCWSTR)((const BYTE*)lpCandList + lpCandList->dwOffset[i]));
		}

		// don't display selection in candidate list in case of Korean and old Chinese IME.
		if (GETPRIMLANG() == LANG_KOREAN || (GETLANG() == LANG_CHT && !GetImeId()))
		{
			g_dwSelection = (DWORD)-1;
		}
	}

	if (lpCandList)
	{
		ImeUiCallback_Free(lpCandList);
	}
	ImmReleaseContext(hWnd, himc);
}

/*
 * Takes what the library needs from the messages of the window.
 */
LPARAM ImeUi_ProcessMessage(HWND hWnd, UINT uMsg, WPARAM wParam, LPARAM lParam, bool* trapped)
{
	static LPARAM lAlt = 0x80000000;
	static LPARAM lCtrl = 0x80000000;
	static LPARAM lShift = 0x80000000;

	*trapped = false;
	if (!g_bInitialized || g_bDisableImeCompletely)
	{
		return 0;
	}

	switch (uMsg)
	{
	case WM_INPUTLANGCHANGE:
	{
		const UINT uLang = GETPRIMLANG();
		CheckToggleState();
		if (uLang != GETPRIMLANG())
		{
			// Korean IME always uses level 3 support.
			// Other languages use the level that is specified by ImeUi_SetSupportLevel()
			SetSupportLevel((GETPRIMLANG() == LANG_KOREAN) ? 3 : g_dwIMELevelSaved);
		}
		SetImeApi();
		if (_ShowReadingWindow)
		{
			HIMC himc = ImmGetContext(g_hwndCurr);
			if (himc)
			{
				_ShowReadingWindow(himc, false);
				ImmReleaseContext(g_hwndCurr, himc);
			}
		}
		break;
	}

	case WM_IME_SETCONTEXT:
		// The IME windows are kept from showing by clearing lParam before it
		// goes on to DefWindowProc. This version of the library gets lParam
		// by value, so there is nothing it can do here.
		break;

	case WM_IME_STARTCOMPOSITION:
		InitCompStringData();
		*trapped = true;
		break;

	case WM_IME_COMPOSITION:
		*trapped = true;
		OnImeComposition(hWnd, lParam);
		break;

	case WM_IME_ENDCOMPOSITION:
		CancelCompString(g_hwndCurr);
		InitCompStringData();
		break;

	case WM_IME_NOTIFY:
		switch (wParam)
		{
		case IMN_SETCONVERSIONMODE:
		case IMN_SETOPENSTATUS:
			CheckToggleState();
			break;

		case IMN_OPENCANDIDATE:
		case IMN_CHANGECANDIDATE:
			*trapped = true;
			OnImeCandidateList(hWnd);
			break;

		case IMN_CLOSECANDIDATE:
			g_bCandList = false;
			if (!g_bReadingWindow)	// fix for Ent Gen #120.
			{
				g_dwCount = 0;
				memset(&g_szCandidate, 0, sizeof(g_szCandidate));
			}
			*trapped = true;
			break;

		case IMN_PRIVATE:
			if (!g_bCandList)
			{
				GetReadingString(hWnd);
			}

			// Trap some messages to hide reading window
			switch (GetImeId())
			{
			case IMEID_CHT_VER42:
			case IMEID_CHT_VER43:
			case IMEID_CHT_VER44:
			case IMEID_CHS_VER41:
			case IMEID_CHS_VER42:
				if (lParam == 1 || lParam == 2)
				{
					*trapped = true;
				}
				break;

			case IMEID_CHT_VER50:
			case IMEID_CHT_VER51:
			case IMEID_CHT_VER52:
			case IMEID_CHT_VER60:
			case IMEID_CHS_VER53:
				if (lParam == 16 || lParam == 17 || lParam == 26 || lParam == 27 || lParam == 28)
				{
					*trapped = true;
				}
				break;
			}
			break;

		default:
			*trapped = true;
			break;
		}
		break;

	// fix for #15386 - When Text Service Framework is installed in Win2K, Alt+Shift and Ctrl+Shift combination (to switch
	// input locale / keyboard layout) doesn't send WM_KEYUP message for the key that is released first. We need to check
	// if these keys are actually up whenever we receive key up message for other keys.
	case WM_KEYUP:
	case WM_SYSKEYUP:
		if (!(lAlt & 0x80000000) && wParam != VK_MENU && (GetAsyncKeyState(VK_MENU) & 0x8000) == 0)
		{
			PostMessageA(GetFocus(), WM_KEYUP, (WPARAM)VK_MENU, (lAlt & 0x01ff0000) | 0xC0000001);
		}
		else if (!(lCtrl & 0x80000000) && wParam != VK_CONTROL && (GetAsyncKeyState(VK_CONTROL) & 0x8000) == 0)
		{
			PostMessageA(GetFocus(), WM_KEYUP, (WPARAM)VK_CONTROL, (lCtrl & 0x01ff0000) | 0xC0000001);
		}
		else if (!(lShift & 0x80000000) && wParam != VK_SHIFT && (GetAsyncKeyState(VK_SHIFT) & 0x8000) == 0)
		{
			PostMessageA(GetFocus(), WM_KEYUP, (WPARAM)VK_SHIFT, (lShift & 0x01ff0000) | 0xC0000001);
		}
		// fall through WM_KEYDOWN / WM_SYSKEYDOWN
	case WM_KEYDOWN:
	case WM_SYSKEYDOWN:
		switch (wParam)
		{
		case VK_MENU:
			lAlt = lParam;
			break;

		case VK_CONTROL:
			lCtrl = lParam;
			break;

		case VK_SHIFT:
			lShift = lParam;
			break;
		}
		break;
	}

	return 0;
}

// The key presses the IMEs take for themselves.
static const struct
{
	bool m_bCtrl;
	bool m_bShift;
	UINT m_uVk;
}
aHotKeys[] =
{
	{ false,	false,	VK_APPS },
	{ true,		false,	'8' },
	{ true,		false,	'Y' },
	{ true,		false,	VK_DELETE },
	{ true,		false,	VK_F7 },
	{ true,		false,	VK_F9 },
	{ true,		false,	VK_F10 },
	{ true,		false,	VK_F11 },
	{ true,		false,	VK_F12 },
	{ false,	false,	VK_F2 },
	{ false,	false,	VK_F3 },
	{ false,	false,	VK_F4 },
	{ false,	false,	VK_F5 },
	{ false,	false,	VK_F10 },
	{ false,	true,	VK_F6 },
	{ false,	true,	VK_F7 },
	{ false,	true,	VK_F8 },
	{ true,		true,	VK_F10 },
	{ true,		false,	VK_SPACE },
	{ true,		false,	VK_BACK },
};

/*
 * Ignores specific keys when IME is on. Returns true if the message is a hot
 * key to ignore.
 * - Caller doesn't have to check whether IME is on.
 * - This function must be called before TranslateMessage() is called.
 */
bool ImeUi_IgnoreHotKey(const MSG* pmsg)
{
	if (!g_bInitialized || !pmsg)
	{
		return false;
	}

	if (pmsg->wParam == VK_PROCESSKEY && (pmsg->message == WM_KEYDOWN || pmsg->message == WM_SYSKEYDOWN))
	{
		const UINT uVkReal = ImmGetVirtualKey(pmsg->hwnd);
		const bool bCtrl = (GetKeyState(VK_CONTROL) & 0x8000) != 0;
		const bool bShift = (GetKeyState(VK_SHIFT) & 0x8000) != 0;

		for (int i = 0; i < (int)COUNTOF(aHotKeys); i++)
		{
			if (aHotKeys[i].m_bCtrl == bCtrl &&
				aHotKeys[i].m_bShift == bShift &&
				aHotKeys[i].m_uVk == uVkReal)
			{
				return true;
			}
		}
	}

	return false;
}

//--------------------------------------------------------------------------//
// Settings
//--------------------------------------------------------------------------//

void ImeUi_SetWindow(HWND hwnd)
{
	g_hwndCurr = hwnd;
}

void ImeUi_SetCaretPosition(UINT x, UINT y)
{
	if (!g_bInitialized)
	{
		return;
	}

	g_CaretInfo.caretX = x;
	g_CaretInfo.caretY = y;
}

void ImeUi_SetCompStringAppearance(CImeUiFont_Base* pFont, DWORD color, const RECT* prc)
{
	if (!g_bInitialized)
	{
		return;
	}

	g_CaretInfo.pFont = pFont;
	g_CaretInfo.margins = *prc;
	g_CaretInfo.colorCand = (gSkinIME.candColorText == 0) ? color : gSkinIME.candColorText;
	g_CaretInfo.colorComp = (gSkinIME.compColorText == 0) ? color : gSkinIME.compColorText;
}

void ImeUi_SetInsertMode(bool bInsert)
{
	if (!g_bInitialized)
	{
		return;
	}

	g_bInsertMode = bInsert;
}

bool ImeUi_GetCaretStatus()
{
	return !g_bInitialized || !g_szCompositionString[0];
}

void ImeUi_SetScreenDimension(UINT width, UINT height)
{
	if (!g_bInitialized)
	{
		return;
	}

	g_screenWidth = width;
	g_screenHeight = height;
}

DWORD ImeUi_GetState()
{
	if (!g_bInitialized)
	{
		return IMEUI_STATE_OFF;
	}

	CheckToggleState();
	return g_dwState;
}

void ImeUi_EnableIme(bool bEnable)
{
	if (!g_bInitialized || !g_hwndCurr)
	{
		return;
	}
	if (g_bDisableImeCompletely)
	{
		bEnable = false;
	}

	if (g_hwndCurr == g_hwndMain)
	{
		ImmAssociateContext(g_hwndCurr, bEnable ? g_himcOrg : nullptr);
	}
	g_bImeEnabled = bEnable;
	if (bEnable)
	{
		CheckToggleState();
	}
}

void ImeUi_FinalizeString(bool bSend)
{
	static bool bProcessing = false;	// to avoid infinite recursion

	if (!g_bInitialized)
	{
		return;
	}

	HIMC himc = ImmGetContext(g_hwndCurr);
	if (!himc)
	{
		return;
	}

	if (!bProcessing)
	{
		bProcessing = true;

		if (g_dwIMELevel == 2 && bSend)
		{
			// Send composition string to app.
			SendCompString();
		}

		InitCompStringData();
		// clear composition string in IME
		ImmNotifyIME(himc, NI_COMPOSITIONSTR, CPS_CANCEL, 0);
		// the following line is necessary as Korean IME doesn't close cand list when comp string is cancelled.
		ImmNotifyIME(himc, NI_CLOSECANDIDATE, 0, 0);

		bProcessing = false;
	}

	ImmReleaseContext(g_hwndCurr, himc);
}

static void SetSupportLevel(DWORD dwImeLevel)
{
	if (dwImeLevel < 2 || 3 < dwImeLevel)
	{
		return;
	}
	if (GETPRIMLANG() == LANG_KOREAN)
	{
		dwImeLevel = 3;
	}

	g_dwIMELevel = dwImeLevel;
	// cancel current composition string.
	ImeUi_FinalizeString(true);
	SetCompStringColor();
}

// change color setting according to current IME level.
static void SetCompStringColor()
{
	const DWORD dwTranslucency = (g_dwIMELevel == 2) ? 0xff000000 : ((DWORD)gSkinIME.compTranslucence << 24);

	gSkinCompStr.colorInput = dwTranslucency | gSkinIME.compColorInput;
	gSkinCompStr.colorTargetConv = dwTranslucency | gSkinIME.compColorTargetConv;
	gSkinCompStr.colorConverted = dwTranslucency | gSkinIME.compColorConverted;
	gSkinCompStr.colorTargetNotConv = dwTranslucency | gSkinIME.compColorTargetNotConv;
	gSkinCompStr.colorInputErr = dwTranslucency | gSkinIME.compColorInputErr;
}

void ImeUi_SetSupportLevel(DWORD dwImeLevel)
{
	if (!g_bInitialized)
	{
		return;
	}

	g_dwIMELevelSaved = dwImeLevel;
	SetSupportLevel(dwImeLevel);
}

void ImeUi_SetAppearance(const IMEUI_APPEARANCE* pia)
{
	if (!g_bInitialized || !pia)
	{
		return;
	}

	gSkinIME = *pia;
	gSkinIME.symbolColor &= 0xffffff;				// mask translucency
	gSkinIME.symbolColorOff &= 0xffffff;
	gSkinIME.symbolColorText &= 0xffffff;
	gSkinIME.compColorInput &= 0xffffff;
	gSkinIME.compColorTargetConv &= 0xffffff;
	gSkinIME.compColorConverted &= 0xffffff;
	gSkinIME.compColorTargetNotConv &= 0xffffff;
	gSkinIME.compColorInputErr &= 0xffffff;
	SetCompStringColor();
}

/*
 * Hides or restores the floating language bar of the Text Services Framework
 * and the status window of the IME. Only acts when the application becomes
 * active or was active before.
 */
void ImeUi_ToggleLanguageBar(BOOL bRestore)
{
	static BOOL prevRestore = TRUE;

	const bool bCheck = (prevRestore == TRUE || bRestore == TRUE);
	prevRestore = bRestore;
	if (!bCheck)
	{
		return;
	}

	// The shipped code asks for Windows XP with a service pack, or anything
	// later, by comparing version numbers.
	static int iShowStatusWindow = -1;
	if (iShowStatusWindow == -1)
	{
		iShowStatusWindow = IsWindowsXPSP1OrGreater() ? 1 : 0;
	}

	HWND hwndImeDef = ImmGetDefaultIMEWnd(g_hwndCurr);
	if (hwndImeDef && bRestore && iShowStatusWindow)
	{
		SendMessageA(hwndImeDef, WM_IME_CONTROL, IMC_OPENSTATUSWINDOW, 0);
	}

	if (SUCCEEDED(CoInitialize(nullptr)))
	{
		ITfLangBarMgr* plbm = nullptr;
		if (SUCCEEDED(CoCreateInstance(CLSID_TF_LangBarMgr, nullptr, CLSCTX_INPROC_SERVER, IID_ITfLangBarMgr, (void**)&plbm)) && plbm)
		{
			if (bRestore)
			{
				if (g_dwPrevFloat)
				{
					plbm->ShowFloating(g_dwPrevFloat);
				}
			}
			else
			{
				DWORD dwCur;
				if (SUCCEEDED(plbm->GetShowFloatingStatus(&dwCur)))
				{
					g_dwPrevFloat = dwCur;
				}
				if (!(g_dwPrevFloat & TF_SFT_DESKBAND))
				{
					plbm->ShowFloating(TF_SFT_HIDDEN);
				}
			}
			plbm->Release();
		}
		CoUninitialize();
	}

	if (hwndImeDef && !bRestore)
	{
		SendMessageA(hwndImeDef, WM_IME_CONTROL, IMC_CLOSESTATUSWINDOW, 0);
	}
}

//--------------------------------------------------------------------------//
// Initialization
//--------------------------------------------------------------------------//

bool ImeUi_Initialize(HWND hwnd, bool bDisable)
{
	static bool bHimcOrgSaved = false;

	g_hwndMain = hwnd;

	HMODULE hImm = LoadLibraryA("imm32.dll");
	if (!hImm)
	{
		g_bDisableImeCompletely = true;
		return false;
	}

	_ImmLockIMC = (LPINPUTCONTEXT2 (WINAPI*)(HIMC))GetProcAddress(hImm, "ImmLockIMC");
	_ImmUnlockIMC = (BOOL (WINAPI*)(HIMC))GetProcAddress(hImm, "ImmUnlockIMC");
	_ImmLockIMCC = (LPVOID (WINAPI*)(HIMCC))GetProcAddress(hImm, "ImmLockIMCC");
	_ImmUnlockIMCC = (BOOL (WINAPI*)(HIMCC))GetProcAddress(hImm, "ImmUnlockIMCC");

	BOOL (WINAPI* _ImmDisableTextFrameService)(DWORD) = (BOOL (WINAPI*)(DWORD))GetProcAddress(hImm, "ImmDisableTextFrameService");
	if (_ImmDisableTextFrameService)
	{
		_ImmDisableTextFrameService((DWORD)-1);
	}

	// turn init flag on so that subsequent calls to ImeUi functions work.
	g_bInitialized = true;

	if (!bHimcOrgSaved)
	{
		bHimcOrgSaved = true;
		ImeUi_SetWindow(g_hwndMain);
		g_himcOrg = ImmGetContext(g_hwndMain);
		ImmReleaseContext(g_hwndMain, g_himcOrg);
	}

	if (!g_himcOrg)
	{
		bDisable = true;
	}

	// the following pointers to function has to be initialized before this function is called.
	if (bDisable ||
		!ImeUiCallback_DrawRect ||
		!ImeUiCallback_Malloc ||
		!ImeUiCallback_Free ||
		!ImeUiCallback_DrawFans)
	{
		g_bDisableImeCompletely = true;
		ImeUi_EnableIme(false);
		g_bInitialized = bDisable;
		return false;
	}

	g_uCaretBlinkTime = GetCaretBlinkTime();

	g_CaretInfo.caretX = 0;
	g_CaretInfo.caretY = 0;
	g_CaretInfo.pFont = nullptr;
	g_CaretInfo.colorComp = 0;
	g_CaretInfo.colorCand = 0;
	g_CaretInfo.margins.left = 0;
	g_CaretInfo.margins.right = 640;
	g_CaretInfo.margins.top = 0;
	g_CaretInfo.margins.bottom = 480;

	CheckInputLocale();
	ImeUi_SetSupportLevel(3);
	CheckToggleState();
	ImeUi_EnableIme(false);
	SetImeApi();

	return g_bInitialized && !g_bDisableImeCompletely;
}

// Looks up the two functions newer Chinese IMEs export for their reading
// string.
static void SetImeApi()
{
	_GetReadingString = nullptr;
	_ShowReadingWindow = nullptr;

	char szImeFile[MAX_PATH + 1];
	if (ImmGetIMEFileNameA(g_hklCurrent, szImeFile, sizeof(szImeFile) - 1) <= 0)
	{
		return;
	}

	HMODULE hIme = LoadLibraryA(szImeFile);
	if (!hIme)
	{
		return;
	}

	_GetReadingString = (UINT (WINAPI*)(HIMC, UINT, LPWSTR, PINT, BOOL*, PUINT))GetProcAddress(hIme, "GetReadingString");
	_ShowReadingWindow = (BOOL (WINAPI*)(HIMC, BOOL))GetProcAddress(hIme, "ShowReadingWindow");
}

// Follows the keyboard layout: the indicator character, the direction of the
// candidate list and the code page.
static void CheckInputLocale()
{
	static HKL hklPrev = 0;

	g_hklCurrent = GetKeyboardLayout(0);
	if (hklPrev == g_hklCurrent)
	{
		return;
	}
	hklPrev = g_hklCurrent;

	switch (GETPRIMLANG())
	{
	case LANG_CHINESE:
		g_bVerticalCand = true;
		switch (GETSUBLANG())
		{
		case SUBLANG_CHINESE_SIMPLIFIED:
			g_pszIndicatior = g_aszIndicator[INDICATOR_CHS];
			g_bVerticalCand = GetImeId() == 0;
			break;

		case SUBLANG_CHINESE_TRADITIONAL:
			g_pszIndicatior = g_aszIndicator[INDICATOR_CHT];
			break;

		default:	// unsupported sub-language
			g_pszIndicatior = g_aszIndicator[INDICATOR_NON_IME];
			break;
		}
		break;

	case LANG_KOREAN:
		g_pszIndicatior = g_aszIndicator[INDICATOR_KOREAN];
		g_bVerticalCand = false;
		break;

	case LANG_JAPANESE:
		g_pszIndicatior = g_aszIndicator[INDICATOR_JAPANESE];
		g_bVerticalCand = true;
		break;

	default:
		g_pszIndicatior = g_aszIndicator[INDICATOR_NON_IME];
		break;
	}

	g_uCodePage = 0;
	GetLocaleInfoW(MAKELCID(GETLANG(), SORT_DEFAULT), LOCALE_IDEFAULTANSICODEPAGE | LOCALE_RETURN_NUMBER,
		(LPWSTR)&g_uCodePage, sizeof(g_uCodePage) / sizeof(WCHAR));

	for (int i = 0; i < 256; i++)
	{
		LeadByteTable[i] = (BYTE)IsDBCSLeadByteEx(g_uCodePage, (BYTE)i);
	}
}

static void CheckToggleState()
{
	CheckInputLocale();

	g_bIme = ImmIsIME(g_hklCurrent) != 0;
	g_bChineseIME = (GETPRIMLANG() == LANG_CHINESE) && g_bIme;

	HIMC himc = ImmGetContext(g_hwndCurr);
	if (!himc)
	{
		g_dwState = IMEUI_STATE_OFF;
		return;
	}

	if (g_bChineseIME)
	{
		DWORD dwConvMode, dwSentMode;
		ImmGetConversionStatus(himc, &dwConvMode, &dwSentMode);
		g_dwState = (dwConvMode & IME_CMODE_NATIVE) ? IMEUI_STATE_ON : IMEUI_STATE_ENGLISH;
	}
	else
	{
		g_dwState = (g_bIme && ImmGetOpenStatus(himc) != 0) ? IMEUI_STATE_ON : IMEUI_STATE_OFF;
	}

	ImmReleaseContext(g_hwndCurr, himc);
}

//--------------------------------------------------------------------------//
// The IME
//--------------------------------------------------------------------------//

// The candidate list comes in a buffer from ImeUiCallback_Malloc that the
// caller frees.
static DWORD GetCandidateList(HIMC himc, DWORD dwIndex, LPCANDIDATELIST* ppCandList)
{
	DWORD dwBufLen = ImmGetCandidateListW(himc, dwIndex, nullptr, 0);
	if (dwBufLen)
	{
		*ppCandList = (LPCANDIDATELIST)ImeUiCallback_Malloc(dwBufLen);
		dwBufLen = ImmGetCandidateListW(himc, dwIndex, *ppCandList, dwBufLen);
	}
	return dwBufLen;
}

/*
 * Identifies the Chinese IME of the current keyboard layout.
 *
 * Returns 0 for
 *   - a non Chinese IME input locale
 *   - an older Chinese IME
 *   - any error
 * Otherwise, with uIndex 0 (the default)
 *   bit 31-24: major version
 *   bit 23-16: minor version
 *   bit 15-0:  language id
 * and with uIndex 1 the low part of the file version.
 *
 * Use the IMEID_VER and IMEID_LANG macros to extract version and language.
 */
static DWORD GetImeId(UINT uIndex)
{
	static HKL hklPrev = 0;
	static DWORD dwRet[2] = { 0, 0 };

	if (uIndex >= COUNTOF(dwRet))
	{
		return 0;
	}

	const HKL kl = g_hklCurrent;
	if (hklPrev == kl)
	{
		return dwRet[uIndex];
	}
	hklPrev = kl;

	dwRet[0] = dwRet[1] = 0;

	const DWORD layout = HklBits(kl);
	if (layout != _CHT_HKL_NEW_PHONETIC && layout != _CHT_HKL_NEW_CHANG_JIE && layout != _CHS_HKL)
	{
		return 0;
	}

	char szTmp[1024];
	if (ImmGetIMEFileNameA(kl, szTmp, sizeof(szTmp) - 1) <= 0)
	{
		return 0;
	}

	if (!_GetReadingString)	// IME that doesn't implement private API
	{
		if (CompareStringA(LCID_INVARIANT, NORM_IGNORECASE, szTmp, -1, _CHT_IMEFILENAME, -1) != CSTR_EQUAL &&
			CompareStringA(LCID_INVARIANT, NORM_IGNORECASE, szTmp, -1, _CHT_IMEFILENAME2, -1) != CSTR_EQUAL &&
			CompareStringA(LCID_INVARIANT, NORM_IGNORECASE, szTmp, -1, _CHT_IMEFILENAME3, -1) != CSTR_EQUAL &&
			CompareStringA(LCID_INVARIANT, NORM_IGNORECASE, szTmp, -1, _CHS_IMEFILENAME, -1) != CSTR_EQUAL &&
			CompareStringA(LCID_INVARIANT, NORM_IGNORECASE, szTmp, -1, _CHS_IMEFILENAME2, -1) != CSTR_EQUAL)
		{
			return 0;
		}
	}

	DWORD dwVerHandle;
	const DWORD dwVerSize = GetFileVersionInfoSizeA(szTmp, &dwVerHandle);
	if (!dwVerSize)
	{
		return 0;
	}

	LPVOID lpVerBuffer = ImeUiCallback_Malloc(dwVerSize);
	if (lpVerBuffer)
	{
		LPVOID lpVerData;
		UINT cbVerData;
		if (GetFileVersionInfoA(szTmp, dwVerHandle, dwVerSize, lpVerBuffer) &&
			VerQueryValueA(lpVerBuffer, "\\", &lpVerData, &cbVerData))
		{
			const VS_FIXEDFILEINFO* pVerFixedInfo = (const VS_FIXEDFILEINFO*)lpVerData;
			const DWORD dwLang = HklBits(kl) & 0xffff;

			DWORD dwVer = pVerFixedInfo->dwFileVersionMS;
			dwVer = (dwVer & 0x00ff0000) << 8 | (dwVer & 0x000000ff) << 16;

			if (_GetReadingString ||
				(dwLang == LANG_CHT && (
					dwVer == MAKEIMEVERSION(4, 2) ||
					dwVer == MAKEIMEVERSION(4, 3) ||
					dwVer == MAKEIMEVERSION(4, 4) ||
					dwVer == MAKEIMEVERSION(5, 0) ||
					dwVer == MAKEIMEVERSION(5, 1) ||
					dwVer == MAKEIMEVERSION(5, 2) ||
					dwVer == MAKEIMEVERSION(6, 0))) ||
				(dwLang == LANG_CHS && (
					dwVer == MAKEIMEVERSION(4, 1) ||
					dwVer == MAKEIMEVERSION(4, 2) ||
					dwVer == MAKEIMEVERSION(5, 3))))
			{
				dwRet[0] = dwVer | dwLang;
				dwRet[1] = pVerFixedInfo->dwFileVersionLS;
			}
		}

		ImeUiCallback_Free(lpVerBuffer);
	}

	// As shipped: once the IME is known, its id is returned whatever uIndex.
	return dwRet[0] ? dwRet[0] : dwRet[uIndex];
}

/*
 * Fetches the reading string (the keys typed for the character being built)
 * into the candidate strings, one character each, for the reading window.
 * Newer IMEs export a function for it; for the older ones it is dug out of
 * their private data.
 */
static void GetReadingString(HWND hWnd)
{
	const DWORD dwId = GetImeId();
	if (!dwId)
	{
		return;
	}

	HIMC himc = ImmGetContext(hWnd);
	if (!himc)
	{
		return;
	}

	DWORD dwlen = 0;
	DWORD dwerr = 0;
	const WCHAR* wstr = nullptr;
	bool unicode = false;
	LPINPUTCONTEXT2 lpIMC = nullptr;
	std::vector<WCHAR> reading;

	if (_GetReadingString)
	{
		BOOL bVertical;
		UINT uMaxUiLen;
		dwlen = _GetReadingString(himc, 0, nullptr, (PINT)&dwerr, &bVertical, &uMaxUiLen);
		if (dwlen)
		{
			reading.resize(dwlen);
			wstr = reading.data();
			dwlen = _GetReadingString(himc, dwlen, reading.data(), (PINT)&dwerr, &bVertical, &uMaxUiLen);
		}

		g_bHorizontalReading = bVertical == 0;
		unicode = true;
	}
	else	// IMEs that doesn't implement Reading String API
	{
		lpIMC = _ImmLockIMC(himc);

		// *** hacking code from Michael Yang ***

		LPBYTE p = nullptr;

		switch (dwId)
		{
		case IMEID_CHT_VER42:	// New(Phonetic/ChanJie)IME98  : 4.2.x.x // Win98
		case IMEID_CHT_VER43:	// New(Phonetic/ChanJie)IME98a : 4.3.x.x // WinMe, Win2k
		case IMEID_CHT_VER44:	// New ChanJie IME98b          : 4.4.x.x // WinXP
			p = *(LPBYTE*)((LPBYTE)_ImmLockIMCC(lpIMC->hPrivate) + 24);
			if (!p)
			{
				break;
			}
			dwlen = *(DWORD*)(p + 7 * 4 + 32 * 4);
			dwerr = *(DWORD*)(p + 8 * 4 + 32 * 4);
			wstr = (WCHAR*)(p + 56);
			unicode = true;
			break;

		case IMEID_CHT_VER50:	// 5.0.x.x // WinME
			p = *(LPBYTE*)((LPBYTE)_ImmLockIMCC(lpIMC->hPrivate) + 3 * 4);	// PCKeyCtrlManager
			if (!p)
			{
				break;
			}
			p = *(LPBYTE*)(p + 1 * 4 + 5 * 4 + 4 * 2);	// = PCReading = &STypingInfo
			if (!p)
			{
				break;
			}
			dwlen = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16);
			dwerr = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16 + 1 * 4);
			wstr = (WCHAR*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4);
			unicode = false;
			break;

		case IMEID_CHT_VER51:	// 5.1.x.x // IME2002(w/OfficeXP)
		case IMEID_CHT_VER52:	// 5.2.x.x // (w/whistler)
		case IMEID_CHS_VER53:	// 5.3.x.x // SCIME2k or MSPY3 (w/OfficeXP and Whistler)
			p = *(LPBYTE*)((LPBYTE)_ImmLockIMCC(lpIMC->hPrivate) + 4);	// PCKeyCtrlManager
			if (!p)
			{
				break;
			}
			p = *(LPBYTE*)(p + 1 * 4 + 5 * 4);	// = PCReading = &STypingInfo
			if (!p)
			{
				break;
			}
			dwlen = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16 * 2);
			dwerr = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16 * 2 + 1 * 4);
			wstr = (WCHAR*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4);
			unicode = true;
			break;

		// the code tested only with Win 98 SE (MSPY 1.5/ ver 4.1.0.21)
		case IMEID_CHS_VER41:
		{
			const int offset = (GetImeId(1) >= 0x00000002) ? 8 : 7;

			p = *(LPBYTE*)((LPBYTE)_ImmLockIMCC(lpIMC->hPrivate) + offset * 4);
			if (!p)
			{
				break;
			}
			dwlen = *(DWORD*)(p + 7 * 4 + 16 * 2 * 4);
			dwerr = *(DWORD*)(p + 8 * 4 + 16 * 2 * 4);
			dwerr = __min(dwerr, dwlen);
			wstr = (WCHAR*)(p + 6 * 4 + 16 * 2 * 1);
			unicode = true;
			break;
		}

		case IMEID_CHS_VER42:	// 4.2.x.x // SCIME98 or MSPY2 (w/Office2k, Win2k, WinME, etc)
			p = *(LPBYTE*)((LPBYTE)_ImmLockIMCC(lpIMC->hPrivate) + 1 * 4 + 1 * 4 + 6 * 4);	// = PCReading = &STypintInfo
			if (!p)
			{
				break;
			}
			dwlen = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16 * sizeof(WCHAR));
			dwerr = *(DWORD*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4 + 16 * sizeof(WCHAR) + 1 * 4);
			wstr = (WCHAR*)(p + 1 * 4 + (16 * 2 + 2 * 4) + 5 * 4);
			unicode = true;
			break;
		}

		g_szCandidate[0][0] = 0;
		g_szCandidate[1][0] = 0;
		g_szCandidate[2][0] = 0;
		g_szCandidate[3][0] = 0;
	}

	g_dwCount = dwlen;
	g_dwSelection = (DWORD)-1;	// do not select any char
	if (unicode)
	{
		DWORD i;
		for (i = 0; i < dwlen; i++)	// dwlen > 0, if known IME : yutakah
		{
			if (dwerr <= i && g_dwSelection == (DWORD)-1)
			{
				// select error char
				g_dwSelection = i;
			}
			g_szCandidate[i][0] = wstr[i];
			g_szCandidate[i][1] = 0;
		}
		g_szCandidate[i][0] = 0;
	}
	else
	{
		const char* p = (const char*)wstr;
		DWORD i, j;
		for (i = 0, j = 0; i < dwlen; i++, j++)	// dwlen > 0, if known IME : yutakah
		{
			if (dwerr <= i && g_dwSelection == (DWORD)-1)
			{
				g_dwSelection = j;
			}
			MultiByteToWideChar(g_uCodePage, 0, p + i, 1 + (_IsLeadByte(p[i]) ? 1 : 0), g_szCandidate[j], 1);
			if (_IsLeadByte(p[i]))
			{
				i++;
			}
		}
		g_szCandidate[j][0] = 0;
		g_dwCount = j;
	}

	if (!_GetReadingString)
	{
		_ImmUnlockIMCC(lpIMC->hPrivate);
		_ImmUnlockIMC(himc);
		GetReadingWindowOrientation(dwId);
	}
	ImmReleaseContext(hWnd, himc);

	g_bReadingWindow = true;
	if (g_bHorizontalReading)
	{
		ComposeReadingString();
	}
	g_uCandPageSize = MAX_CANDLIST;
}

// The Traditional Chinese IMEs keep the keyboard mapping that decides which
// way their reading window runs in the registry.
static void GetReadingWindowOrientation(DWORD dwId)
{
	const DWORD layout = HklBits(g_hklCurrent);
	g_bHorizontalReading = (layout == _CHS_HKL) || (layout == _CHT_HKL_NEW_CHANG_JIE) || (dwId == 0);
	if (g_bHorizontalReading || IMEID_LANG(dwId) != LANG_CHT)
	{
		return;
	}

	const DWORD dwVer = IMEID_VER(dwId);

	char szRegPath[MAX_PATH];
	lstrcpyA(szRegPath, "software\\microsoft\\windows\\currentversion\\");
	lstrcatA(szRegPath, (dwVer >= MAKEIMEVERSION(5, 1)) ? "MSTCIPH" : "TINTLGNT");

	HKEY hkey;
	if (RegOpenKeyExA(HKEY_CURRENT_USER, szRegPath, 0, KEY_READ, &hkey) != ERROR_SUCCESS)
	{
		return;
	}

	DWORD dwSize = sizeof(DWORD);
	DWORD dwMapping;
	DWORD dwType;
	if (RegQueryValueExA(hkey, "keyboard mapping", nullptr, &dwType, (PBYTE)&dwMapping, &dwSize) == ERROR_SUCCESS)
	{
		const BYTE bMapping = (BYTE)dwMapping;

		if ((dwVer <= MAKEIMEVERSION(5, 0) && (bMapping == 0x22 || bMapping == 0x23)) ||
			((dwVer == MAKEIMEVERSION(5, 1) || dwVer == MAKEIMEVERSION(5, 2)) && bMapping >= 0x22 && bMapping <= 0x24))
		{
			g_bHorizontalReading = true;
		}
	}

	RegCloseKey(hkey);
}
