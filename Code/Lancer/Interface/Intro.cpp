#include <Core/Immortal.h>
#include <math.h>
#include <process.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>
#include <wctype.h>

#include <algorithm>
#include <string>
#include <vector>

#include <windows.h>
#include <shlwapi.h>

#include <Common/Archetype.h>
#include <Common/CHARACTER_ID.h>
#include <Common/Common.h>
#include <Common/CPlayerAccount.h>
#include <Common/ErrorHandler.h>
#include <Common/ImageNode.h>
#include <Common/INI_Reader.h>
#include <Common/JustifyNode.h>
#include <Common/NewChar.h>
#include <Common/ParagraphNode.h>
#include <Common/RDLRefNode.h>
#include <Common/RenderDisplayList.h>
#include <Common/StyleNode.h>
#include <Common/TextNode.h>
#include <Common/TRANode.h>
#include <Common/TString.h>
#include <Common/Universe.h>
#include <Core/Utf16.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <DALib/GunWrapper.h>
#include <ReadFile/FileSys.h>
#include <RP9/RenderPipeline.h>
#include <Server/FLNetTypes.h>
#include <ximage/IBigImage.h>

#include "Config.h"
#include "ListServer.h"
#include "LoginMgr.h"
#include "Main.h"
#include "PixelFormat.h"
#include "cmn/FadeToBlack.h"
#include "cmn/Font.h"
#include "cmn/Letterbox.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "cmn/ResourceString.h"
#include "cmn/Sound.h"
#include "cmn/Timing.h"
#include "cmn/WString.h"
#include "gf/Environment.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "gf/ScriptSequence.h"
#include "Interface/Colors.h"
#include "Interface/Image.h"
#include "Interface/InterfaceSound.h"
#include "Interface/Intro.h"
#include "Interface/KeyMap.h"
#include "Interface/LoadingScreen.h"
#include "Interface/PagePilotSelect.h"
#include "Interface/RegKeyStack.h"
#include "Interface/RichTextEditWin.h"
#include "Interface/RichTextWin.h"
#include "Interface/ServerFilter.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/TextMsgButton.h"
#include "Interface/UIFastTable.h"
#include "Interface/UIPage.h"
#include "Interface/UIScroll.h"
#include "Interface/UIWin.h"
#include "Interface/Win3D.h"
#include "Interface/WinListBox.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Exit.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/NN_LoadSave.h"
#include "nn/NN_Preferences.h"
#include "nn/Player.h"
#include "supt/BaseCamera.h"
#include "supt/Support.h"
#include "supt/SupportObject.h"

/*
 * Interface/Intro.cpp
 *
 * The front end: the intro screens' images (the [Images] section of the
 * intro's ini file; a .tga or .bmp shown through ximage.dll's BigImage), the
 * main menu and its pages - the multiplayer character and server lists, the
 * single player character list, the account page, the options - and the
 * intro's environment (IntroFocus), whose states lead from the menu into a
 * game and back.
 *
 * The menus are static objects of their own (made on first use, so that they
 * are made after - and destroyed before - the window system's own statics).
 */

// The [Images] section of the intro's ini file, and the screen shown first.
static TString<64> tgaPath;
static TString<64> screenType;
static TString<64> screenExit;
static TString<64> screenReset;
static TString<64> screen1;
static TString<64> screen2;
static TString<64> screen3;
static TString<64> screen4;
static TString<64> screenLogo;
static bool drawScripts = true;			// [Images] bDrawScripts

// Which of the three intro scenes plays: 0 - 2.
static int introScene;

// The page the intro is entered with (Intro_SetReturnMode, IntroReturnMode).
static int returnMode;
// The multiplayer server list is open.
static bool serverSelectOpen;

bool Intro_IsReturnPending()
{
	return returnMode != INTRO_RETURN_NONE;
}

void Intro_SetReturnMode(int mode)
{
	returnMode = mode;
}

bool Intro_InServerSelect()
{
	return serverSelectOpen;
}

// The [Images] section of the intro's ini file; one of the three intro scenes
// picked.
static void Intro_ReadIni(const char* file)
{
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
		return;

	while (ini.read_header())
	{
		if (!ini.is_header("Images"))
			continue;

		while (ini.read_value())
		{
			if (ini.is_value("TgaPath"))
				tgaPath = ini.get_value_ptr();
			else if (ini.is_value("ScreenType"))
				screenType = ini.get_value_ptr();
			else if (ini.is_value("ScreenExit"))
				screenExit = ini.get_value_ptr();
			else if (ini.is_value("ScreenReset"))
				screenReset = ini.get_value_ptr();
			else if (ini.is_value("Screen1"))
				screen1 = ini.get_value_ptr();
			else if (ini.is_value("Screen2"))
				screen2 = ini.get_value_ptr();
			else if (ini.is_value("Screen3"))
				screen3 = ini.get_value_ptr();
			else if (ini.is_value("Screen4"))
				screen4 = ini.get_value_ptr();
			else if (ini.is_value("bDrawScripts"))
				drawScripts = ini.get_bool(0);
			else
				ini.log_link("unknown ini parameter");
		}
	}
	screenLogo = "FRONT_freelancerlogo.tga";
	introScene = rand() * 3 / 32768;
}

void Intro_ClearScreen(const RGBA& color)
{
	glClearColor(color.r / 255.0f, color.g / 255.0f, color.b / 255.0f, color.a / 255.0f);
	glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
}

// ---- Image ---------------------------------------------------------------------

Image::~Image()
{
	release();
}

void Image::release()
{
	image.free();
}

// The bits set in a colour mask.
static int CountBits(DWORD mask)
{
	int count = 0;
	for (int i = 0; i < 32; i++)
	{
		if (mask & 1)
			count++;
		mask >>= 1;
	}
	return count;
}

// A .bmp file of the images' folder (16, 24 or 32 bits a pixel).
bool Image::load_bmp(const char* file)
{
	if (image)
		return true;

	std::string path(clientConfig.data_path);
	if (!path.empty() && path.back() != '\\')
		path += "\\";
	path += tgaPath;
	path += file;

	bool result = false;
	HBITMAP bitmap = static_cast<HBITMAP>(LoadImageA(NULL, path.c_str(), IMAGE_BITMAP, 0, 0,
		LR_LOADFROMFILE | LR_CREATEDIBSECTION));
	if (bitmap == NULL)
		return false;

	DIBSECTION dib;
	memset(&dib, 0, sizeof(dib));
	if (GetObjectA(bitmap, sizeof(dib), &dib) == sizeof(dib) &&
		(dib.dsBmih.biCompression == BI_RGB || dib.dsBmih.biCompression == BI_BITFIELDS) &&
		(dib.dsBmih.biBitCount == 16 || dib.dsBmih.biBitCount == 24 || dib.dsBmih.biBitCount == 32))
	{
		int rbits = 8;
		int gbits = 8;
		int bbits = 8;
		if (dib.dsBmih.biCompression != BI_RGB)
		{
			rbits = CountBits(dib.dsBitfields[0]);
			gbits = CountBits(dib.dsBitfields[1]);
			bbits = CountBits(dib.dsBitfields[2]);
		}

		PixelFormatID src(dib.dsBmih.biBitCount, rbits, gbits, bbits, 0);
		PixelFormatID dst(32, 8, 8, 8, 0);
		BIGIMAGEDESC desc(DALib::Pipeline, &dst.pf, static_cast<U8*>(dib.dsBm.bmBits), &src.pf, dib.dsBm.bmWidth,
			dib.dsBm.bmHeight, dib.dsBm.bmWidthBytes, QuadCache::DrawImage);
		if (DALib::Dacom->CreateInstance(&desc, image) == GR_OK)
			result = true;
		else
			GENERAL_ERROR("Failed to create a BigImage from an image source!\n");
	}
	DeleteObject(bitmap);
	return result;
}

// By the file's extension: .bmp, else .tga.
bool Image::load(const char* file)
{
	const char* ext = strrchr(file, '.');
	if (ext != nullptr && _stricmp(ext + 1, "bmp") == 0)
		return load_bmp(file);
	return load_tga(file);
}

#pragma pack(push, 1)

// The header of a .tga file.
struct TGAHeader
{
	// The pixels have alpha: a colour-mapped image's map entries, any other's
	// pixels 32 bits.
	bool has_alpha() const
	{
		if ((image_type & 7) == 1)
			return color_map_bits == 32;
		return bits == 32;
	}

	// The colours of the colour map.
	int color_map_size() const
	{
		if ((image_type & 7) == 1)
			return color_map_length + color_map_first;
		if ((image_type & 7) == 3)
			return 256;
		return 0;
	}

	// The format of the pixels.
	bool get_format(PixelFormatID& pf) const
	{
		if ((image_type & 7) == 1 && color_map_type == 1)
			return pf.init(8, 0, 0, 0, 0);
		if (bits == 16)
			return pf.init(16, 5, 5, 5, 0);
		if ((image_type & 7) == 3)
			return pf.init(8, 8, 0, 0, 0);
		return has_alpha() ? pf.init(32, 8, 8, 8, 8) : pf.init(24, 8, 8, 8, 0);
	}

	// The pixels, behind the id and the colour map.
	const U8* pixels() const
	{
		const U8* start = reinterpret_cast<const U8*>(this);
		if ((image_type & 7) == 1)
			return start + (color_map_size() + 6) * 3 + id_length;
		return start + id_length + sizeof(TGAHeader);
	}

	U8 id_length;
	U8 color_map_type;
	U8 image_type;
	S16 color_map_first;
	S16 color_map_length;
	U8 color_map_bits;
	S16 x_origin;
	S16 y_origin;
	S16 width;
	S16 height;
	U8 bits;
	U8 descriptor;
};

#pragma pack(pop)

// A file of a file system, mapped into memory.
struct MappedFile
{
	explicit MappedFile(IFileSystem* fs) : fs(fs)
	{
	}

	~MappedFile()
	{
		close();
	}

	// Opened and mapped: GR_OK, or a negative error.
	GENRESULT open(const char* name)
	{
		DAFILEDESC desc(name);
		if ((file = fs->OpenChild(&desc)) == INVALID_HANDLE_VALUE)
			return GR_DATA_NOT_FOUND;
		size = fs->GetFileSize(file, 0);
		if ((mapping = fs->CreateFileMapping(file, 0, PAGE_READONLY, 0, 0, 0)) == INVALID_HANDLE_VALUE)
			return GR_FILE_ERROR;
		if ((view = fs->MapViewOfFile(mapping, FILE_MAP_READ, 0, 0, 0)) == 0)
			return GR_GENERIC;
		return GR_OK;
	}

	// Unmapped and closed, the file system released.
	void close()
	{
		if (file != INVALID_HANDLE_VALUE)
		{
			if (mapping != INVALID_HANDLE_VALUE)
			{
				if (view != nullptr)
				{
					fs->UnmapViewOfFile(view);
					view = nullptr;
				}
				fs->CloseHandle(mapping);
			}
			fs->CloseHandle(file);
			file = INVALID_HANDLE_VALUE;
		}
		fs.free();
	}

	HANDLE file = INVALID_HANDLE_VALUE;
	DWORD size = 0;
	HANDLE mapping = INVALID_HANDLE_VALUE;
	void* view = nullptr;
	COMPTR<IFileSystem> fs;
};

// A .tga file of the images' folder (32 bits a pixel).
bool Image::load_tga(const char* file)
{
	if (image)
		return true;

	DAFILEDESC desc(tgaPath);
	COMPTR<IFileSystem> dir;
	if (DALib::Data->CreateInstance(&desc, dir) != GR_OK)
		return false;

	MappedFile map(dir);
	if (map.open(file) < 0)
		return false;

	const TGAHeader* header = static_cast<const TGAHeader*>(map.view);
	PixelFormatID src;
	header->get_format(src);
	if (src.get_bits() < 32)
		return false;

	const int stride = ((src.get_bits() + 7) >> 3) * header->width;
	PixelFormatID dst(32, 8, 8, 8, 8);
	BIGIMAGEDESC bigDesc(DALib::Pipeline, &dst.pf, const_cast<U8*>(header->pixels()), &src.pf, header->width,
		header->height, stride, QuadCache::DrawImage);
	if (DALib::Dacom->CreateInstance(&bigDesc, image) != GR_OK)
	{
		GENERAL_ERROR("Failed to create a BigImage from an image source!\n");
		return false;
	}
	return true;
}

// Over the whole screen.
void Image::draw()
{
	if (!image)
		return;

	glOrthoScreen();

	ScopedRenderState cull(DALib::Pipeline, D3DRS_CULLMODE, D3DCULL_NONE);
	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);
	ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
	ScopedRenderState zenable(DALib::Pipeline, D3DRS_ZENABLE, FALSE);
	ScopedRenderState srcblend(DALib::Pipeline, D3DRS_SRCBLEND, D3DBLEND_SRCALPHA);
	ScopedRenderState destblend(DALib::Pipeline, D3DRS_DESTBLEND, D3DBLEND_INVSRCALPHA);
	ScopedRenderState blend(DALib::Pipeline, D3DRS_ALPHABLENDENABLE, TRUE);

	set_texture_stage_states(DALib::Pipeline, 0, modulate_stage_states);
	set_texture_stage_states(DALib::Pipeline, 1, disabled_stage_states);

	RECT dst;
	dst.left = 0;
	dst.right = screenWidth;
	dst.top = screenHeight;
	dst.bottom = 0;
	Vector color(1.0f, 1.0f, 1.0f);
	image->SetAlpha(1.0f);
	image->SetColor(&color);
	image->RenderRects(nullptr, &dst);
}

IImage* Intro_CreateImage()
{
	return new Image;
}

// ---- The server list's orders ------------------------------------------------------

// The orders the server list can be sorted in, one per column, ascending and
// descending.
typedef bool (*ServerCompare)(const ServerInfo* a, const ServerInfo* b);

static bool ServerLess_Ip(const ServerInfo* a, const ServerInfo* b)
{
	return a->ip < b->ip;
}

// The servers logged in to first (the latest first), then by name.
static bool ServerLess_Login(const ServerInfo* a, const ServerInfo* b)
{
	const bool loginA = loginMgr.HasLogin(a);
	const bool loginB = loginMgr.HasLogin(b);
	if (loginA != loginB)
		return loginA;
	if (loginA)
		return static_cast<unsigned int>(loginMgr.GetLoginTime(a)) > static_cast<unsigned int>(loginMgr.GetLoginTime(b));
	return a->name < b->name;
}

static bool ServerLess_Name(const ServerInfo* a, const ServerInfo* b)
{
	return _wcsicoll(a->name.c_str(), b->name.c_str()) < 0;
}

static bool ServerLess_Ping(const ServerInfo* a, const ServerInfo* b)
{
	return a->ping < b->ping;
}

static bool ServerLess_Players(const ServerInfo* a, const ServerInfo* b)
{
	if (a->players == b->players)
		return a->maxPlayers < b->maxPlayers;
	return a->players < b->players;
}

static bool ServerLess_Version(const ServerInfo* a, const ServerInfo* b)
{
	return a->version < b->version;
}

// The local network's servers first, then by address in memory.
static bool ServerLess_Lan(const ServerInfo* a, const ServerInfo* b)
{
	if (a->lan != b->lan)
		return a->lan;
	return a < b;
}

// Those with a password first, then those with allowPvp, then by address in
// memory.
static bool ServerLess_Password(const ServerInfo* a, const ServerInfo* b)
{
	if (a->password != b->password)
		return a->password;
	if (a->allowPvp != b->allowPvp)
		return a->allowPvp;
	return a < b;
}

static bool ServerGreater_Ip(const ServerInfo* a, const ServerInfo* b)
{
	return a->ip > b->ip;
}

// The servers never logged in to first, then the earliest login, then by
// name, descending.
static bool ServerGreater_Login(const ServerInfo* a, const ServerInfo* b)
{
	const bool loginA = loginMgr.HasLogin(a);
	const bool loginB = loginMgr.HasLogin(b);
	if (loginA != loginB)
		return loginB;
	if (loginA)
		return static_cast<unsigned int>(loginMgr.GetLoginTime(a)) < static_cast<unsigned int>(loginMgr.GetLoginTime(b));
	return a->name > b->name;
}

static bool ServerGreater_Name(const ServerInfo* a, const ServerInfo* b)
{
	return _wcsicoll(a->name.c_str(), b->name.c_str()) > 0;
}

static bool ServerGreater_Ping(const ServerInfo* a, const ServerInfo* b)
{
	return a->ping > b->ping;
}

static bool ServerGreater_Players(const ServerInfo* a, const ServerInfo* b)
{
	if (a->players == b->players)
		return a->maxPlayers > b->maxPlayers;
	return a->players > b->players;
}

static bool ServerGreater_Version(const ServerInfo* a, const ServerInfo* b)
{
	return a->version > b->version;
}

static bool ServerGreater_Lan(const ServerInfo* a, const ServerInfo* b)
{
	if (a->lan != b->lan)
		return b->lan;
	return a > b;
}

static bool ServerGreater_Password(const ServerInfo* a, const ServerInfo* b)
{
	if (a->password != b->password)
		return b->password;
	if (a->allowPvp != b->allowPvp)
		return b->allowPvp;
	return a > b;
}

// By column.
static const ServerCompare serverLess[] =
{
	ServerLess_Name,
	ServerLess_Ip,
	ServerLess_Login,
	ServerLess_Ping,
	ServerLess_Players,
	ServerLess_Version,
	ServerLess_Lan,
	ServerLess_Password,
};

static const ServerCompare serverGreater[] =
{
	ServerGreater_Name,
	ServerGreater_Ip,
	ServerGreater_Login,
	ServerGreater_Ping,
	ServerGreater_Players,
	ServerGreater_Version,
	ServerGreater_Lan,
	ServerGreater_Password,
};

// An infocard as a dialog's text: without the paragraph break at its end.
static void ReadInfocard(unsigned int ids, RenderDisplayList& list)
{
	if (RichText_ReadInfocard(ids, list))
		RichText_RemoveLastParagraph(list);
}

// ---- The first menu --------------------------------------------------------------

// The style of the network questions and their answers (NN_GeneralDialogs,
// the server page).
enum
{
	STYLE_DIALOG		= 0xC9B7
};

// The network is not asked for (the multiplayer button is always on).
static bool skipNetworkCheck = true;

// shdocvw.dll's version: Internet Explorer's.
static HRESULT GetIEVersion(DWORD* major, DWORD* minor)
{
	*major = 0;
	*minor = 0;

	HINSTANCE browser = LoadLibraryA("shdocvw.dll");
	if (browser == NULL)
		return E_FAIL;

	HRESULT hr = E_FAIL;
	DLLGETVERSIONPROC getVersion = reinterpret_cast<DLLGETVERSIONPROC>(GetProcAddress(browser, "DllGetVersion"));
	if (getVersion != nullptr)
	{
		DLLVERSIONINFO info;
		ZeroMemory(&info, sizeof(info));
		info.cbSize = sizeof(info);
		hr = getVersion(&info);
		if (SUCCEEDED(hr))
		{
			*major = info.dwMajorVersion;
			*minor = info.dwMinorVersion;
		}
	}
	FreeLibrary(browser);
	return hr;
}

// sensapi.dll's IsNetworkAlive, which only an Internet Explorer of version 5
// or later brings: whether a network is there at all.
struct NetworkAlive
{
	typedef BOOL (WINAPI* IsNetworkAliveProc)(LPDWORD flags);

	~NetworkAlive()
	{
		unload();
	}

	void load()
	{
		if (module != NULL)
			return;

		DWORD major;
		DWORD minor;
		if (GetIEVersion(&major, &minor) != E_FAIL && major >= 5)
		{
			module = LoadLibraryA("sensapi.dll");
			if (module != NULL)
			{
				proc = reinterpret_cast<IsNetworkAliveProc>(GetProcAddress(module, "IsNetworkAlive"));
				if (proc != nullptr)
					return;
				if (!FreeLibrary(module))
				{
					ErrorHandler::log_last_error(__FILE__, __LINE__, SEV_WARNING,
						const_cast<char*>("%s(%d) : WARNING:LastError:%s"), GetLastError());
				}
			}
		}
		proc = nullptr;
		module = NULL;
	}

	void unload()
	{
		if (module != NULL)
		{
			if (!FreeLibrary(module))
			{
				ErrorHandler::log_last_error(__FILE__, __LINE__, SEV_WARNING,
					const_cast<char*>("%s(%d) : WARNING:LastError:%s"), GetLastError());
			}
			module = NULL;
		}
		proc = nullptr;
	}

	HMODULE module = NULL;
	IsNetworkAliveProc proc = nullptr;
};

// The children that are static controls (the pages' frames) closed and
// deleted, the others closed.
static void CloseChildren(Win3D* window)
{
	Win3D* next;
	for (Win3D* child = window->child; child != nullptr; child = next)
	{
		next = child->next;
		const TString<32> type(child->type);
		child->on_close();
		if (strcmp(type, "StaticControl") == 0)
			delete child;
	}
}

// The first menu: five text buttons that slide in - new game, load game,
// multiplayer, options, exit - each with a frame model, and the version. A
// button's message is the intro state it leads to.
struct TypeSelect : public Win3D, public Event::Handler
{
	static constexpr int BUTTON_COUNT = 5;

	// The network asked again every second; the slide in, and out once a
	// button was clicked.
	void update() override
	{
		Win3D::update();

		const DWORD now = timeGetTime();
		if (now - lastCheck > interval)
		{
			buttons[2].enabled = network_alive();
			lastCheck = now;
		}

		if (time <= 1.0 && !closing)
		{
			double dt = Timing_GetDelta();
			if (dt > 0.5)
				dt = 0.5;
			time += dt * 1.5;
			slide();
			if (time > -0.8 && time < -0.1)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
		else if (closing)
		{
			time -= Timing_GetDelta() * 1.5;
			slide();
			if (time < 0.0 && time > -0.4)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
			if (time <= -0.9)
			{
				closeFrames++;
				for (int i = 0; i < BUTTON_COUNT; i++)
				{
					buttons[i].hide();
					frames[i]->hide();
				}
				if (closeFrames >= 2)
				{
					selection = pending;
					closing = false;
				}
			}
		}
	}

	// The network asked for the first time.
	bool setup(Win3D* parent, MsgArg param) override
	{
		time = 1.0;
		Win3D::setup(parent, param);
		network.load();
		buttons[2].enabled = network_alive();
		interval = 1000;
		lastCheck = timeGetTime();
		return true;
	}

	// The children that are static controls (the frames) deleted.
	void on_close() override
	{
		remove_all();
		network.unload();
		active = false;
		visible = false;
		CloseChildren(this);
		delete versionText;
		versionText = nullptr;
		Win3D_Close(this);
	}

	// A button was clicked: the menu slides out, then `selection` tells the
	// state functions where to go. Multiplayer first asks (once) and lets
	// the player choose between the internet and a local network (choice 1:
	// the internet's list server).
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command != TEXTMSGBUTTON_CLICKED)
			return false;

		InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
		switch (arg1)
		{
		case INTRO_MULTIPLAYER:
		{
			static bool asked = false;
			if (asked || NN_GeneralDialogs_PromptYesNo(0x601EB, STYLE_DIALOG, false, 0, 0))
			{
				asked = true;
				RenderDisplayList internet;
				RenderDisplayList lan;
				RenderDisplayList text;
				ReadInfocard(0x601ED, internet);
				ReadInfocard(0x601EC, lan);
				ReadInfocard(0x601F0, text);
				int choice = -1;
				if (NN_GeneralDialogs_PromptChoice(&text, STYLE_DIALOG, &internet, &lan, &choice, false))
				{
					enumerateLan = true;
					useListServer = choice == 1;
					loginMgr.ResetServerLists();
					return slide_out(static_cast<int>(arg1));
				}
			}
			return true;
		}

		case INTRO_LOAD_GAME:
		case INTRO_OPTIONS:
		case INTRO_NEW_GAME:
			return slide_out(static_cast<int>(arg1));

		case INTRO_EXIT:
			NN_Exit_Open(false);
			return true;

		case INTRO_ACCOUNT_TOOL:
			selection = static_cast<int>(arg1);
			return true;
		}
		return false;
	}

	// The menu slides out (false: it does already); `pending` keeps the
	// button clicked.
	bool slide_out(int button)
	{
		if (closing)
			return false;
		closeFrames = 0;
		pending = button;
		closing = true;
		time = 0.35;
		return true;
	}

	// The buttons and their frames where the slide's time puts them: one
	// after the other from the left.
	void slide()
	{
		for (int i = 0; i < BUTTON_COUNT; i++)
		{
			const double x = (6 - i) * 0.1 + time;
			const float y = 0.1725f - i * 0.0822f;
			if (x - 0.455f > -0.455f)
			{
				buttons[i].move_to(Vector(-0.455f, y, -1.0f));
				frames[i]->move_to(Vector(0.0f, 0.0f, 0.0f));
			}
			else
			{
				buttons[i].move_to(Vector(static_cast<float>(x - 0.455f), y, -1.0f));
				frames[i]->move_to(Vector(static_cast<float>(x), 0.0f, 0.0f));
			}
		}
	}

	// A network is there (true without sensapi.dll; false without
	// DirectPlay).
	bool network_alive()
	{
		if (loginMgr.GetClient() == nullptr)
			return false;
		if (!skipNetworkCheck && network.proc != nullptr)
		{
			DWORD flags = 0;
			return network.proc(&flags) != 0;
		}
		return true;
	}

	// The menu opened: no button chosen, the frames, the five buttons and the
	// version made; the buttons' height is the "Normal" font's.
	void open()
	{
		selection = 0;
		closing = false;
		pending = 0;
		setup(nullptr, 0);
		const float height = static_cast<unsigned int>(Font::FindFont("Normal")->get_height()) * 0.002f;
		for (int i = 0; i < BUTTON_COUNT; i++)
		{
			StaticControl* frame = static_cast<StaticControl*>(Win3D_CreateWindow("bImg", "StaticControl", this, 0));
			frames[i] = frame;
			if (frame != nullptr)
			{
				frame->init("Interface\\NeuroNet\\Inventory\\FRONT_button.cmp", Vector(-0.33f, 0.155f - i * 0.0815f, -1.0f),
					nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, true, 0, 0, false,
					Vector(0.0f, 0.0f, 0.0f));
			}
		}

		static const unsigned int labels[BUTTON_COUNT] = { 1268, 1269, 1270, 1272, 1273 };
		static const int messages[BUTTON_COUNT] = { INTRO_NEW_GAME, INTRO_LOAD_GAME, INTRO_MULTIPLAYER, INTRO_OPTIONS,
			INTRO_EXIT };
		for (int i = 0; i < BUTTON_COUNT; i++)
		{
			wchar_t label[64];
			LoadResourceString(resourceModule, labels[i], label, 64);
			buttons[i].create(this, label, 0.25f, height, messages[i]);
		}
		for (int i = 0; i < BUTTON_COUNT; i++)
		{
			buttons[i].halign = TextBox::ALIGN_CENTER;
			buttons[i].set_unknownE4(true, true);
		}
		time = -2.0;

		versionText = static_cast<TextControl*>(Win3D_CreateWindow("Version", "TextControl", this, 0));
		if (versionText != nullptr)
		{
			versionText->init("Normal", Vector(0.32f, -0.35f, -1.0f), nullptr, 0.25f, height, 1.0f, 0, 1, 0, false);
			wchar_t format[256];
			LoadResourceString(resourceModule, 1271, format, 256);
			wchar_t version[256];
			swprintf(version, 256, format, HIBYTE(HIWORD(clientVersion)), HIWORD(clientVersion) & 0xFF);
			versionText->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(version), 0);
		}
		add(USER_CANCEL);
	}

	// Cancel asks whether to leave the game.
	bool handle(int event) override
	{
		if (event != USER_CANCEL)
			return false;
		NN_Exit_Open(false);
		return true;
	}

	int selection;							// the state chosen (a button's message), once the menu has slid out
	TextMsgButton buttons[BUTTON_COUNT];
	Win3D* frames[BUTTON_COUNT];			// moved along with the buttons
	TextControl* versionText;
	NetworkAlive network;
	DWORD interval;							// the network is checked every second
	DWORD lastCheck;
	double time;							// the slide's
	int pending;							// the button clicked
	bool closing;							// the menu slides out
	int closeFrames;						// the frames the menu has been closed
};

static TypeSelect& GetTypeSelect()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<TypeSelect> typeSelectStorage;
	static TypeSelect& typeSelect = typeSelectStorage;
	return typeSelect;
}

// The character Interface/CharCreate.cpp's page is filled in for.
static NewCharacter createCharacter;

// No character (a CHARACTER_ID as constructed).
static const CHARACTER_ID noCharacter;

// What the pages' buttons send (the page files' messages).
enum
{
	PAGE_BUTTON_LOAD		= 0x3003,		// load the character / connect
	PAGE_BUTTON_DELETE		= 0x3002,
	PAGE_BUTTON_NEW			= 0x3001,
	PAGE_BUTTON_CANCELLED	= 0xF003,		// (sent again when the question is answered no)
	PAGE_BUTTON_BACK		= 1001,
	PAGE_BUTTON_MAIN_MENU	= 1002
};

// A page's windows slide in from where they are (offset 0) as the slide's
// time goes from -1 to 0, and out again.
static void SetOffset(WinControl* control, const Vector& offset)
{
	control->handle_message(WIN_SET_OFFSET, reinterpret_cast<MsgArg>(&offset), 0);
}

// The intro's table cells: the style of a heading (the column sorted by gets
// another, and the arrow of the order behind its text), of a row or of the
// selected one, in front of the list's nodes.
static void SetTableCell(UIFastTable* table, unsigned int row, unsigned int column, const RenderDisplayList* list,
	bool active, bool selected, unsigned int sortColumn, bool ascending, const TextRenderContext::Image* sortImage,
	const TextRenderContext::Image* sortImageAscending)
{
	RenderDisplayList* cell;
	if (!table->get_cell(row, column, cell))
		return;

	cell->nodes.clear();
	bool sorted = false;
	if (row == 0)
	{
		if (column == sortColumn)
		{
			cell->nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_COLUMN_SORTED_STYLE)));
			sorted = true;
		}
		else
		{
			cell->nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_COLUMN_STYLE)));
		}
		cell->nodes.push_back(RDLNodePtr(JustifyNode(JUSTIFY_CENTER)));
	}
	else
	{
		if (!active)
			cell->nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_ROW_INACTIVE_STYLE)));
		else if (selected)
			cell->nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_ROW_SELECTED_STYLE)));
		else
			cell->nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_ROW_STYLE)));
		cell->nodes.push_back(RDLNodePtr(JustifyNode(column == 0 ? JUSTIFY_LEFT : JUSTIFY_CENTER)));
	}

	for (const RDLNodePtr& node : list->nodes)
		cell->nodes.push_back(node);

	if (sorted)
		cell->nodes.push_back(RDLNodePtr(ImageNode(ascending ? sortImageAscending : sortImage)));
	table->update_cell(row, column);
}

// A table's state from the registry / into it (the key under the game's
// key).
static bool LoadTableState(UITableState& state, const char* name)
{
	bool result = false;
	RegKeyStack keys;
	keys.set_root(HKEY_CURRENT_USER);
	if (keys.open(registryKey, KEY_READ) && keys.open(name, KEY_READ))
	{
		result = state.load(keys);
		keys.close_top();
	}
	keys.close_top();
	return result;
}

static bool SaveTableState(UITableState& state, const char* name)
{
	bool result = false;
	RegKeyStack keys;
	keys.set_root(HKEY_CURRENT_USER);
	if (keys.create(registryKey) && keys.create(name))
	{
		result = state.save(keys);
		keys.close_top();
	}
	return result;
}

// A text as a display list of one node (the cells and texts of the pages).
static RenderDisplayList TextList(const wchar_t* text)
{
	RenderDisplayList list;
	list.nodes.push_back(RDLNodePtr(TextNode(reinterpret_cast<const unsigned short*>(text), -1)));
	return list;
}

// A frame model of the front end as a static control under the window.
static StaticControl* CreateFrame(Win3D* parent, const char* name, const char* model, const Vector& position)
{
	StaticControl* frame = static_cast<StaticControl*>(Win3D_CreateWindow(name, "StaticControl", parent, 0));
	if (frame != nullptr)
	{
		frame->init(model, position, nullptr, Vector(0.0f, 0.0f, 0.0f), false, false, false, true, true, false, true, 0,
			0, false, Vector(0.0f, 0.0f, 0.0f));
	}
	return frame;
}

// The intro's slide: the menu's time goes on by the frame's delta (at most
// half a second) at a speed.
static void SlideIn(double& time, double speed)
{
	double dt = Timing_GetDelta();
	if (dt > 0.5)
		dt = 0.5;
	time += dt * speed;
}

// ---- The multiplayer character page ---------------------------------------------

typedef CCharacterSet::CharacterInfo CharacterInfo;

// The character table's columns: the headings' infocards, the tool tips'
// strings, and where the columns start until the player has moved them.
static const unsigned int characterHeadings[] = { 0xAF1, 0x6002F, 0xAF2, 0x6004A, 0x60049 };
static const unsigned int characterTips[] = { 0xAD2, 0x1B64, 0xAD3, 0x1B65, 0x1B66 };
static const float characterColumns[] = { 0.0f, 0.22849f, 0.316979f, 0.413802f, 0.640625f };

// The orders of the character table's columns.
typedef bool (*CharacterCompare)(const CharacterInfo* a, const CharacterInfo* b);

static int CompareCharacterNames(const CharacterInfo* a, const CharacterInfo* b)
{
	return _wcsicoll(a->name.c_str(), b->name.c_str());
}

static int CompareCharacterShips(const CharacterInfo* a, const CharacterInfo* b)
{
	return lex_compare(Chat_GetShipName(a->unknown230), Chat_GetShipName(b->unknown230), false);
}

static int CompareCharacterSystems(const CharacterInfo* a, const CharacterInfo* b)
{
	return lex_compare(Chat_GetSystemName(a->unknown260), Chat_GetSystemName(b->unknown260), false);
}

// As shipped: the two numbers are compared by their difference (as ints).
static int CompareCharacterValues(unsigned int a, unsigned int b)
{
	return static_cast<int>(a - b);
}

class PageCharacterSelect : public UIPage::MasterWin
{
public:
	// What a row of the table keeps: its character.
	class CharRowData : public UIFastTable::RefCounter
	{
	public:
		explicit CharRowData(const CHARACTER_ID& id) : id(id)
		{
		}

		CHARACTER_ID id;
	};

	enum
	{
		COLUMN_NAME,
		COLUMN_UNKNOWN270,
		COLUMN_UNKNOWN234,
		COLUMN_SHIP,
		COLUMN_SYSTEM,
		COLUMN_COUNT
	};

	PageCharacterSelect() : MasterWin(nullptr)
	{
		desc = loader.get_page();
		gone = false;
		loadNow = false;
		next = INTRO_NONE;
		sortColumn = 0;
		memset(ascending, 0, sizeof(ascending));
		first = 0;
		motdVersion = 0;
		character = noCharacter;
	}

	// The table's rows and columns kept for the next time.
	void on_close() override
	{
		remove(USER_CANCEL);
		if (table)
		{
			table->get_state(tableState);
			SaveTableState(tableState, "CharacterTable");
			table->get_context().destroy_image(sortImage);
			table->get_context().destroy_image(sortImageAscending);
		}
		MasterWin::on_close();
		table = nullptr;
		scroll = nullptr;
		loadCharacter = nullptr;
		newCharacter = nullptr;
		deleteCharacter = nullptr;
		back = nullptr;
		mainMenu = nullptr;
		characterBox = nullptr;
		motdBox = nullptr;
		serverDetailsBox = nullptr;
		title = nullptr;
		serverDetails = nullptr;
		motd = nullptr;
	}

	// The page's windows; the table's headings, state and rows; the server's
	// details; the message of the day.
	bool setup(Win3D* parent, MsgArg param) override
	{
		MasterWin::setup(parent, 0);
		next = INTRO_NONE;
		table = find("CharacterTable");
		scroll = find("CharacterScroll");
		loadCharacter = find("LoadCharacter");
		newCharacter = find("NewCharacter");
		deleteCharacter = find("DeleteCharacter");
		back = find("Back");
		mainMenu = find("MainMenu");
		characterBox = find("CharacterBox");
		motdBox = find("MOTDBox");
		serverDetailsBox = find("ServerDetailsBox");
		title = find("Title");
		serverDetails = find("ServerDetails");
		motd = find("MOTD");
		loading = false;
		add(USER_CANCEL);

		table->set_tip_mode(UIFastTable::TIP_CELL);
		table->set_has_tip(true);
		sortImage = table->get_context().create_image("interface\\intro\\images\\uppip.bmp");
		sortImageAscending = table->get_context().create_image("interface\\intro\\images\\DownPip.bmp");
		for (int i = 0; i < COLUMN_COUNT; i++)
		{
			headers[i].nodes.clear();
			ReadInfocard(characterHeadings[i], headers[i]);
			ascending[i] = true;
			ToolTipInfo* tip = table->get_cell_tip(0, i);
			if (tip != nullptr)
				tip->ids = characterTips[i];
		}
		nameHeading.nodes.clear();
		RichText_ReadInfocard(1833, nameHeading);
		descriptionHeading.nodes.clear();
		RichText_ReadInfocard(1860, descriptionHeading);
		passwordText.nodes.clear();
		RichText_ReadInfocard(1872, passwordText);
		noNewPlayersText.nodes.clear();
		RichText_ReadInfocard(1871, noNewPlayersText);
		titleText.nodes.clear();
		ReadInfocard(0x6004E, titleText);
		motdHeading.nodes.clear();
		ReadInfocard(0x60007, motdHeading);
		notesHeading.nodes.clear();
		ReadInfocard(0x6007C, notesHeading);

		table->set_line_color(colorLightBlueAlpha);
		table->set_grab_distance(0.004f);
		table->set_resizable(false, true);
		table->set_single_line(true);
		table->set_header_rows(1);
		table->set_border(false, false, false, true);
		table->set_selection_bar(false);
		scroll->set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_range(0.0f, static_cast<float>(table->get_row_count() - 1));
		scroll->set_page(static_cast<float>(table->get_row_count() - 1));
		scroll->set_step(1.0f);
		scroll->set_pos(0.0f);
		serverDetails->set_auto_scroll_bar(true);
		motd->set_auto_scroll_bar(true);
		motdVersion = 0;
		update_motd();

		if (!LoadTableState(tableState, "CharacterTable"))
		{
			table->get_state(tableState);
			for (int i = 0; i < COLUMN_COUNT; i++)
				tableState.columns[i] = characterColumns[i];
		}
		table->set_state(tableState);

		title->clear();
		title->append(StyleNode(RICHTEXT_TITLE_STYLE));
		title->append(RDLRefNode(titleText));

		selected = noCharacter;
		show_headings();

		show_server(loginMgr.GetServer());

		loginMgr.LoadNewCharacters();
		if (loginMgr.RequestCharacters() == ANSWER_RECEIVED)
			fill();
		newCharacter->show();
		loadCharacter->show();
		deleteCharacter->show();
		update_buttons();

		time = -1.0;
		closing = false;
		choice = static_cast<unsigned int>(-1);
		loadCharacter->set_frozen(true);
		newCharacter->set_frozen(true);
		deleteCharacter->set_frozen(true);
		back->set_frozen(true);
		mainMenu->set_frozen(true);
		serverDetails->hide();
		motd->hide();
		title->hide();
		table->hide();
		scroll->hide();
		characterBoxPos = characterBox->transform.translation;
		motdBoxPos = motdBox->transform.translation;
		serverDetailsBoxPos = serverDetailsBox->transform.translation;
		return true;
	}

	void set_cell(unsigned int row, unsigned int column, const RenderDisplayList* list, bool active, bool isSelected)
	{
		SetTableCell(table, row, column, list, active, isSelected, sortColumn, ascending[column], sortImage,
			sortImageAscending);
	}

	// The table's first row: the columns' headings, the row not
	// highlighted.
	void show_headings()
	{
		if (table->columns.size() == COLUMN_COUNT)
		{
			for (unsigned int column = 0; column < COLUMN_COUNT; column++)
				set_cell(0, column, &headers[column], false, false);
			table->get_row(0)->highlight = false;
		}
	}

	// The server's name and description, and what it says about itself.
	void show_server(const ServerInfo& server)
	{
		serverDetails->clear();
		serverDetails->append(JustifyNode(JUSTIFY_CENTER));
		serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		serverDetails->append(RDLRefNode(nameHeading));
		serverDetails->append(ParagraphNode());
		serverDetails->append(JustifyNode(JUSTIFY_LEFT));
		serverDetails->append(StyleNode(RICHTEXT_BODY_STYLE));
		serverDetails->append(TextNode(reinterpret_cast<const unsigned short*>(server.name.c_str()), -1));
		serverDetails->append(ParagraphNode());
		serverDetails->append(JustifyNode(JUSTIFY_CENTER));
		serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		serverDetails->append(RDLRefNode(descriptionHeading));
		serverDetails->append(ParagraphNode());
		serverDetails->append(JustifyNode(JUSTIFY_LEFT));
		serverDetails->append(StyleNode(RICHTEXT_BODY_STYLE));
		RenderDisplayList description;
		RichText_ReadText(server.description.c_str(), server.description.length(), description, false);
		serverDetails->append(description);
		serverDetails->append(ParagraphNode());
		if (!server.allowNewPlayers || server.password)
		{
			serverDetails->append(JustifyNode(JUSTIFY_CENTER));
			serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
			serverDetails->append(RDLRefNode(notesHeading));
			serverDetails->append(ParagraphNode());
			serverDetails->append(StyleNode(RICHTEXT_BODY_STYLE));
			serverDetails->append(JustifyNode(JUSTIFY_LEFT));
			if (!server.allowNewPlayers)
			{
				serverDetails->append(RDLRefNode(noNewPlayersText));
				serverDetails->append(ParagraphNode());
			}
			if (server.password)
			{
				serverDetails->append(RDLRefNode(passwordText));
				serverDetails->append(ParagraphNode());
			}
		}
	}

	// The table filled with the characters, sorted, from the scroll bar's
	// position on.
	void fill()
	{
		table->clear_selection();
		const int count = loginMgr.GetCharacterCount();
		const int rows = table->get_row_count();
		scroll->set_range(0.0f, static_cast<float>(count));
		const int page = rows - 1;
		scroll->set_page(static_cast<float>(page));
		scroll->set_step(1.0f);
		first = static_cast<int>(scroll->get_pos());
		if (count > page)
			scroll->show();
		else
			scroll->hide();

		std::vector<CharacterInfo*> characters(count);
		for (int i = 0; i < count; i++)
			characters[i] = loginMgr.GetCharacter(i);

		if (count != 0)
		{
			const bool up = ascending[sortColumn];
			std::sort(characters.begin(), characters.end(), [this, up](const CharacterInfo* a, const CharacterInfo* b)
			{
				int order = 0;
				switch (sortColumn)
				{
				case COLUMN_NAME:
					order = CompareCharacterNames(a, b);
					break;
				case COLUMN_UNKNOWN270:
					order = CompareCharacterValues(a->unknown270, b->unknown270);
					break;
				case COLUMN_UNKNOWN234:
					order = CompareCharacterValues(a->unknown234, b->unknown234);
					break;
				case COLUMN_SHIP:
					order = CompareCharacterShips(a, b);
					break;
				case COLUMN_SYSTEM:
					order = CompareCharacterSystems(a, b);
					break;
				}
				return up ? order < 0 : order > 0;
			});
		}
		else
		{
			selected = noCharacter;
		}

		int row = 1;
		for (int i = first; i < count; i++)
		{
			if (row >= rows)
				return;
			CharacterInfo* info = characters[i];
			if (info != nullptr)
			{
				set_row(row, info);
				if (info->id == selected && !info->inUse)
					table->select(row);
			}
			row++;
		}
		for (; row < rows; row++)
		{
			clear_row(row);
			table->get_row(row)->selectable = false;
			table->get_row(row)->highlight = false;
		}
	}

	// A cell of a character's row that is one text.
	void set_text(unsigned int row, unsigned int column, const wchar_t* text, bool active, bool isSelected)
	{
		const RenderDisplayList list = TextList(text);
		set_cell(row, column, &list, active, isSelected);
	}

	// A row of the table for a character; one another client of the account
	// plays is greyed out and cannot be chosen.
	void set_row(unsigned int row, CharacterInfo* info)
	{
		const bool active = !info->inUse;
		const bool isSelected = active && info->id == selected;
		set_text(row, COLUMN_NAME, info->name.c_str(), active, isSelected);
		set_text(row, COLUMN_UNKNOWN234, std::to_wstring(static_cast<int>(info->unknown234)).c_str(), active, isSelected);
		set_text(row, COLUMN_UNKNOWN270, std::to_wstring(info->unknown270).c_str(), active, isSelected);
		set_cell(row, COLUMN_SHIP, &Chat_GetShipName(info->unknown230), active, isSelected);
		set_cell(row, COLUMN_SYSTEM, &Chat_GetSystemName(info->unknown260), active, isSelected);

		UIFastTable::Row* rowInfo = table->get_row(row);
		rowInfo->selectable = active;
		rowInfo->highlight = active;
		CharRowData* data = new CharRowData(info->id);
		rowInfo->data = data;
		data->release();
	}

	// The character of a row (nullptr: none).
	CharRowData* row_data(unsigned int row)
	{
		return static_cast<CharRowData*>(table->get_row(row)->data.ptr);
	}

	// The buttons (the page slides out and `choice` tells where to go), the
	// answer to "delete this character?", the table's selection, a click on
	// a heading (sorts by that column, again: the other way round).
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command == TEXTMSGBUTTON_CLICKED)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
			switch (arg1)
			{
			case PAGE_BUTTON_MAIN_MENU:
				close();
				choice = static_cast<unsigned int>(-2);
				return true;

			case PAGE_BUTTON_BACK:
				close();
				choice = static_cast<unsigned int>(-1);
				return true;

			case PAGE_BUTTON_NEW:
				close();
				choice = 2;
				return true;

			case PAGE_BUTTON_LOAD:
				close();
				choice = 1;
				return true;

			case PAGE_BUTTON_DELETE:
			{
				unsigned int row;
				if (table->get_selection(row))
				{
					CharRowData* data = row_data(row);
					if (data != nullptr)
						LoadSave_ConfirmDelete(this, AsU16(loginMgr.FindCharacter(data->id)->name.c_str()), nullptr);
				}
				return true;
			}
			}
			return false;
		}

		switch (command)
		{
		case TABLE_SELECTED:
			if (arg1 != reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
				break;
			select_row();
			return true;

		case CONFIRM_ANSWERED:
			if (arg1 == 0)
			{
				handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_CANCELLED, 0);
			}
			else if (arg1 == 1)
			{
				unsigned int row;
				table->get_selection(row);
				const CHARACTER_ID id = row_data(row)->id;
				int result = loginMgr.DestroyCharacter(id);
				if (result == ANSWER_RECEIVED)
				{
					table->clear_selection();
					selected = noCharacter;
				}
				else if (result == ANSWER_CANCELLED)
				{
					next = INTRO_SERVERS;
				}
				else
				{
					NN_GeneralDialogs_ShowError(1851, false, nullptr);
					loginMgr.LoadNewCharacters();
					result = loginMgr.RequestCharacters();
					if (result != ANSWER_RECEIVED)
					{
						if (result != ANSWER_CANCELLED)
							NN_GeneralDialogs_ShowError(1852, false, nullptr);
						next = INTRO_SERVERS;
					}
				}
				fill();
				update_buttons();
			}
			return true;

		case TABLE_CLICKED:
			if (arg1 == reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
			{
				// The row in the high word, the column in the low one.
				const unsigned int column = arg2 & 0xFFFF;
				if ((arg2 & 0xFFFF0000) == 0 && column < COLUMN_COUNT)
				{
					if (column == sortColumn)
						ascending[sortColumn] = !ascending[sortColumn];
					else
						sortColumn = column;
					for (unsigned int i = 0; i < COLUMN_COUNT; i++)
						set_cell(0, i, &headers[i], false, false);
					table->get_row(0)->highlight = false;
					fill();
					return true;
				}
			}
			break;

		case SCROLL_MOVED:
			fill();
			return true;

		case TABLE_DOUBLECLICKED:
			if (arg1 == reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
			{
				close();
				choice = 1;
				return true;
			}
			break;
		}
		return false;
	}

	// The row selected: the new and the old selected character's rows drawn
	// again.
	void select_row()
	{
		const CHARACTER_ID old = selected;
		selected = noCharacter;
		unsigned int row;
		if (table->get_selection(row))
		{
			CharRowData* data = row_data(row);
			if (data != nullptr)
			{
				selected = data->id;
				CharacterInfo* newInfo = nullptr;
				CharacterInfo* oldInfo = nullptr;
				const int count = loginMgr.GetCharacterCount();
				for (int i = 0; i < count && (newInfo == nullptr || oldInfo == nullptr); i++)
				{
					CharacterInfo* info = loginMgr.GetCharacter(i);
					if (info->id == selected)
						newInfo = info;
					if (info->id == old)
						oldInfo = info;
				}
				if (newInfo != nullptr)
					set_row(row, newInfo);
				if (oldInfo != nullptr)
				{
					for (unsigned int r = 1; r < table->get_row_count(); r++)
					{
						CharRowData* rowData = row_data(r);
						if (rowData != nullptr && rowData->id == old)
						{
							set_row(r, oldInfo);
							break;
						}
					}
				}
			}
		}
		update_buttons();
	}

	// The windows' tool tips off / on (on with their texts: once the page is
	// in place).
	void hide_tips()
	{
		loadCharacter->set_has_tip(false);
		newCharacter->set_has_tip(false);
		deleteCharacter->set_has_tip(false);
		back->set_has_tip(false);
		mainMenu->set_has_tip(false);
		serverDetails->set_has_tip(false);
		motd->set_has_tip(false);
	}

	void show_tips()
	{
		loadCharacter->set_has_tip(true);
		loadCharacter->get_tool_tip()->ids = 2773;
		newCharacter->set_has_tip(true);
		newCharacter->get_tool_tip()->ids = 2774;
		deleteCharacter->set_has_tip(true);
		deleteCharacter->get_tool_tip()->ids = 2775;
		back->set_has_tip(true);
		back->get_tool_tip()->ids = 2772;
		mainMenu->set_has_tip(true);
		mainMenu->get_tool_tip()->ids = 2758;
		serverDetails->set_has_tip(true);
		serverDetails->get_tool_tip()->ids = 2760;
		motd->set_has_tip(true);
		motd->get_tool_tip()->ids = 2788;
	}

	// A row without text and character.
	void clear_row(unsigned int row)
	{
		for (unsigned int column = 0; column < table->get_column_count(); column++)
			table->clear_cell(row, column);
		UIFastTable::Row* rowInfo = table->get_row(row);
		if (rowInfo != nullptr)
			rowInfo->data = nullptr;
	}

	// Load and delete need a character selected; an account has at most
	// five characters.
	void update_buttons()
	{
		const bool any = selected != noCharacter;
		loadCharacter->active = any;
		deleteCharacter->active = any;
		loadCharacter->enabled = any;
		deleteCharacter->enabled = any;

		const bool room = loginMgr.GetCharacterCount() < 5;
		newCharacter->active = room;
		newCharacter->enabled = room;
	}

	// Cancel leaves the server.
	bool handle(int event) override
	{
		if (event != USER_CANCEL)
			return MasterWin::handle(event);

		if (!closing)
		{
			ListServer_Disconnect();
			if (!ListServer_Join(clientConfig.ini_file))
			{
				loginMgr.Reset();
				next = INTRO_MULTIPLAYER;
			}
			else
			{
				next = INTRO_SERVERS;
			}
		}
		return true;
	}

	// The windows where the slide's time (below 0) puts them.
	void slide()
	{
		const Vector right(static_cast<float>(time), 0.0f, 0.0f);
		const Vector left(static_cast<float>(-time), 0.0f, 0.0f);
		const Vector up(0.0f, static_cast<float>(time), 0.0f);
		SetOffset(loadCharacter, right);
		SetOffset(newCharacter, right);
		SetOffset(deleteCharacter, right);
		SetOffset(back, right);
		SetOffset(mainMenu, right);
		characterBox->move_to(characterBoxPos + left * 1.2f);
		motdBox->move_to(motdBoxPos + up);
		serverDetailsBox->move_to(serverDetailsBoxPos + right * 1.2f);
	}

	// Every frame: the message of the day; the slide in, and out once a
	// button was clicked - then `choice` decides where the menu goes (next);
	// the character chosen is loaded a frame after the page has gone (when
	// the intro sets loadNow).
	void update() override
	{
		update_motd();
		Win3D::update();

		if (time < 1.0 && !closing)
		{
			SlideIn(time, 1.3);
			if (time < 0.0)
			{
				slide();
			}
			else if (time > 0.0)
			{
				const Vector none(0.0f, 0.0f, 0.0f);
				SetOffset(loadCharacter, none);
				SetOffset(newCharacter, none);
				SetOffset(deleteCharacter, none);
				SetOffset(back, none);
				SetOffset(mainMenu, none);
				characterBox->move_to(characterBoxPos);
				motdBox->move_to(motdBoxPos);
				serverDetailsBox->move_to(serverDetailsBoxPos);
				loadCharacter->set_frozen(false);
				newCharacter->set_frozen(false);
				deleteCharacter->set_frozen(false);
				back->set_frozen(false);
				mainMenu->set_frozen(false);
				serverDetails->show();
				motd->show();
				title->show();
				table->show();
				if (loginMgr.GetCharacterCount() > static_cast<int>(table->get_row_count() - 1))
					scroll->show();
				else
					scroll->hide();
				show_tips();
				time = 2.0;
			}
			if (time > -0.5 && time < -0.1)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
		else if (closing)
		{
			time -= Timing_GetDelta() * 1.5;
			if (time > -0.9)
			{
				slide();
			}
			else
			{
				loadCharacter->hide();
				newCharacter->hide();
				deleteCharacter->hide();
				back->hide();
				mainMenu->hide();
				serverDetails->hide();
				motd->hide();
				title->hide();
				characterBox->hide();
				motdBox->hide();
				serverDetailsBox->hide();
				closing = false;
				switch (choice)
				{
				case static_cast<unsigned int>(-2):
					ListServer_Disconnect();
					next = INTRO_MENU;
					break;

				case 2:
				{
					createCharacter = NewCharacter();
					createCharacter.faction = 0;
					const NewChar::Faction& from = loginMgr.GetNewCharacters()[createCharacter.faction];
					createCharacter.info.nickName = from.id;
					createCharacter.info.base = *from.bases.begin();
					createCharacter.info.package = *from.packages.begin();
					createCharacter.info.pilot = *from.pilots.begin();
					next = INTRO_NEW_CHARACTER;
					break;
				}

				case 1:
					gone = true;
					break;

				default:
					ListServer_Disconnect();
					next = INTRO_MULTIPLAYER;
					break;
				}
			}
		}

		if (loadNow)
		{
			loadNow = false;
			gone = false;
			if (!loading)
			{
				LoadingScreen_SetClear(true);
				LoadingScreen_Show();
				unsigned int row;
				if (table->get_selection(row))
				{
					CharRowData* data = row_data(row);
					if (data != nullptr)
					{
						loading = true;
						selected = data->id;
						next = INTRO_START_GAME;
						if (selected != character)
							Chat_Reset();
						character = selected;
					}
				}
			}
		}
	}

	// The server's message of the day, when it has changed.
	void update_motd()
	{
		const int version = Chat_GetMotdVersion();
		if (version == motdVersion)
			return;

		motdVersion = version;
		motd->clear();
		motd->append(JustifyNode(JUSTIFY_CENTER));
		motd->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		motd->append(RDLRefNode(motdHeading));
		motd->append(ParagraphNode());
		motd->append(JustifyNode(JUSTIFY_LEFT));
		motd->append(StyleNode(RICHTEXT_BODY_STYLE));
		motd->append(*Chat_GetMotd());
	}

	// The page starts to slide out.
	void close()
	{
		closing = true;
		time = 0.0;
		loadCharacter->enabled = false;
		newCharacter->enabled = false;
		deleteCharacter->enabled = false;
		back->enabled = false;
		mainMenu->enabled = false;
		loadCharacter->set_frozen(true);
		newCharacter->set_frozen(true);
		deleteCharacter->set_frozen(true);
		back->set_frozen(true);
		mainMenu->set_frozen(true);
		serverDetails->hide();
		motd->hide();
		title->hide();
		table->hide();
		scroll->hide();
		InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		hide_tips();
	}

	CHARACTER_ID character;					// the character last played (another one: the chat is reset)
	UIPage::PageLoader loader;
	int next;								// IntroState: where the intro goes (0 while the page is up)
	UIPage::WinPtr<UIFastTable> table;		// "CharacterTable"
	UIPage::WinPtr<UIScroll> scroll;		// "CharacterScroll"
	UIPage::WinPtr<UITextMsgButton> loadCharacter;
	UIPage::WinPtr<UITextMsgButton> newCharacter;
	UIPage::WinPtr<UITextMsgButton> deleteCharacter;
	UIPage::WinPtr<UITextMsgButton> back;
	UIPage::WinPtr<UITextMsgButton> mainMenu;
	UIPage::WinPtr<Win3D> characterBox;
	UIPage::WinPtr<Win3D> motdBox;
	UIPage::WinPtr<Win3D> serverDetailsBox;
	UIPage::WinPtr<RichTextWin> title;
	UIPage::WinPtr<RichTextWin> serverDetails;
	UIPage::WinPtr<RichTextWin> motd;
	int motdVersion;						// Chat_GetMotdVersion's value the message was shown for
	RenderDisplayList headers[COLUMN_COUNT];	// the columns' headings
	RenderDisplayList titleText;
	RenderDisplayList nameHeading;
	RenderDisplayList descriptionHeading;
	RenderDisplayList passwordText;			// the server has a password
	RenderDisplayList noNewPlayersText;		// shown when the server makes no new accounts
	RenderDisplayList notesHeading;
	RenderDisplayList motdHeading;
	TextRenderContext::Image* sortImage;	// the arrows behind the heading of the column sorted by
	TextRenderContext::Image* sortImageAscending;
	unsigned int sortColumn;
	bool ascending[COLUMN_COUNT];			// by column
	CHARACTER_ID selected;					// the character selected
	bool loading;							// the character chosen is being loaded
	int first;								// the character in the table's first row (the scroll bar's)
	UITableState tableState;
	Vector characterBoxPos;					// where the three boxes are (they slide)
	Vector motdBoxPos;
	Vector serverDetailsBoxPos;
	double time;							// the slide's
	bool closing;
	unsigned int choice;					// 1 load, 2 new, -1 back, -2 the main menu
	bool gone;								// the page has gone to load the character
	bool loadNow;							// (the intro) load it now
};

static PageCharacterSelect& GetPageCharacterSelect()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PageCharacterSelect> pageStorage;
	static PageCharacterSelect& page = pageStorage;
	return page;
}

// ---- The single player character page -------------------------------------------

// An entry of the single player page's lists: a character, the text it is
// listed with and when it was saved.
struct CharacterEntry
{
	CharacterInfo* info;
	std::wstring description;
	std::wstring time;
};

// The saved characters in two lists side by side (what they are and when they
// were saved; one scroll bar moves both), the selected one's money, rank,
// location and ship beside them. Load, delete (after a question) and back to
// the main menu; the page slides out when it closes.
class PageCharacterSelectSingle : public UIPage::MasterWin
{
public:
	enum
	{
		LINES = 20						// the lists' lines
	};

	PageCharacterSelectSingle() : MasterWin(nullptr)
	{
		desc = loader.get_page();
		gone = false;
		loadNow = false;
		next = INTRO_NONE;
		time = 1.0;
		closing = false;
		choice = -1;
	}

	// The children that are static controls (the frames) deleted, then the
	// page's windows.
	void on_close() override
	{
		active = false;
		visible = false;
		CloseChildren(this);
		MasterWin::on_close();
		remove(USER_CANCEL);
		ship = nullptr;
		loadCharacter = nullptr;
		deleteCharacter = nullptr;
		mainMenu = nullptr;
		money = nullptr;
		rank = nullptr;
		location = nullptr;
		scroll = nullptr;
		descriptions = nullptr;
		times = nullptr;
		moneyLabel = nullptr;
		rankLabel = nullptr;
		locationLabel = nullptr;
		shipLabel = nullptr;
		title = nullptr;
	}

	// The windows of the page that are shown while it is in place.
	std::vector<Win3D*> page_windows()
	{
		return { money, rank, location, ship, loadCharacter, deleteCharacter, mainMenu, scroll, descriptions, times,
			moneyLabel, rankLabel, locationLabel, shipLabel, title };
	}

	// "-" in the four value windows.
	void show_none()
	{
		RenderDisplayList none;
		RichText_Read(L"-", 1, none, false);
		for (RichTextWin* window : { ship.window, money.window, rank.window, location.window })
		{
			window->clear();
			window->append(StyleNode(RICHTEXT_LABEL_STYLE));
			window->append(none);
		}
	}

	// A label's text: the infocard in the label style.
	static void set_label(RichTextWin* label, RenderDisplayList& text, unsigned int ids)
	{
		text.nodes.clear();
		RichText_ReadInfocard(ids, text);
		label->clear();
		label->append(StyleNode(RICHTEXT_LABEL_STYLE));
		label->append(RDLRefNode(text));
	}

	// The page's windows; the lists filled with the characters; the labels;
	// no character selected.
	bool setup(Win3D* parent, MsgArg param) override
	{
		MasterWin::setup(parent, 0);
		next = INTRO_NONE;
		ship = find("CharacterShip");
		loadCharacter = find("LoadCharacter");
		deleteCharacter = find("DeleteCharacter");
		mainMenu = find("MainMenu");
		money = find("CharacterMoney");
		rank = find("CharacterRank");
		location = find("CharacterLocation");
		scroll = find("CharScroll");
		descriptions = find("CharSelDesc");
		times = find("CharSelTime");
		moneyLabel = find("MoneyLabel");
		rankLabel = find("RankLabel");
		locationLabel = find("LocationLabel");
		shipLabel = find("ShipLabel");
		title = find("ScreenTitle");
		add(USER_CANCEL);

		scroll->set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_page(LINES);
		scroll->set_step(1.0f);
		loadCharacter->set_outline(false);
		deleteCharacter->set_outline(false);
		mainMenu->set_outline(false);
		asking = false;
		loading = false;
		time = -2.0;
		loginMgr.LoadNewCharacters();
		if (loginMgr.RequestCharacters() == ANSWER_RECEIVED)
			fill();

		ship->clear();
		loadCharacter->show();
		deleteCharacter->show();
		mainMenu->show();
		descriptions->frame = false;
		descriptions->grid = true;
		times->frame = false;
		times->grid = true;
		show(nullptr);
		for (Win3D* window : page_windows())
			window->hide();

		set_label(moneyLabel, moneyText, 1428);
		set_label(rankLabel, rankText, 1516);
		set_label(locationLabel, locationText, 1427);
		set_label(shipLabel, shipText, 1425);
		titleText.nodes.clear();
		RichText_ReadInfocard(1269, titleText);
		title->clear();
		title->append(StyleNode(RICHTEXT_TITLE_STYLE));
		title->append(RDLRefNode(titleText));

		show_none();
		descriptions->lines = LINES;
		times->lines = LINES;
		return true;
	}

	// The scroll bar is there while the characters do not fit the lists.
	void update_scroll()
	{
		if (descriptions->count - LINES < 1)
			scroll->hide();
		else
			scroll->show();
	}

	// A value window's text: the label style and the text.
	static void set_value(RichTextWin* window, const wchar_t* text)
	{
		RenderDisplayList list;
		RichText_ReadText(text, wcslen(text), list, false);
		window->append(StyleNode(RICHTEXT_LABEL_STYLE));
		window->append(list);
	}

	// The selected character's money, rank, ship and system (nullptr: none -
	// a dash in each, and nothing to load or delete).
	void show(CharacterInfo* info)
	{
		if (info == nullptr)
		{
			show_none();
			loadCharacter->active = false;
			deleteCharacter->active = false;
			loadCharacter->enabled = false;
			deleteCharacter->enabled = false;
			return;
		}

		wchar_t text[128];
		swprintf(text, 128, L"%d", info->unknown234);
		money->clear();
		set_value(money, text);

		swprintf(text, 128, L"%d", info->unknown270);
		rank->clear();
		set_value(rank, text);

		ship->clear();
		if (info->unknown230 != 0)
		{
			const Archetype::Ship* arch = Archetype::GetShip(info->unknown230);
			if (arch != nullptr)
			{
				wchar_t name[128];
				if (!LoadResourceString(resourceModule, arch->idsName, name, 128))
					name[0] = 0;
				set_value(ship, name);
			}
		}

		const Universe::ISystem* system = Universe::get_system(info->unknown260);
		location->clear();
		if (system != nullptr)
		{
			WString name;
			AssignResource(name, system->get_name());
			set_value(location, name);
		}

		loadCharacter->active = true;
		deleteCharacter->active = true;
		loadCharacter->enabled = true;
		deleteCharacter->enabled = true;
	}

	// The page starts to slide out (its windows hidden, the three frames
	// shown); `choice` tells where to go when it has gone.
	void close(int choice)
	{
		for (Win3D* window : page_windows())
			window->hide();
		for (Win3D* frame : frames)
			frame->show();
		descriptions->selectable = false;
		times->selectable = false;
		loadCharacter->enabled = false;
		deleteCharacter->enabled = false;
		mainMenu->enabled = false;
		this->choice = choice;
		closing = true;
		time = 0.0;
		InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
	}

	// The lists and the buttons dead while "delete this character?" is up, or
	// working again.
	void set_asking(bool value)
	{
		asking = value;
		for (Win3D* window : { static_cast<Win3D*>(scroll), static_cast<Win3D*>(descriptions),
			static_cast<Win3D*>(times), static_cast<Win3D*>(mainMenu), static_cast<Win3D*>(loadCharacter),
			static_cast<Win3D*>(deleteCharacter) })
		{
			window->active = !value;
		}
		mainMenu->enabled = !value;
		loadCharacter->enabled = !value;
		deleteCharacter->enabled = !value;
	}

	CharacterInfo* selected_character()
	{
		return reinterpret_cast<CharacterInfo*>(descriptions->get_value(descriptions->selected));
	}

	// The buttons (load and main menu close the page; delete asks first,
	// then - the answer comes as CONFIRM_ANSWERED and is sent on as the
	// button again - deletes the selected character), a click or double
	// click in a list, the scroll bar.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command == TEXTMSGBUTTON_CLICKED)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
			switch (arg1)
			{
			case PAGE_BUTTON_LOAD:
				if (!closing)
					close(1);
				return true;

			case PAGE_BUTTON_DELETE:
				if (asking)
				{
					set_asking(false);
					if (descriptions->selected != -1)
					{
						const CHARACTER_ID id = selected_character()->id;
						delete_character(id);
					}
				}
				else
				{
					set_asking(true);
					if (descriptions->selected != -1)
						LoadSave_ConfirmDelete(this, LoadSave_GetDescription(selected_character()), nullptr);
				}
				return true;

			case TEXTMSGBUTTON_BACK:
				if (!closing)
					close(0);
				return true;

			case PAGE_BUTTON_CANCELLED:
				if (asking)
					set_asking(false);
				return false;
			}
			return false;
		}

		switch (command)
		{
		case LISTBOX_CLICKED:
			descriptions->set_selected(static_cast<int>(arg2));
			times->set_selected(static_cast<int>(arg2));
			show(reinterpret_cast<CharacterInfo*>(descriptions->get_value(static_cast<int>(arg2))));
			return false;

		case CONFIRM_ANSWERED:
			if (arg1 == 0)
				handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_CANCELLED, 0);
			else if (arg1 == 1)
				handle_command(TEXTMSGBUTTON_CLICKED, PAGE_BUTTON_DELETE, 0);
			return true;

		case LISTBOX_DOUBLECLICKED:
			if (descriptions->selected != -1 && !closing)
				close(1);
			return true;

		case SCROLL_MOVED:
			descriptions->top = static_cast<int>(scroll->get_pos());
			times->top = static_cast<int>(scroll->get_pos());
			return true;
		}
		return false;
	}

	// The character deleted; the lists filled again.
	void delete_character(const CHARACTER_ID& id)
	{
		entries.clear();
		descriptions->count = 0;
		times->count = 0;
		scroll->set_range(0.0f, 0.0f);
		int result = loginMgr.DestroyCharacter(id);
		if (result == ANSWER_RECEIVED)
		{
			descriptions->set_selected(-1);
			times->set_selected(-1);
			float first;
			float last;
			scroll->get_range(first, last);
			scroll->set_range(first, last - 1.0f);
			show(nullptr);
		}
		else if (result == ANSWER_CANCELLED)
		{
			next = INTRO_SERVERS;
		}
		else
		{
			NN_GeneralDialogs_ShowError(1851, false, nullptr);
			time = -2.0;
			loginMgr.LoadNewCharacters();
			result = loginMgr.RequestCharacters();
			if (result != ANSWER_RECEIVED)
			{
				if (result != ANSWER_CANCELLED)
					NN_GeneralDialogs_ShowError(1852, false, nullptr);
				next = INTRO_SERVERS;
			}
		}
		fill();
	}

	// The two lists filled with the characters (not the new game's).
	void fill()
	{
		descriptions->count = 0;
		times->count = 0;
		scroll->set_page(LINES);
		scroll->set_step(1.0f);
		scroll->show();

		int shown = 0;
		const unsigned int count = loginMgr.GetCharacterCount();
		entries.clear();
		entries.reserve(count);
		for (unsigned int i = 0; i < count; i++)
		{
			CharacterInfo* info = loginMgr.GetCharacter(i);
			if (info == nullptr || info->unknown200)
				continue;

			CharacterEntry entry;
			entry.info = info;
			entry.description = reinterpret_cast<const wchar_t*>(LoadSave_GetDescription(info));
			entry.time = reinterpret_cast<const wchar_t*>(
				filetime_to_wstring(*reinterpret_cast<const FILETIME*>(&info->unknown228)));
			entries.push_back(entry);
			const CharacterEntry& last = entries.back();
			const intptr_t value = reinterpret_cast<intptr_t>(last.info);
			descriptions->add(last.description.c_str(), value);
			times->add(last.time.c_str(), value);
			shown++;
		}

		scroll->set_range(0.0f, static_cast<float>(shown));
		scroll->set_page(LINES);
		scroll->set_step(1.0f);
		scroll->set_pos(0.0f);
		update_scroll();
		descriptions->top = static_cast<int>(scroll->get_pos());
		times->top = static_cast<int>(scroll->get_pos());
	}

	// The page's windows shown (the scroll bar when it is needed).
	void show_windows()
	{
		for (Win3D* window : page_windows())
		{
			if (window != scroll)
				window->show();
		}
		update_scroll();
	}

	// The three frames where the slide's time puts them: one after the other
	// from the left.
	void slide()
	{
		for (int i = 0; i < 3; i++)
		{
			const double x = (2 - i) * 0.1 + time;
			frames[i]->move_to(Vector(x > 0.0 ? 0.0f : static_cast<float>(x), 0.0f, 0.0f));
		}
	}

	// The two boxes where the slide's time (below 0) puts them.
	void slide_boxes()
	{
		bigBox->move_to(Vector(static_cast<float>(time * -1.5), 0.0f, 0.0f));
		smallBox->move_to(Vector(0.0f, static_cast<float>(time), 0.0f));
	}

	// Every frame: the line under the mouse marked in both lists; the slide
	// in, and out once the page was closed; the character chosen is loaded a
	// frame after the page has gone (when the intro sets loadNow).
	void update() override
	{
		Win3D::update();

		int over = -1;
		if (descriptions->mouseOver != -1)
			over = descriptions->mouseOver;
		if (times->mouseOver != -1)
			over = times->mouseOver;
		descriptions->set_blink_line(over);
		times->set_blink_line(over);

		if (time < 1.0 && !closing)
		{
			SlideIn(time, 1.3);
			slide();
			if (time > 0.0)
			{
				bigBox->move_to(Vector(0.0f, 0.0f, 0.0f));
				smallBox->move_to(Vector(0.0f, 0.0f, 0.0f));
				show_windows();
				for (Win3D* frame : frames)
					frame->hide();
				time = 2.0;
			}
			else
			{
				slide_boxes();
			}
			if (time > -0.5 && time < -0.1)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
		else if (closing)
		{
			time -= Timing_GetDelta() * 1.5;
			slide();
			if (time < -0.5)
			{
				for (Win3D* frame : frames)
					frame->hide();
				closing = false;
				if (choice == 1)
					gone = true;
				else
					next = INTRO_MENU;
				time = -2.0;
			}
			else
			{
				slide_boxes();
			}
		}

		if (loadNow)
		{
			loadNow = false;
			gone = false;
			if (!loading)
			{
				LoadingScreen_SetClear(true);
				LoadingScreen_Show();
				CharacterInfo* info = selected_character();
				if (info != nullptr)
				{
					loading = true;
					character = info->id;
					next = INTRO_START_GAME;
				}
			}
		}
	}

	// Cancel leaves the page.
	bool handle(int event) override
	{
		if (event == USER_CANCEL && !closing)
		{
			next = INTRO_MENU;
			return true;
		}
		return MasterWin::handle(event);
	}

	// The page's frames made and the page loaded from file (false: it could
	// not be).
	bool load(const char* file)
	{
		static const char FRAME_MODEL[] = "Interface\\NeuroNet\\Inventory\\FRONT_button.cmp";
		frames[0] = CreateFrame(this, "bImg", FRAME_MODEL, Vector(-0.348f, 0.195f, -1.0f));
		frames[1] = CreateFrame(this, "bImg", FRAME_MODEL, Vector(-0.349f, 0.1105f, -1.0f));
		frames[2] = CreateFrame(this, "bImg", FRAME_MODEL, Vector(-0.349f, 0.03f, -1.0f));
		bigBox = CreateFrame(this, "bigBox", "Interface\\NeuroNet\\Inventory\\FRONT_shortoptions_box.cmp",
			Vector(0.02f, -0.02f, -0.98f));
		smallBox = CreateFrame(this, "smallBox", "Interface\\LoadSave\\FRONT_infowindow.cmp",
			Vector(-0.35f, -0.197f, -1.0f));
		return loader.load(file);
	}

	UIPage::PageLoader loader;
	int next;								// IntroState: where the intro goes (0 while the page is up)
	UIPage::WinPtr<RichTextWin> money;		// "CharacterMoney"
	UIPage::WinPtr<RichTextWin> rank;		// "CharacterRank"
	UIPage::WinPtr<RichTextWin> location;	// "CharacterLocation"
	UIPage::WinPtr<RichTextWin> ship;		// "CharacterShip"
	UIPage::WinPtr<UITextMsgButton> loadCharacter;
	UIPage::WinPtr<UITextMsgButton> deleteCharacter;
	UIPage::WinPtr<UITextMsgButton> mainMenu;
	UIPage::WinPtr<UIScroll> scroll;		// "CharScroll"
	UIPage::WinPtr<UIListBox> descriptions;	// "CharSelDesc"
	UIPage::WinPtr<UIListBox> times;		// "CharSelTime"
	UIPage::WinPtr<RichTextWin> moneyLabel;
	UIPage::WinPtr<RichTextWin> rankLabel;
	UIPage::WinPtr<RichTextWin> locationLabel;
	UIPage::WinPtr<RichTextWin> shipLabel;
	UIPage::WinPtr<RichTextWin> title;		// "ScreenTitle"
	StaticControl* frames[3];				// frames that slide (shown only while the page slides)
	StaticControl* bigBox;					// slides in from the right
	StaticControl* smallBox;				// slides in from below
	double time;							// the slide's
	bool closing;
	int choice;								// 1: load the character, 0: the main menu
	CHARACTER_ID character;					// the character to load
	bool asking;							// "delete this character?" is up
	bool loading;							// the character chosen is being loaded
	RenderDisplayList moneyText;			// the labels' infocards
	RenderDisplayList rankText;
	RenderDisplayList locationText;
	RenderDisplayList shipText;
	RenderDisplayList titleText;
	std::vector<CharacterEntry> entries;
	bool gone;								// the page has gone to load the character
	bool loadNow;							// (the intro) load it now
};

static PageCharacterSelectSingle& GetPageCharacterSelectSingle()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PageCharacterSelectSingle> pageStorage;
	static PageCharacterSelectSingle& page = pageStorage;
	return page;
}

// ---- The multiplayer server page ---------------------------------------------------

// What the server page's own buttons send.
enum
{
	SERVER_BUTTON_FILTER	= 1002,
	SERVER_BUTTON_BACK		= 1001,
	SERVER_BUTTON_REFRESH	= 1003
};

// The server table's columns: the headings' infocards, the tool tips'
// strings, and where the columns start until the player has moved them.
static const unsigned int serverHeadings[] = { 1863, 1861, 1862, 1864, 1865, 1866, 1867, 1868 };
static const unsigned int serverTips[] = { 2752, 2750, 2751, 2753, 2754, 2755, 2756, 2757 };
static const float serverColumns[] =
	{ 0.0f, 0.371596f, 0.553895f, 0.664526f, 0.756824f, 0.875789f, 0.992122f, 1.06442f };

// The servers the list server or the local network knows in a table that can
// be sorted by any of its eight columns and filtered, the selected server's
// details, the game's version. Connect logs in to the selected server (asking
// for its password when it has one).
class PageServerSelect : public UIPage::MasterWin
{
public:
	// What a row of the table keeps: its server.
	class ServerRowData : public UIFastTable::RefCounter
	{
	public:
		explicit ServerRowData(const ServerInfo& server) : server(server)
		{
		}

		ServerInfo server;
	};

	enum
	{
		COLUMN_NAME,
		COLUMN_ADDRESS,
		COLUMN_LOGIN,			// the player has logged in there
		COLUMN_PING,
		COLUMN_PLAYERS,
		COLUMN_VERSION,
		COLUMN_LAN,
		COLUMN_MARKS,			// a password, player killing
		COLUMN_COUNT
	};

	// No server selected (selected).
	static constexpr unsigned int NO_SERVER = 0xFFFFFFFF;

	PageServerSelect() : MasterWin(nullptr)
	{
		desc = loader.get_page();
		next = INTRO_NONE;
		first = 0;
		listRequested = false;
		listStatus = IGunConnection::STATUS_LOST;
		sortColumn = COLUMN_LOGIN;
		selected = NO_SERVER;
		for (int i = 0; i < COLUMN_COUNT; i++)
			ascending[i] = true;
		version = nullptr;
	}

	// The table's rows and columns kept for the next time; the images and
	// the version's text freed.
	void on_close() override
	{
		remove(USER_CANCEL);
		if (table)
		{
			table->get_state(tableState);
			SaveTableState(tableState, "ServerTable");
			for (TextRenderContext::Image* image : { sortImage, sortImageAscending, locked, skull, grayLocked, graySkull,
				blueLocked, blueSkull })
			{
				table->get_context().destroy_image(image);
			}
		}
		MasterWin::on_close();
		delete version;
		version = nullptr;
		connect = nullptr;
		mainMenu = nullptr;
		setFilter = nullptr;
		table = nullptr;
		scroll = nullptr;
		serverDetails = nullptr;
		listServerStatus = nullptr;
		refresh = nullptr;
		title = nullptr;
		serverInfoBox = nullptr;
		serverSelectBox = nullptr;
		subtitle = nullptr;
		legend = nullptr;
		Mouse_SetCursor("Arrow", true);
	}

	// An infocard (with a style in front of it, unless 0) as a display list.
	static void read_text(RenderDisplayList& list, unsigned int ids, unsigned short style)
	{
		list.nodes.clear();
		if (style != 0)
			list.nodes.push_back(RDLNodePtr(StyleNode(style)));
		ReadInfocard(ids, list);
	}

	// The page's windows; the version's text; the images; the texts; the
	// table's headings and state, its rows empty; the list server's state;
	// the legend.
	bool setup(Win3D* parent, MsgArg param) override
	{
		if (!MasterWin::setup(parent, 0))
			return false;
		listRequested = false;
		listStatus = IGunConnection::STATUS_LOST;
		filter.minVersion = clientVersion;
		filter.maxVersion = clientVersion;
		selected = NO_SERVER;
		next = INTRO_NONE;
		connect = find("Connect");
		mainMenu = find("MainMenu");
		setFilter = find("SetFilter");
		table = find("ServerTable");
		scroll = find("ServerScroll");
		serverDetails = find("ServerDetails");
		listServerStatus = find("ListServerStatus");
		refresh = find("Refresh");
		title = find("Title");
		serverInfoBox = find("ServerInfoBox");
		serverSelectBox = find("ServerSelectBox");
		subtitle = find("SubTitle");
		legend = find("Legend");

		version = static_cast<TextControl*>(Win3D_CreateWindow("Version", "TextControl", this, 0));
		if (version != nullptr)
		{
			const float height = static_cast<unsigned int>(Font::FindFont("Normal")->get_height()) * 0.002f;
			version->init("Normal", Vector(0.32f, -0.35f, -1.0f), nullptr, 0.25f, height, 1.0f, 0, 1, 0, false);
			wchar_t format[256];
			LoadResourceString(resourceModule, 1271, format, 256);
			wchar_t text[256];
			swprintf(text, 256, format, HIBYTE(HIWORD(clientVersion)), HIWORD(clientVersion) & 0xFF);
			version->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(text), 0);
			version->hide();
		}
		add(USER_CANCEL);

		sortImage = table->get_context().create_image("interface\\intro\\images\\uppip.bmp");
		sortImageAscending = table->get_context().create_image("interface\\intro\\images\\DownPip.bmp");
		locked = table->get_context().create_image("interface\\intro\\images\\Locked.bmp");
		skull = table->get_context().create_image("interface\\intro\\images\\Skull.bmp");
		grayLocked = table->get_context().create_image("interface\\intro\\images\\GrayLocked.bmp");
		graySkull = table->get_context().create_image("interface\\intro\\images\\GraySkull.bmp");
		blueLocked = table->get_context().create_image("interface\\intro\\images\\BlueLocked.bmp");
		blueSkull = table->get_context().create_image("interface\\intro\\images\\BlueSkull.bmp");
		connect->get_tool_tip()->ids = 2759;
		mainMenu->get_tool_tip()->ids = 2758;
		setFilter->get_tool_tip()->ids = 2800;
		serverDetails->get_tool_tip()->ids = 2760;
		listServerStatus->get_tool_tip()->ids = 2782;
		refresh->get_tool_tip()->ids = 2761;
		table->set_tip_mode(UIFastTable::TIP_CELL);

		yesText.nodes.clear();
		RichText_ReadInfocard(1831, yesText);
		noText.nodes.clear();
		RichText_ReadInfocard(1832, noText);
		pingNotAsked = TextList(L"????");
		pingNoAnswer = TextList(L"--");
		detailsHeading.nodes.clear();
		RichText_ReadInfocard(1860, detailsHeading);
		passwordText.nodes.clear();
		RichText_ReadInfocard(1872, passwordText);
		noNewPlayersText.nodes.clear();
		RichText_ReadInfocard(1871, noNewPlayersText);
		read_text(notesHeading, 0x6007C, 0);
		read_text(subtitleText, 0x6007D, RICHTEXT_SUBTITLE_STYLE);
		read_text(titleText, 0x60072, RICHTEXT_TITLE_STYLE);
		read_text(statusIdleText, 0x60058, RICHTEXT_ROW_INACTIVE_STYLE);
		read_text(statusBusyText, 0x60057, RICHTEXT_ROW_INACTIVE_STYLE);
		read_text(statusConnectedText, 0x60055, RICHTEXT_TEXT_STYLE);
		read_text(legendSkullText, 0x6007B, 0);
		read_text(legendLockedText, 0x6007A, 0);
		read_text(lanText, 0x601EF, STYLE_DIALOG);
		read_text(internetText, 0x601EE, STYLE_DIALOG);

		for (int i = 0; i < COLUMN_COUNT; i++)
		{
			headers[i].nodes.clear();
			RichText_ReadInfocard(serverHeadings[i], headers[i]);
			ToolTipInfo* tip = table->get_cell_tip(0, i);
			if (tip != nullptr)
				tip->ids = serverTips[i];
		}
		table->set_line_color(colorLightBlueAlpha);
		table->set_grab_distance(0.004f);
		table->set_resizable(false, true);
		table->set_single_line(true);
		table->set_header_rows(1);
		table->set_border(false, false, false, true);
		table->set_selection_bar(false);
		table->set_margins(2, 2);
		scroll->set_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_hot_colors(colorLightBlueAlpha, colorLightBlueAlpha);
		scroll->set_range(0.0f, static_cast<float>(table->get_row_count() - 1));
		scroll->set_page(static_cast<float>(table->get_row_count() - 1));
		scroll->set_step(1.0f);
		scroll->set_pos(0.0f);
		scroll->hide();
		serverDetails->set_auto_scroll_bar(true);

		if (!LoadTableState(tableState, "ServerTable"))
		{
			table->get_state(tableState);
			for (int i = 0; i < COLUMN_COUNT; i++)
				tableState.columns[i] = serverColumns[i];
		}
		table->set_state(tableState);
		show_headings();

		title->clear();
		title->append(JustifyNode(JUSTIFY_CENTER));
		title->append(RDLRefNode(titleText));
		subtitle->clear();
		subtitle->append(JustifyNode(JUSTIFY_LEFT));
		subtitle->append(RDLRefNode(subtitleText));
		subtitle->append(ParagraphNode());
		subtitle->append(useListServer ? internetText : lanText);
		refresh->enabled = true;
		clear_rows();
		listServerStatus->set_vertical_align(RICHTEXT_ALIGN_CENTER);
		show_status();

		legend->clear();
		legend->append(StyleNode(RICHTEXT_BODY_STYLE));
		legend->append(JustifyNode(JUSTIFY_CENTER));
		legend->append(ImageNode(blueLocked));
		legend->append(RDLRefNode(legendLockedText));
		legend->append(TextNode(reinterpret_cast<const unsigned short*>(L"                "), -1));
		legend->append(ImageNode(blueSkull));
		legend->append(RDLRefNode(legendSkullText));

		time = -1.5;
		closing = false;
		choice = 0;
		hide_windows();
		freeze_buttons(true);
		serverInfoBoxPos = serverInfoBox->transform.translation;
		serverSelectBoxPos = serverSelectBox->transform.translation;
		clear_details();
		return true;
	}

	void set_cell(unsigned int row, unsigned int column, const RenderDisplayList* list, bool active, bool isSelected)
	{
		SetTableCell(table, row, column, list, active, isSelected, sortColumn, ascending[column], sortImage,
			sortImageAscending);
	}

	// The table's first row: the columns' headings.
	void show_headings()
	{
		if (table->columns.size() == COLUMN_COUNT)
		{
			for (unsigned int column = 0; column < COLUMN_COUNT; column++)
				set_cell(0, column, &headers[column], false, false);
			table->get_row(0)->highlight = false;
		}
	}

	void freeze_buttons(bool frozen)
	{
		connect->set_frozen(frozen);
		mainMenu->set_frozen(frozen);
		setFilter->set_frozen(frozen);
		refresh->set_frozen(frozen);
	}

	void hide_windows()
	{
		table->hide();
		scroll->hide();
		legend->hide();
		serverDetails->hide();
		title->hide();
		subtitle->hide();
		listServerStatus->hide();
	}

	// Every row below the headings empty and dead.
	void clear_rows()
	{
		const int rows = table->get_row_count();
		for (int row = 1; row < rows; row++)
		{
			clear_row(row);
			table->get_row(row)->selectable = false;
			table->get_row(row)->highlight = false;
		}
		clear_details();
	}

	// No server's details: the heading only.
	void clear_details()
	{
		serverDetails->clear();
		serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		serverDetails->append(RDLRefNode(detailsHeading));
		serverDetails->append(ParagraphNode());
	}

	// The windows where the slide's time puts them.
	void slide()
	{
		const Vector right(static_cast<float>(time), 0.0f, 0.0f);
		const Vector left(static_cast<float>(-time), 0.0f, 0.0f);
		SetOffset(mainMenu, right);
		SetOffset(setFilter, right);
		SetOffset(connect, left);
		SetOffset(refresh, left);
		serverInfoBox->move_to(serverInfoBoxPos + left);
		serverSelectBox->move_to(serverSelectBoxPos + right);
	}

	// Every frame: while the page is up, the servers found meanwhile, the
	// list server's state, and connect only with a server selected; the
	// slide in, and out once the page is closed (then `choice` tells where to
	// go).
	void update() override
	{
		if (!listRequested)
			listRequested = loginMgr.RequestServerList();

		if (!(time <= 1.0 && !closing) && !(closing && choice != 0))
			update_list();

		if (time <= 1.0 && !closing)
		{
			SlideIn(time, 1.5);
			if (time <= 0.0)
			{
				slide();
			}
			else
			{
				const Vector none(0.0f, 0.0f, 0.0f);
				SetOffset(mainMenu, none);
				SetOffset(setFilter, none);
				SetOffset(connect, none);
				SetOffset(refresh, none);
				serverInfoBox->move_to(serverInfoBoxPos);
				serverSelectBox->move_to(serverSelectBoxPos);
				table->show();
				legend->show();
				serverDetails->show();
				title->show();
				subtitle->show();
				listServerStatus->show();
				version->show();
				freeze_buttons(false);
				set_tips(true);
				time = 2.0;
			}
			if (time > -0.8 && time < -0.1)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
		if (closing && choice != 0)
		{
			time -= Timing_GetDelta() * 1.5;
			slide();
			if (time <= -1.5)
			{
				mainMenu->hide();
				setFilter->hide();
				connect->hide();
				refresh->hide();
				serverInfoBox->hide();
				serverSelectBox->hide();
				version->hide();
				if (choice == static_cast<unsigned int>(-1))
				{
					next = INTRO_MENU;
				}
				else if (choice == 1)
				{
					next = INTRO_LOGIN;
					LoadingScreen_Show();
				}
				closing = false;
			}
		}

		Win3D::update();
	}

	// What the list server is doing, in the status line.
	void show_status()
	{
		refresh->enabled = true;
		listServerStatus->clear();
		listServerStatus->append(JustifyNode(JUSTIFY_RIGHT));
		switch (listStatus)
		{
		case IGunConnection::STATUS_CONNECTING:
		case IGunConnection::STATUS_FAILED:
			listServerStatus->append(RDLRefNode(statusBusyText));
			break;
		case IGunConnection::STATUS_CONNECTED:
			listServerStatus->append(RDLRefNode(statusConnectedText));
			break;
		default:
			listServerStatus->append(RDLRefNode(statusIdleText));
			break;
		}
	}

	// The table filled with the servers that pass the filter, sorted, from
	// the scroll bar's position on.
	void fill()
	{
		std::vector<ServerInfo*> servers;
		ServerCompare compare = nullptr;
		if (sortColumn < COLUMN_COUNT)
			compare = ascending[sortColumn] ? serverLess[sortColumn] : serverGreater[sortColumn];
		loginMgr.GetServerList(servers, compare, &filter);
		table->clear_selection();
		const int count = servers.size();
		const int rows = table->get_row_count();
		scroll->set_range(0.0f, static_cast<float>(count));
		const int page = rows - 1;
		scroll->set_page(static_cast<float>(page));
		scroll->set_step(1.0f);
		first = static_cast<int>(scroll->get_pos());
		if (count > page && !closing)
			scroll->show();
		else
			scroll->hide();

		int row = 1;
		for (int i = first; i < count && row < rows; i++, row++)
		{
			set_row(row, servers[i]);
			if (servers[i]->id == selected)
				table->select(row);
		}
		for (; row < rows; row++)
		{
			clear_row(row);
			table->get_row(row)->selectable = false;
			table->get_row(row)->highlight = false;
		}
	}

	// A cell of a server's row that is one text.
	void set_text(unsigned int row, unsigned int column, const wchar_t* text, bool active, bool isSelected)
	{
		const RenderDisplayList list = TextList(text);
		set_cell(row, column, &list, active, isSelected);
	}

	// A cell that refers to a text of the page.
	void set_ref(unsigned int row, unsigned int column, RenderDisplayList& text, bool active, bool isSelected)
	{
		RenderDisplayList list;
		list.nodes.push_back(RDLNodePtr(RDLRefNode(text)));
		set_cell(row, column, &list, active, isSelected);
	}

	// A row of the table for a server: its name, address, ping ("????" not
	// asked yet, "--" no answer), players, version (red when it is not the
	// game's), whether the player logged in there and the marks of a
	// password and of player killing; the rows of servers of another version
	// are dead. The row keeps a copy of the server.
	void set_row(unsigned int row, const ServerInfo* server)
	{
		const bool active = server->version == clientVersion;
		const bool isSelected = server->id == selected;
		set_text(row, COLUMN_ADDRESS, server->address.c_str(), active, isSelected);

		if (server->ping == ServerInfo::PING_NOT_ASKED)
			set_ref(row, COLUMN_PING, pingNotAsked, active, isSelected);
		else if (server->ping == ServerInfo::PING_NO_ANSWER)
			set_ref(row, COLUMN_PING, pingNoAnswer, active, isSelected);
		else
			set_text(row, COLUMN_PING, std::to_wstring(server->ping).c_str(), active, isSelected);

		set_cell(row, COLUMN_LOGIN, loginMgr.HasLogin(server) ? &yesText : &noText, active, isSelected);
		set_text(row, COLUMN_NAME, server->name.c_str(), active, isSelected);
		set_text(row, COLUMN_PLAYERS,
			(std::to_wstring(server->players) + L"/" + std::to_wstring(server->maxPlayers)).c_str(), active, isSelected);

		{
			const std::wstring text = std::to_wstring(HIBYTE(HIWORD(server->version))) + L"." +
				std::to_wstring(HIWORD(server->version) & 0xFF);
			RenderDisplayList list;
			if (server->version != clientVersion)
			{
				const TextRenderAttributes red(false, false, false, 0, 0x1D1DBF);
				list.nodes.push_back(RDLNodePtr(TRANode(red, 0xFFFFFF00, 0)));
			}
			list.nodes.push_back(RDLNodePtr(TextNode(reinterpret_cast<const unsigned short*>(text.c_str()), -1)));
			set_cell(row, COLUMN_VERSION, &list, active, isSelected);
		}

		set_cell(row, COLUMN_LAN, server->lan ? &yesText : &noText, active, isSelected);

		{
			RenderDisplayList marks;
			if (server->password)
				marks.nodes.push_back(RDLNodePtr(ImageNode(isSelected ? locked : active ? blueLocked : grayLocked)));
			if (server->allowPvp)
				marks.nodes.push_back(RDLNodePtr(ImageNode(isSelected ? skull : active ? blueSkull : graySkull)));
			set_cell(row, COLUMN_MARKS, &marks, active, isSelected);
		}

		UIFastTable::Row* rowInfo = table->get_row(row);
		rowInfo->selectable = active;
		rowInfo->highlight = active;
		ServerRowData* data = new ServerRowData(*server);
		rowInfo->data = data;
		data->release();
	}

	ServerRowData* row_data(unsigned int row)
	{
		return static_cast<ServerRowData*>(table->get_row(row)->data.ptr);
	}

	// The table and the details empty, the servers asked for again.
	void refresh_servers()
	{
		const int rows = table->get_row_count();
		for (int row = 1; row < rows; row++)
		{
			clear_row(row);
			table->get_row(row)->selectable = false;
			table->get_row(row)->highlight = false;
		}
		clear_details();
		serverDetails->set_scroll(0, 0);
		loginMgr.ResetServerLists();
		loginMgr.RequestServerList();
	}

	// A connection to the server to connect to: the selected row's, else the
	// one selected before the table was filled again. Returns whether there
	// was a server (connected: whether its login worked).
	bool connect_selected(bool& connected)
	{
		unsigned int row;
		if (table->get_selection(row))
		{
			ServerRowData* data = row_data(row);
			if (data == nullptr)
				return false;
			connected = connect_to(&data->server);
			return true;
		}
		if (selected == NO_SERVER)
			return false;
		const ServerInfo* server = loginMgr.FindServer(selected);
		if (server == nullptr)
			return false;
		connected = connect_to(server);
		return true;
	}

	// The buttons (the filter's dialog, back, refresh, connect), a click on
	// a heading (sorts by that column, again: the other way round), the
	// table's selection, a double click (connects), the scroll bar.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command == TEXTMSGBUTTON_CLICKED)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
			switch (arg1)
			{
			case SERVER_BUTTON_FILTER:
				set_tips(false);
				// As shipped: a filter dialog that fails ends the program.
				if (!ServerFilterDialog_Run(this, &filter))
					exit(0);
				set_tips(true);
				fill();
				return false;

			case SERVER_BUTTON_BACK:
				close();
				choice = static_cast<unsigned int>(-1);
				return false;

			case SERVER_BUTTON_REFRESH:
				if (loginMgr.listPage == 0)
					refresh_servers();
				return false;

			case PAGE_BUTTON_LOAD:
			{
				bool connected = false;
				if (connect_selected(connected) && connected)
				{
					close();
					choice = 1;
				}
				return true;
			}
			}
			return false;
		}

		switch (command)
		{
		case TABLE_CLICKED:
			if (arg1 == reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
			{
				// The row in the high word, the column in the low one.
				const unsigned int column = arg2 & 0xFFFF;
				if ((arg2 & 0xFFFF0000) == 0 && column < COLUMN_COUNT)
				{
					if (column == sortColumn)
						ascending[sortColumn] = !ascending[sortColumn];
					else
						sortColumn = column;
					for (unsigned int i = 0; i < COLUMN_COUNT; i++)
						set_cell(0, i, &headers[i], false, false);
					table->get_row(0)->highlight = false;
					fill();
					return true;
				}
			}
			break;

		case TABLE_SELECTED:
			if (arg1 == reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
			{
				clear_details();
				const unsigned int old = selected;
				selected = NO_SERVER;
				unsigned int row;
				if (table->get_selection(row))
				{
					ServerRowData* data = row_data(row);
					if (data != nullptr)
					{
						show_details(&data->server, data->server.id != old);
						selected = data->server.id;
						set_row(row, &data->server);
						refresh_row(old);
					}
				}
				return true;
			}
			break;

		case TABLE_DOUBLECLICKED:
			if (arg1 == reinterpret_cast<MsgArg>(static_cast<UIFastTable*>(table)))
			{
				bool connected = false;
				if (connect_selected(connected) && connected)
				{
					close();
					choice = 1;
				}
				return true;
			}
			break;

		case PAGE_BUTTON_CANCELLED:
			next = INTRO_MENU;
			Mouse_SetCursor("Arrow", true);
			return true;

		case SCROLL_MOVED:
			fill();
			return true;
		}
		return false;
	}

	// The row of the server of the id shown again.
	void refresh_row(unsigned int id)
	{
		for (unsigned int r = 1; r < table->get_row_count(); r++)
		{
			ServerRowData* data = row_data(r);
			if (data != nullptr && data->server.id == id)
			{
				set_row(r, &data->server);
				break;
			}
		}
	}

	// A row without text and server.
	void clear_row(unsigned int row)
	{
		for (unsigned int column = 0; column < table->get_column_count(); column++)
			table->clear_cell(row, column);
		UIFastTable::Row* rowInfo = table->get_row(row);
		if (rowInfo != nullptr)
			rowInfo->data = nullptr;
	}

	// The selected server's description, and what it says about itself
	// (changed: another server than before - the text starts at its top
	// again).
	void show_details(const ServerInfo* server, bool changed)
	{
		serverDetails->clear();
		if (changed)
		{
			int x;
			int y;
			serverDetails->get_scroll(&x, &y);
			serverDetails->set_scroll(x, 0);
		}
		serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
		serverDetails->append(RDLRefNode(detailsHeading));
		serverDetails->append(ParagraphNode());
		serverDetails->append(StyleNode(RICHTEXT_BODY_STYLE));
		RenderDisplayList description;
		RichText_ReadText(server->description.c_str(), server->description.length(), description, false);
		serverDetails->append(description);
		serverDetails->append(ParagraphNode());
		if (!server->allowNewPlayers || server->password)
		{
			serverDetails->append(StyleNode(RICHTEXT_CENTERED_HEADING_STYLE));
			serverDetails->append(RDLRefNode(notesHeading));
			serverDetails->append(ParagraphNode());
			serverDetails->append(StyleNode(RICHTEXT_BODY_STYLE));
			if (!server->allowNewPlayers)
			{
				serverDetails->append(RDLRefNode(noNewPlayersText));
				serverDetails->append(ParagraphNode());
			}
			if (server->password)
			{
				serverDetails->append(RDLRefNode(passwordText));
				serverDetails->append(ParagraphNode());
			}
		}
	}

	// While the page is up: the servers found meanwhile, the list server's
	// state, and connect only with a server selected.
	void update_list()
	{
		if (loginMgr.UpdateServerLists())
			fill();
		const int status = loginMgr.GetListServerStatus();
		if (status != listStatus)
		{
			listStatus = status;
			show_status();
		}
		unsigned int row;
		const bool any = table->get_selection(row) || selected != NO_SERVER;
		connect->active = any;
		connect->enabled = any;
	}

	// The windows' tool tips on or off (the legend has none).
	void set_tips(bool value)
	{
		table->set_has_tip(value);
		connect->set_has_tip(value);
		mainMenu->set_has_tip(value);
		setFilter->set_has_tip(value);
		serverDetails->set_has_tip(value);
		legend->set_has_tip(false);
		refresh->set_has_tip(value);
		listServerStatus->set_has_tip(value);
	}

	// The page starts to slide out.
	void close()
	{
		closing = true;
		time = 0.0;
		hide_windows();
		version->hide();
		connect->enabled = false;
		mainMenu->enabled = false;
		setFilter->enabled = false;
		refresh->enabled = false;
		freeze_buttons(true);
		InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		set_tips(false);
	}

	// The server to log in to (its password asked for first when it has
	// one); false: not connected.
	bool connect_to(const ServerInfo* server)
	{
		if (!loginMgr.SetServer(server))
		{
			GENERAL_ERROR("Internal error: invalid server data.\n");
			return false;
		}

		std::wstring password;
		if (server->password && !NN_GeneralDialogs_PromptText(0x60071, &password, false, 3400))
		{
			GENERAL_NOTICE("Password cancelled.\n");
			return false;
		}
		loginMgr.serverPassword = password;
		if (ListServer_Join(clientConfig.ini_file))
			return true;
		loginMgr.OpenListServer();
		GENERAL_NOTICE("Failed to connect to the server.\n");
		return false;
	}

	// Cancel leaves the page.
	bool handle(int event) override
	{
		if (event != USER_CANCEL)
			return MasterWin::handle(event);
		if (!closing)
		{
			next = INTRO_MENU;
			Mouse_SetCursor("Arrow", true);
		}
		return true;
	}

	UIPage::PageLoader loader;
	int next;								// IntroState: where the intro goes (0 while the page is up)
	UIPage::WinPtr<UITextMsgButton> connect;
	UIPage::WinPtr<UITextMsgButton> mainMenu;
	UIPage::WinPtr<UITextMsgButton> setFilter;
	UIPage::WinPtr<UIFastTable> table;		// "ServerTable"
	UIPage::WinPtr<UIScroll> scroll;		// "ServerScroll"
	UIPage::WinPtr<RichTextWin> listServerStatus;
	UIPage::WinPtr<RichTextWin> serverDetails;
	UIPage::WinPtr<UITextMsgButton> refresh;
	UIPage::WinPtr<RichTextWin> title;
	UIPage::WinPtr<RichTextWin> subtitle;
	UIPage::WinPtr<Win3D> serverInfoBox;
	UIPage::WinPtr<Win3D> serverSelectBox;
	UIPage::WinPtr<RichTextWin> legend;
	TextControl* version;					// the game's version (a text control of its own)
	Vector serverInfoBoxPos;				// where the two boxes are (they slide)
	Vector serverSelectBoxPos;
	double time;							// the slide's
	bool closing;
	unsigned int choice;					// 1 connect, -1 back
	int first;								// the server in the table's first row
	RenderDisplayList headers[COLUMN_COUNT];	// the columns' headings
	RenderDisplayList detailsHeading;
	RenderDisplayList notesHeading;
	RenderDisplayList pingNotAsked;			// "????"
	RenderDisplayList pingNoAnswer;			// "--"
	RenderDisplayList yesText;
	RenderDisplayList noText;
	RenderDisplayList passwordText;			// the server has a password
	RenderDisplayList noNewPlayersText;		// shown when the server makes no new accounts
	RenderDisplayList titleText;
	RenderDisplayList subtitleText;
	RenderDisplayList legendSkullText;
	RenderDisplayList legendLockedText;
	RenderDisplayList statusIdleText;		// the list server's states
	RenderDisplayList statusBusyText;
	RenderDisplayList statusConnectedText;
	RenderDisplayList lanText;				// the subtitle's end: the local network ...
	RenderDisplayList internetText;			// ... or the internet
	TextRenderContext::Image* sortImage;	// the arrows behind the heading of the column sorted by
	TextRenderContext::Image* sortImageAscending;
	TextRenderContext::Image* locked;		// the marks in the table's rows
	TextRenderContext::Image* skull;
	TextRenderContext::Image* grayLocked;
	TextRenderContext::Image* graySkull;
	TextRenderContext::Image* blueLocked;	// (the legend shows the two blue ones)
	TextRenderContext::Image* blueSkull;
	bool listRequested;						// the list server was asked for the servers
	unsigned int sortColumn;
	bool ascending[COLUMN_COUNT];			// by column
	ServerFilter filter;					// which servers are listed
	unsigned int selected;					// the selected server's id (NO_SERVER: none)
	int listStatus;							// IGunConnection::ConnectStatus: what the list server is doing
	UITableState tableState;
};

static PageServerSelect& GetPageServerSelect()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PageServerSelect> pageStorage;
	static PageServerSelect& page = pageStorage;
	return page;
}

// ---- The account page ----------------------------------------------------------

// What the account page's buttons send.
enum
{
	ACCOUNT_BUTTON_SELECT_SERVER	= 1002,
	ACCOUNT_BUTTON_BACK				= 1001
};

// The account's key shown in an edit control (CPlayerAccount's text key);
// "select server" makes the key typed the account's and goes on to the
// server list.
class PageAccountSelect : public UIPage::MasterWin
{
public:
	PageAccountSelect() : MasterWin(nullptr)
	{
		desc = loader.get_page();
		next = INTRO_NONE;
	}

	void on_close() override
	{
		remove(USER_CANCEL);
		MasterWin::on_close();
		accountID = nullptr;
		selectServer = nullptr;
		back = nullptr;
		explain = nullptr;
		accountBox = nullptr;
	}

	// The page's windows; the edit control takes the characters of a key
	// only and shows the account's.
	bool setup(Win3D* parent, MsgArg param) override
	{
		if (!MasterWin::setup(parent, 0))
			return false;
		next = INTRO_NONE;
		accountID = find("AccountID");
		selectServer = find("SelectServer");
		back = find("Back");
		explain = find("Explain");
		accountBox = find("AccountBoxShort");
		accountID->get_tool_tip()->ids = 2762;
		selectServer->get_tool_tip()->ids = 2766;
		back->get_tool_tip()->ids = 2758;
		add(USER_CANCEL);

		explainText.nodes.clear();
		explainText.nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_TEXT_STYLE)));
		ReadInfocard(0x60005, explainText);

		accountID->set_use_style(true);
		accountID->set_ime(false);
		accountID->get_style().nodes.push_back(RDLNodePtr(StyleNode(RICHTEXT_TEXT_STYLE)));
		accountID->get_prefix().nodes.push_back(RDLNodePtr(JustifyNode(JUSTIFY_CENTER)));
		accountID->get_prefix().nodes.push_back(RDLNodePtr(TextNode(reinterpret_cast<const unsigned short*>(L" "), -1)));
		accountID->set_max_length(40);
		accountID->set_outline(true);
		accountID->set_outline_color(colorLightBlueAlpha);
		accountID->set_vertical_align(RICHTEXT_ALIGN_CENTER);
		// (The terminator is one of the characters allowed, as shipped.)
		static const wchar_t keyChars[] = L"0123456789-ABCDEF";
		accountID->add_invalid_chars(keyChars, sizeof(keyChars) / sizeof(keyChars[0]));
		accountID->set_replacement(L'-');
		accountID->set_case_mode(RICHTEXT_CASE_UPPER);
		accountID->set_whitelist(true);

		explain->clear();
		explain->append(RDLRefNode(explainText));
		explain->set_auto_scroll_bar(true);

		char key[41];
		if (CPlayerAccount::GenerateTextKey(key))
		{
			const size_t length = strlen(key) + 1;
			std::vector<wchar_t> text(length);
			mbstowcs(text.data(), key, length);
			accountID->set_text(text.data(), nullptr);
		}
		accountID->focus();

		time = -1.5;
		closing = false;
		choice = 0;
		back->set_frozen(true);
		selectServer->set_frozen(true);
		accountID->hide();
		explain->hide();
		accountBoxPos = accountBox->transform.translation;
		return true;
	}

	// The windows where the slide's time puts them.
	void slide()
	{
		const Vector right(static_cast<float>(time), 0.0f, 0.0f);
		const Vector left(static_cast<float>(-time), 0.0f, 0.0f);
		const Vector up(0.0f, static_cast<float>(time), 0.0f);
		SetOffset(back, right);
		SetOffset(selectServer, left);
		accountBox->move_to(accountBoxPos + up);
	}

	// Every frame: the slide in, and out once the page is closed (then
	// `choice` tells where to go).
	void update() override
	{
		if (time <= 1.0 && !closing)
		{
			SlideIn(time, 1.5);
			if (time < 0.0)
			{
				slide();
			}
			else
			{
				const Vector none(0.0f, 0.0f, 0.0f);
				SetOffset(back, none);
				SetOffset(selectServer, none);
				accountBox->move_to(accountBoxPos);
				explain->show();
				accountID->show();
				back->set_frozen(false);
				selectServer->set_frozen(false);
				set_tips(true);
				time = 2.0;
			}
			if (time > -0.8 && time < -0.1)
				InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		}
		if (closing && choice != 0)
		{
			time -= Timing_GetDelta() * 1.5;
			slide();
			if (time <= -0.9)
			{
				back->hide();
				explain->hide();
				selectServer->hide();
				accountID->hide();
				accountBox->hide();
				if (choice == static_cast<unsigned int>(-1))
					next = INTRO_MENU;
				else if (choice == 1)
					next = INTRO_SERVERS;
				closing = false;
			}
		}

		Win3D::update();
	}

	// The page starts to slide out.
	void close()
	{
		closing = true;
		time = 0.0;
		back->enabled = false;
		selectServer->enabled = false;
		back->set_frozen(true);
		selectServer->set_frozen(true);
		accountID->hide();
		explain->hide();
		InterfaceSound_Play(INTERFACE_SOUND_MOTION_SWISH);
		set_tips(false);
	}

	// The key typed becomes the account's (CPlayerAccount takes it in lower
	// case) and the page goes on to the servers; a key it does not take is
	// reported.
	void accept()
	{
		wchar_t text[41];
		accountID->get_text(text, 41);
		for (wchar_t* p = text; *p; p++)
			*p = towlower(*p);
		const size_t length = wcslen(text) + 1;
		std::vector<char> key(length);
		wcstombs(key.data(), text, length);
		if (CPlayerAccount::SetTextKey(key.data()))
		{
			close();
			choice = 1;
		}
		else
		{
			NN_GeneralDialogs_ShowError(1898, false, nullptr);
			choice = 0;
		}
	}

	// The two buttons, and the same from the edit control (return, escape).
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command == TEXTMSGBUTTON_CLICKED)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
			switch (arg1)
			{
			case ACCOUNT_BUTTON_SELECT_SERVER:
				accept();
				return true;
			case ACCOUNT_BUTTON_BACK:
				close();
				choice = static_cast<unsigned int>(-1);
				return true;
			}
			return false;
		}
		switch (command)
		{
		case RICHTEXTEDIT_ENTER:
			accept();
			return true;
		case RICHTEXTEDIT_CANCEL:
			close();
			choice = static_cast<unsigned int>(-1);
			return true;
		}
		return false;
	}

	void set_tips(bool value)
	{
		accountID->set_has_tip(value);
		selectServer->set_has_tip(value);
		back->set_has_tip(value);
	}

	// Cancel is "back".
	bool handle(int event) override
	{
		if (event != USER_CANCEL)
			return MasterWin::handle(event);
		close();
		choice = static_cast<unsigned int>(-1);
		return true;
	}

	UIPage::PageLoader loader;
	int next;								// IntroState: where the intro goes (0 while the page is up)
	double time;							// the slide's
	bool closing;
	unsigned int choice;					// 1: select server, -1: back
	Vector accountBoxPos;					// where the box is (it slides)
	UIPage::WinPtr<UITextEdit> accountID;	// "AccountID"
	UIPage::WinPtr<UITextMsgButton> selectServer;
	UIPage::WinPtr<UITextMsgButton> back;
	UIPage::WinPtr<UIRichTextWin> explain;
	UIPage::WinPtr<Win3D> accountBox;		// "AccountBoxShort"
	RenderDisplayList explainText;
};

static PageAccountSelect& GetPageAccountSelect()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PageAccountSelect> pageStorage;
	static PageAccountSelect& page = pageStorage;
	return page;
}

// Interface/CharCreate.cpp's page, where a new character is named.
static PagePilotSelect& GetPagePilotSelect()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PagePilotSelect> pageStorage(&createCharacter);
	static PagePilotSelect& page = pageStorage;
	return page;
}

// ---- The options page ----------------------------------------------------------

// A page without a description: it only opens the neural net's preferences
// window. IntroFocus::update asks it is_done / get_next, as it asks
// PagePilotSelect's.
class PageOptions : public UIPage::MasterWin
{
public:
	PageOptions() : MasterWin(nullptr)
	{
		next = INTRO_NONE;
		preferences = nullptr;
	}

	bool setup(Win3D* parent, MsgArg param) override
	{
		MasterWin::setup(parent, 0);
		next = INTRO_NONE;
		preferences = static_cast<NN_Preferences*>(Win3D_CreateWindow("NN_Preferences", "NN_Preferences", nullptr, 1)->
			as_control());
		return true;
	}

	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override
	{
		if (command == TEXTMSGBUTTON_CLICKED)
		{
			InterfaceSound_PlayOrRestart(INTERFACE_SOUND_SELECT_ITEM);
			if (arg1 != TEXTMSGBUTTON_BACK)
				return false;
			next = INTRO_MENU;
			return true;
		}
		return command == LISTBOX_DOUBLECLICKED;
	}

	// The page is done: its preferences window closed (then destroyed) or
	// gone, or a button chose the next state.
	bool is_done()
	{
		if (preferences != nullptr && preferences->closed)
		{
			Win3D_Destroy(preferences);
			preferences = nullptr;
			return true;
		}
		return preferences == nullptr || next != INTRO_NONE;
	}

	// The next state once the page is done: the first menu if the window
	// closed, else the one the button chose.
	int get_next()
	{
		if (preferences == nullptr || preferences->closed)
			return INTRO_MENU;
		return next;
	}

	UIPage::PageLoader loader;
	int next;								// IntroState: INTRO_MENU once the back button was clicked
	NN_Preferences* preferences;			// the "NN_Preferences" window
};

static PageOptions& GetPageOptions()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<PageOptions> pageStorage;
	static PageOptions& page = pageStorage;
	return page;
}

// ---- The intro's environment ------------------------------------------------------

// The sound's view mode of the intro's scene: a cut scene.
static constexpr int SOUND_VIEW_CUT_SCENE = 3;

// The front end's menus and pages one at a time (state), the intro scene
// behind them.
struct IntroFocus : public IEnvironment
{
	// The input: nothing of it.
	bool key_message(U32 window, U32 message, U32 wParam, U32 lParam) override
	{
		return false;
	}

	bool unknown04(U32 window, U32 message, U32 wParam) override
	{
		return false;
	}

	bool mouse_move(U32 window, U32 wParam, U32 lParam) override
	{
		return false;
	}

	bool mouse_button(U32 window, U32 message, U32 wParam, U32 lParam) override
	{
		return false;
	}

	bool mouse_wheel(U32 window, U32 wParam, U32 lParam) override
	{
		return false;
	}

	void mouse_leave() override
	{
	}

	void unknown18(U32 unknown) override
	{
	}

	int get_type() override
	{
		return 2;
	}

	void init() override
	{
	}

	void shutdown() override
	{
	}

	void unknown28() override
	{
	}

	void refresh_view(U32 width, U32 height) override
	{
		Support_RefreshView(width, height);
	}

	// The intro starts: the server left, the state to begin with (the return
	// mode a menu left), the logo's image, and the intro scene unless it is
	// not drawn.
	bool enter(bool skip_arrival) override
	{
		ListServer_Disconnect();
		Player_ClearGroupMission();
		loginMgr.Reset();
		characterSet = false;
		prevState = INTRO_NONE;
		enteredMode = returnMode;
		returnMode = INTRO_RETURN_NONE;
		if (enteredMode == INTRO_RETURN_NONE || enteredMode == INTRO_RETURN_MENU)
		{
			state = INTRO_MENU;
			if (!start_single_player())
				state = INTRO_QUIT;
		}
		else if (enteredMode == INTRO_RETURN_CHARACTERS || enteredMode == INTRO_RETURN_RESPAWN)
		{
			state = INTRO_RETURN;
		}
		else if (enteredMode == INTRO_RETURN_SERVER_LIST)
		{
			state = INTRO_SERVERS;
		}
		else if (!start_single_player())
		{
			// (As shipped: another mode keeps the state the intro had.)
			state = INTRO_QUIT;
		}

		openPage = nullptr;
		image.load(screenLogo);

		if (!drawScripts || enteredMode == INTRO_RETURN_RESPAWN)
			return true;
		locationController.offline = true;
		switch (introScene)
		{
		case 1:
			start_scene("Intro2_Base");
			break;
		case 2:
			start_scene("Intro3_Base");
			break;
		default:
			start_scene("Intro1_Base");
			break;
		}
		return true;
	}

	// Single player: the login of the local server (false: it failed).
	bool start_single_player()
	{
		SetMultiPlayer(false);
		multiplayer = false;
		Chat_DestroyMessageWindow();
		loginMgr.accountName = L"SinglePlayer";
		loginMgr.password = L"";
		loginMgr.serverPassword = L"";
		if (!ListServer_Join(clientConfig.ini_file))
			return false;
		if (!ListServer_Login())
			return false;
		loginMgr.Reset();
		loginMgr.LoadNewCharacters();
		return loginMgr.RequestCharacters() != ANSWER_NONE;
	}

	// The intro scene of the base of the name started.
	void start_scene(const char* name)
	{
		const unsigned int base = Universe::get_base_id(name);
		Mouse_SetCursor("Arrow", true);
		Mouse_SetEnabled(true);
		barMade = false;
		Sound_SetViewMode(SOUND_VIEW_CUT_SCENE);
		FadeToBlack_SetAlpha(1.0f);
		FadeToBlack_Fade(0.0f, static_cast<float>(1.0 / fadeTime));
		scriptSequences.init();
		sceneTime = 0.0f;
		locationController.reset();
		locationController.enter_base_at_start(base);
		NavBar_Close();
	}

	// The intro scene stopped.
	void stop_scene()
	{
		locationController.leave_current_base();
		scriptSequences.shutdown();
		const unsigned int base = 0;
		Player_SetBase(base);
		Player_SetLocation(0);
		FadeToBlack_SetAlpha(1.0f);
		FadeToBlack_Fade(0.0f, static_cast<float>(1.0 / fadeTime));
		locationController.offline = false;
	}

	// The open page closed.
	void close_window()
	{
		if (openPage != nullptr)
		{
			openPage->on_close();
			openPage = nullptr;
		}
	}

	// A page opened: it is the open one now.
	void open_window(Win3D* page)
	{
		page->setup(nullptr, 0);
		openPage = page;
	}

	// The intro left: every menu and page closed, the logo's image freed.
	void leave() override
	{
		close_window();
		GetTypeSelect().on_close();
		GetPageCharacterSelect().on_close();
		GetPageCharacterSelectSingle().on_close();
		GetPagePilotSelect().on_close();
		GetPageServerSelect().on_close();
		GetPageAccountSelect().on_close();
		GetPageOptions().on_close();
		image.release();
	}

	// A state left.
	void exit_state(int left)
	{
		switch (left)
		{
		case INTRO_SERVERS:
			serverSelectOpen = false;
			break;

		case INTRO_OPTIONS:
			// As shipped: leaving the options always goes back to the first
			// menu.
			this->state = INTRO_MENU;
			break;
		}
	}

	// A frame: the state left and the next one entered while it changes, the
	// open page asked where to go, then (unless the state changed) the intro
	// scene's frame drawn. The result is the game flow's next environment
	// (2 / 3: the game, in space or in a base; 1: quit).
	int update(float dt) override
	{
		int result = 0;
		bool changed = false;
		while (state != prevState)
		{
			changed = true;
			RefreshLoadingProgress();
			exit_state(prevState);
			RefreshLoadingProgress();
			prevState = state;
			enter_state(state);
			RefreshLoadingProgress();
		}

		switch (state)
		{
		case INTRO_MENU:
		{
			const int selection = GetTypeSelect().selection;
			if (selection != 0)
			{
				state = selection;
				if (selection == INTRO_START_GAME)
					RefreshLoadingProgress();
			}
			break;
		}

		case INTRO_OPTIONS:
		{
			PageOptions& page = GetPageOptions();
			if (page.is_done())
			{
				state = page.get_next();
				page.next = INTRO_NONE;
			}
			break;
		}

		case INTRO_GAME:
			result = Player_InBase() ? 3 : 2;
			break;

		case INTRO_SERVERS:
		{
			PageServerSelect& page = GetPageServerSelect();
			if (page.next != INTRO_NONE)
			{
				state = page.next;
				page.next = INTRO_NONE;
			}
			break;
		}

		case INTRO_ACCOUNT:
		{
			PageAccountSelect& page = GetPageAccountSelect();
			if (page.next != INTRO_NONE)
			{
				state = page.next;
				page.next = INTRO_NONE;
			}
			break;
		}

		case INTRO_CHARACTERS:
		{
			PageCharacterSelect& page = GetPageCharacterSelect();
			if (page.gone)
			{
				if (drawScripts)
					stop_scene();
				if (enteredMode == INTRO_RETURN_RESPAWN)
					locationController.offline = false;
				page.loadNow = true;
			}
			if (page.next != INTRO_NONE)
			{
				state = page.next;
				character = page.selected;
				characterSet = true;
			}
			break;
		}

		case INTRO_SINGLE_CHARACTERS:
		{
			PageCharacterSelectSingle& page = GetPageCharacterSelectSingle();
			if (page.gone)
			{
				if (drawScripts)
					stop_scene();
				page.loadNow = true;
			}
			if (page.next != INTRO_NONE)
			{
				state = page.next;
				character = page.character;
				characterSet = true;
			}
			break;
		}

		case INTRO_NEW_CHARACTER:
			if (GetPagePilotSelect().is_done())
				state = GetPagePilotSelect().get_next();
			break;

		case INTRO_QUIT:
			result = 1;
			break;
		}

		Sound_SetViewMode(SOUND_VIEW_CUT_SCENE);
		Sound_Update(nullptr, dt);
		if (!changed && drawScripts)
			update_scene(dt);
		return result;
	}

	// The intro scene's frame: the script sequences, the room, the support
	// objects, the letterbox and the fade, then drawn - the room, the logo,
	// the windows, the fade.
	void update_scene(float dt)
	{
		double step = dt;
		if (step > 0.2)
			step = 0.2;
		const float time = static_cast<float>(sceneTime + step);
		const double ms = floor(time * 1000.0);
		sceneTime = static_cast<float>(time - ms * 0.001);
		scriptSequences.update(static_cast<int>(ms));
		const float stepf = static_cast<float>(step);
		locationController.update(stepf);
		for (SupportObject* object : *SupportObject::all())
		{
			if (!object->skip_update)
				object->update(step);
		}
		Letterbox_Update(LocationController_GetCamera(), stepf);
		FadeToBlack_Update(stepf);
		MaterialLib_Update(dt);
		if (RenderMgr_BeginScene())
		{
			LoadingScreen_Start();
			glViewportCamera(nullptr, __FILE__, __LINE__);
			glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
			glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
			locationController.draw_current_room();
			image.draw();
			glClear(GL_DEPTH_BUFFER_BIT);
			Win3D_Draw();
			if (!Timing_IsSuspended())
				FadeToBlack_Draw(LocationController_GetCamera());
			Sleep(0);
			RenderMgr_EndScene();
			RenderMgr_SwapBuffers();
		}
		if (!barMade)
		{
			LoadingScreen_CreateBar();
			LoadingScreen_ReleaseImage();
			LoadingScreen_SetClear(false);
			barMade = true;
		}
	}

	// The game started with the character chosen.
	void start_game()
	{
		bool selected = false;
		LoadingScreen_SetClear(true);
		LoadingScreen_Show();
		if (drawScripts && enteredMode != INTRO_RETURN_RESPAWN)
			stop_scene();
		if (characterSet)
		{
			selected = loginMgr.SelectCharacter(character);
		}
		else
		{
			const CharacterInfo* autosave = loginMgr.GetAutosaveCharacter();
			if (autosave != nullptr)
			{
				const CHARACTER_ID id = autosave->id;
				selected = loginMgr.SelectCharacter(id);
			}
		}
		RefreshLoadingProgress();
		if (selected)
		{
			loginMgr.CloseListServer();
			state = INTRO_GAME;
		}
		else if (!SinglePlayer() && loginMgr.CharacterRefused())
		{
			// (Another client of the account plays it, for one.)
			state = INTRO_CHARACTERS;
		}
		else
		{
			state = INTRO_SERVERS;
		}
	}

	// A server chosen: its login with the player's account.
	void login()
	{
		if (SinglePlayer())
		{
			state = INTRO_SINGLE_CHARACTERS;
			return;
		}

		LoadingScreen_Show();
		CPlayerAccount account;
		account.LoadAccount();
		if (!account.VerifyAccount())
		{
			state = INTRO_SERVERS;
			return;
		}

		loginMgr.newPlayer = true;
		const std::wstring signature = account.GetServerSignature(loginMgr.GetServer().key.c_str());
		loginMgr.accountName = signature.c_str();
		loginMgr.password = L"";
		if (ListServer_Login())
		{
			loginMgr.Reset();
			state = INTRO_CHARACTERS;
		}
		else
		{
			state = INTRO_MULTIPLAYER;
		}
	}

	// A state entered: the menu or the page it shows, or what it does.
	void enter_state(int entered)
	{
		RefreshLoadingProgress();
		switch (entered)
		{
		case INTRO_MENU:
			loginMgr.CloseListServer();
			if (multiplayer)
			{
				ListServer_Disconnect();
				Player_ClearGroupMission();
				loginMgr.Reset();
				if (!start_single_player())
					this->state = INTRO_QUIT;
			}
			Mouse_SetEnabled(true);
			close_window();
			GetTypeSelect().open();
			openPage = &GetTypeSelect();
			GetPageCharacterSelect().character = noCharacter;
			break;

		case INTRO_RETURN:
			if (loginMgr.RequestCharacters() != ANSWER_NONE)
			{
				if (enteredMode == INTRO_RETURN_CHARACTERS)
					this->state = INTRO_CHARACTERS;
				else if (loginMgr.SelectCharacter(loginMgr.FindCharacter(reinterpret_cast<const wchar_t*>(playerName))))
					this->state = INTRO_GAME;
			}
			break;

		case INTRO_LOAD_GAME:
			this->state = INTRO_LOGIN;
			break;

		case INTRO_MULTIPLAYER:
		{
			ListServer_Disconnect();
			Player_ClearGroupMission();
			loginMgr.Reset();
			SetMultiPlayer(true);
			multiplayer = true;
			Chat_CreateMessageWindow();
			this->state = INTRO_SERVERS;
			CPlayerAccount account;
			if (!account.LoadAccount() || !account.VerifyAccount())
				this->state = INTRO_ACCOUNT;
			LoadingScreen_Show();
			break;
		}

		case INTRO_ACCOUNT_TOOL:
			ShowWindow(mainWindow, SW_MINIMIZE);
			_spawnl(_P_WAIT, "Flasher.exe", "Flasher.exe", nullptr);
			ShowWindow(mainWindow, SW_MAXIMIZE);
			break;

		case INTRO_OPTIONS:
			close_window();
			open_window(&GetPageOptions());
			break;

		case INTRO_START_GAME:
			start_game();
			break;

		case INTRO_SERVERS:
		{
			GetPageCharacterSelect().character = noCharacter;
			LoadingScreen_Show();
			ListServer_Disconnect();
			close_window();
			Mouse_SetEnabled(true);
			if (!SinglePlayer())
				Chat_ShowMessageWindow(false);
			PageServerSelect& page = GetPageServerSelect();
			if (openPage != &page)
			{
				loginMgr.ResetServerLists();
				loginMgr.OpenListServer();
				close_window();
				if (page.loader.load(GetFullFilename("Interface\\intro\\PAGE_ServerSelect.page")))
				{
					open_window(&page);
					serverSelectOpen = true;
				}
				else
				{
					this->state = INTRO_MENU;
				}
			}
			break;
		}

		case INTRO_ACCOUNT:
		{
			close_window();
			Mouse_SetEnabled(true);
			if (!SinglePlayer())
				Chat_ShowMessageWindow(false);
			PageAccountSelect& page = GetPageAccountSelect();
			if (openPage != &page)
			{
				close_window();
				if (page.loader.load(GetFullFilename("Interface\\intro\\PAGE_AccountSelect.page")))
					open_window(&page);
				else
					this->state = INTRO_MENU;
			}
			break;
		}

		case INTRO_LOGIN:
			login();
			break;

		case INTRO_CHARACTERS:
		{
			Player_Reset();
			close_window();
			if (!SinglePlayer())
				Chat_ShowMessageWindow(false);
			PageCharacterSelect& page = GetPageCharacterSelect();
			if (page.loader.load(GetFullFilename("Interface\\intro\\PAGE_CharacterSelect.page")))
				open_window(&page);
			else
				this->state = INTRO_MENU;
			break;
		}

		case INTRO_SINGLE_CHARACTERS:
		{
			close_window();
			PageCharacterSelectSingle& page = GetPageCharacterSelectSingle();
			if (page.load(GetFullFilename("Interface\\intro\\PAGE_CharSelectSingle.page")))
			{
				open_window(&page);
			}
			else
			{
				page.time = -2.0;
				this->state = INTRO_MENU;
			}
			break;
		}

		case INTRO_NEW_CHARACTER:
			close_window();
			if (!GetPagePilotSelect().load(GetFullFilename("Interface\\intro\\PAGE_CharacterCreate.page")))
				this->state = INTRO_CHARACTERS;
			else
				openPage = &GetPagePilotSelect();
			break;

		case INTRO_CHARACTER_MADE:
		case INTRO_CHARACTERS_15:
			this->state = INTRO_CHARACTERS;
			break;

		case INTRO_NEW_GAME:
		{
			const CharacterInfo* newGame = loginMgr.GetNewGameCharacter();
			if (newGame == nullptr)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
					"New game character file not found\n");
				this->state = INTRO_MENU;
			}
			else
			{
				character = newGame->id;
				characterSet = true;
				this->state = INTRO_START_GAME;
			}
			break;
		}
		}
		RefreshLoadingProgress();
	}

	int state = INTRO_NONE;
	int prevState = INTRO_NONE;			// the state entered last
	CHARACTER_ID character;				// the character to play
	bool characterSet = false;			// character is set
	Image image;						// the logo (screenLogo)
	Win3D* openPage = nullptr;			// the open menu or page
	bool barMade = false;				// the loading screen's bar made
	bool multiplayer = false;
	float sceneTime = 0.0f;				// the intro scene's time not yet given to the script sequences
	int enteredMode = INTRO_RETURN_NONE;				// the return mode the intro was entered with
};

static IntroFocus& GetIntroFocus()
{
	// Made on first use and never destroyed: Main_Shutdown (atexit) may
	// still use it.
	static Immortal<IntroFocus> introFocusStorage;
	static IntroFocus& introFocus = introFocusStorage;
	return introFocus;
}

IEnvironment* Intro_Get()
{
	return &GetIntroFocus();
}

void Intro_LoadIni(const char* file)
{
	Intro_ReadIni(file);
}

// ---- TextMsgButton ---------------------------------------------------------------

void TextMsgButton::set_unknownE4(bool unknownE4, bool unknownE5)
{
	unknownE3 = true;
	this->unknownE4 = unknownE4;
	this->unknownE5 = unknownE5;
}

void TextMsgButton::create(Win3D* parent, const wchar_t* str, float width, float height, int message)
{
	this->message = message;
	enabled = true;
	setup(parent, 0);
	this->width = width;
	this->height = height;
	set_text(str);
	set_font("ButtonText", 1.0f);
}
