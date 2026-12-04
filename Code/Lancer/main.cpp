#include <ctype.h>
#include <float.h>
#include <io.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <windows.h>

#include <Alchemy/IAlchemy.h>
#include <Common/Async.h>
#include <Common/CFLIDMaker.h>
#include <Common/CHARACTER_ID.h>
#include <Common/Common.h>
#include <Common/DataConfig.h>
#include <Common/DeviceTRC.h>
#include <Common/ErrorHandler.h>
#include <Common/INI_Reader.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/Timing.h>
#include <Core/TempStr.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <DALib/DPClient.h>
#include <DALib/GunWrapper.h>
#include <ImeUi/IMEFocus.h>
#include <Movie/Movie.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>

#include "Config.h"
#include "Interface/ButtonControl.h"
#include "Interface/Event.h"
#include "Interface/FLIme.h"
#include "Interface/Image.h"
#include "Interface/InterfaceSound.h"
#include "Interface/Intro.h"
#include "Interface/KeyMap.h"
#include "Interface/LoadingScreen.h"
#include "Interface/RichTextWin.h"
#include "Interface/UIScroll.h"
#include "Interface/Win3D.h"
#include "ListServer.h"
#include "LoginMgr.h"
#include "Main.h"
#include "PerfOptions.h"
#include "Product.h"
#include "cmn/ALELib.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/Font.h"
#include "cmn/GraphLibrary.h"
#include "cmn/MaterialLib.h"
#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "cmn/RenderMgr.h"
#include "cmn/ResourceString.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "cmn/Voice.h"
#include "cmn/WString.h"
#include "gf/CharacterInfo.h"
#include "gf/Environment.h"
#include "gf/Gameflow.h"
#include "gf/MissionBriefing.h"
#include "network/ServerConnect.h"
#include "nn/NN_Chat.h"
#include "nn/NN_Exit.h"
#include "nn/NN_GeneralDialogs.h"
#include "nn/NN_Pause.h"
#include "nn/NN_Preferences.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/Rollover.h"
#include "nn/ToolTip.h"
#include "space/Debris.h"
#include "space/Effect.h"
#include "space/HUD.h"
#include "space/IClientImpl.h"
#include "space/Space.h"

/*
 * main.cpp
 *
 * The game's main unit: WinMain (one client at a time, the license, the
 * error handling, the command line, the window), the startup and shutdown of
 * every system, the window's messages, the frame and the switches between
 * the game flow's environments - the intro, a base, space and the mission
 * briefing. Also the exported client interface object.
 *
 * Every frame the environment of the moment runs and answers with the state
 * to go to (GameState); a lost server connection or a request (the intro, a
 * saved character) can ask for one as well.
 */

HWND mainWindow = NULL;
HINSTANCE exeModule = NULL;
HINSTANCE resourceModule = NULL;
IEnvironment* currentEnvironment = nullptr;
unsigned int clientVersion = 0;
bool commandLineX = false;
bool returnToIntro = false;
bool serverConnectionLost = false;
bool serverConnected = false;
bool commandLineG = false;
IServer* g_pServer = nullptr;
IChatServer* g_pChatServer = nullptr;
double gameTime = 0.0;

extern "C"
{
	LANCER_DEC IClientImpl Client;
}

extern "C" LANCER_DEC IClient* GetClientInterface()
{
	return &Client;
}

extern "C" LANCER_DEC IChatClient* GetChatClientInterface()
{
	return &Client;
}

namespace
{
	// IEnvironment::get_type of the intro.
	const int ENVIRONMENT_INTRO = 2;

	// The resources.dll strings of this unit.
	const unsigned int IDS_LOW_MEMORY = 0xCB;
	const unsigned int IDS_LOW_VIRTUAL_MEMORY = 0xD6;
	const unsigned int IDS_FATAL_CAPTION = 0xD1;
	const unsigned int IDS_WARNING_CAPTION = 0xD2;
	const unsigned int IDS_NO_3D_CARD = 0xC9;
	const unsigned int IDS_NO_DIRECTX = 0xD7;
	const unsigned int IDS_SHOW_WARNINGS = 0x86;
	const unsigned int IDS_SHOW_WARNINGS_NOTE = 0x87;
	const unsigned int IDS_CONNECTION_LOST = 0x737;

	// The machine warnings' dialog (resources.dll) and its controls.
	const int IDD_MACHINE_WARNINGS = 0x82;
	const int IDC_WARNINGS_TEXT = 0x83;
	const int IDC_SHOW_WARNINGS = 0x84;
	const int IDC_SHOW_WARNINGS_NOTE = 0x85;

	// The exe's icon (Lancer.rc).
	const int IDI_GAME = 0x67;

	// Below this much memory (MB) the player is warned; below this much
	// virtual memory as well.
	const int MIN_MEMORY = 120;
	const int MIN_VIRTUAL_MEMORY = 400;

	// The server of the frame before (Main_Update).
	IServer* lastServer = nullptr;

	// The interface's root window.
	Win3D* rootWindow = nullptr;

	// The state Main_SetCharacter asks for, taken at the next frame.
	int pendingState = STATE_NONE;

	// WinMain's loop runs (the close box opens the exit dialog); the close
	// box was used before it (WinMain quits).
	bool mainLoopRunning = false;
	bool quitRequested = false;

	// How the movies are played (nothing sets it).
	MediaPlayer::Approach movieApproach = MediaPlayer::Default;

	// The character the game starts on again (Main_SetCharacter).
	CHARACTER_ID characterID;

	// WM_ACTIVATEAPP: the game goes on (on line, or with runInactive - the
	// run_in_background option - in a window, even while inactive); the
	// application is active.
	bool appRunning = true;
	bool appActive = true;

	// EBUEula.dll's EBUEula: the registry key that remembers the acceptance,
	// the license and warranty files, whether to ask only the first time;
	// nonzero: accepted.
	typedef BOOL (*EBUEulaFn)(const char* key, const char* eula, const char* warranty, BOOL firstRun);

	// The application's own events: the pause window, back to the intro, a
	// screen shot; USER_RESET is taken and does nothing, USER_FULLSCREEN is
	// registered and not taken.
	struct AppHandler : public Event::Handler
	{
		AppHandler()
		{
			add(USER_EXIT_GAME);
			add(USER_PAUSE);
			add(USER_RESET);
			add(USER_FULLSCREEN);
			add(USER_SCREEN_SHOT);
		}

		bool handle(int event) override
		{
			switch (event)
			{
			case USER_EXIT_GAME:
				returnToIntro = true;
				return true;
			case USER_PAUSE:
				Pause_Open();
				return true;
			case USER_SCREEN_SHOT:
				RenderMgr_ScreenShot();
				return true;
			case USER_RESET:
				return true;
			}
			return false;
		}
	};

	AppHandler handler;

	// A string resource; the empty text if there is none.
	void LoadText(unsigned int ids, wchar_t* buffer, int count)
	{
		if (!LoadResourceString(resourceModule, ids, buffer, count))
		{
			wcscpy(buffer, L"");
		}
	}

	// imeui.dll's hot keys take the message (when there is an IME focus).
	bool IgnoreHotKey(const MSG* msg)
	{
		IMEFocus* focus = IMEFocus::GetSingleton();
		return focus && focus->IgnoreHotKey(msg);
	}

	// The machine's warnings appended to the text, each with a blank line:
	// too little memory (not with SkipMachineWarnings), else too little
	// virtual memory; the graphics card's support level (not when skipped).
	// True: there is a text.
	bool Main_GetMachineWarnings(WString& text)
	{
		MEMORYSTATUS status;
		GlobalMemoryStatus(&status);
		const int memory = static_cast<int>(status.dwTotalPhys >> 20);
		const int available = static_cast<int>(status.dwAvailVirtual >> 20);
		wchar_t buffer[256];
		if (memory < MIN_MEMORY)
		{
			if (!clientConfig.skipMachineWarnings)
			{
				LoadText(IDS_LOW_MEMORY, buffer, 256);
				text += buffer;
				text += L"\n\n";
			}
		}
		else if (available < MIN_VIRTUAL_MEMORY)
		{
			LoadText(IDS_LOW_VIRTUAL_MEMORY, buffer, 256);
			text += buffer;
			text += L"\n\n";
		}

		if (!clientConfig.skipMachineWarnings)
		{
			// Levels 1 - 3: an unknown card, an old driver, an unsupported
			// card.
			U32 level = 0;
			DALib::Pipeline->query_device_ability(RP_A_DEVICE_SUPPORT_LEVEL, &level);
			if (level)
			{
				const unsigned int ids[4] = { 0, 0xCD, 0xCE, 0xCF };
				LoadText(ids[level], buffer, 256);
				text += buffer;
				text += L"\n\n";
			}
		}
		return text.length() != 0;
	}

	// The machine warnings' dialog: the warnings (lParam: a WString), the
	// check box to show them again (checked and enabled unless they are
	// skipped) and its note, Yes / No. Yes keeps the box's answer and ends
	// with 1, No with 2.
	INT_PTR CALLBACK Main_MachineWarningDialog(HWND dialog, UINT message, WPARAM wParam, LPARAM lParam)
	{
		wchar_t text[256];
		switch (message)
		{
		case WM_COMMAND:
		{
			const LRESULT checked = SendMessageA(GetDlgItem(dialog, IDC_SHOW_WARNINGS), BM_GETCHECK, 0, 0);
			switch (wParam)
			{
			case IDOK:
			case IDYES:
				clientConfig.skipMachineWarnings = checked == BST_UNCHECKED;
				EndDialog(dialog, 1);
				return TRUE;
			case IDCANCEL:
			case IDNO:
				EndDialog(dialog, 2);
				return TRUE;
			}
			break;
		}

		case WM_INITDIALOG:
		{
			LoadText(IDS_WARNING_CAPTION, text, 256);
			SetWindowTextW(dialog, text);
			SetWindowTextW(GetDlgItem(dialog, IDC_WARNINGS_TEXT), reinterpret_cast<const WString*>(lParam)->str);

			HWND item = GetDlgItem(dialog, IDC_SHOW_WARNINGS);
			LoadText(IDS_SHOW_WARNINGS, text, 256);
			SetWindowTextW(item, text);
			SendMessageA(item, BM_SETCHECK, !clientConfig.skipMachineWarnings, 0);
			EnableWindow(item, !clientConfig.skipMachineWarnings);

			LoadText(IDS_SHOW_WARNINGS_NOTE, text, 256);
			SetWindowTextW(GetDlgItem(dialog, IDC_SHOW_WARNINGS_NOTE), text);
			LoadText(IDS_YES, text, 256);
			SetWindowTextW(GetDlgItem(dialog, IDYES), text);
			LoadText(IDS_NO, text, 256);
			SetWindowTextW(GetDlgItem(dialog, IDNO), text);
			return TRUE;
		}
		}
		return FALSE;
	}

	// The machine's warnings in their dialog with the cursor shown; true
	// without warnings or when they are accepted.
	bool Main_MachineWarnings(HWND window)
	{
		WString warnings;
		if (!Main_GetMachineWarnings(warnings))
		{
			return true;
		}

		int count = 0;
		while (ShowCursor(TRUE) < 0)
		{
			count++;
		}
		const INT_PTR answer = DialogBoxParamA(resourceModule, MAKEINTRESOURCEA(IDD_MACHINE_WARNINGS), window,
			Main_MachineWarningDialog, reinterpret_cast<LPARAM>(&warnings));
		for (int i = 0; i <= count; i++)
		{
			ShowCursor(FALSE);
		}
		return answer == 1;
	}

	// The message of a string resource (a fixed one without it) and the
	// text after a blank line.
	void FormatError(wchar_t* message, int size, unsigned int id, const wchar_t* fallback, const char* text)
	{
		if (!LoadResourceString(resourceModule, id, message, size))
		{
			wcscpy(message, fallback);
		}
		if (text)
		{
			wcscat(message, L"\n\n");
			const int length = static_cast<int>(wcslen(message));
			MultiByteToWideChar(CP_ACP, 0, text, -1, message + length, size - length);
		}
	}

	// (DALib's FatalErrorFn) the message in a box with the cursor shown; then
	// the game ends.
	void Main_FatalError(unsigned int id, const char* text)
	{
		wchar_t caption[256];
		wchar_t message[4096];
		if (!LoadResourceString(resourceModule, IDS_FATAL_CAPTION, caption, 256))
		{
			wcscpy(caption, PRODUCT_FATAL_CAPTION);
		}
		FormatError(message, 4096, id, PRODUCT_FATAL_MESSAGE, text);
		RenderMgr_Shutdown(true);
		while (ShowCursor(TRUE) < 0)
		{
		}
		MessageBoxW(mainWindow, message, caption, MB_SETFOREGROUND | MB_ICONEXCLAMATION);
		exit(1);
	}

	// (DALib's CriticalWarningFn) the message as a question: go on (the
	// cursor hidden again) or end the game.
	bool Main_CriticalWarning(unsigned int id, const char* text)
	{
		wchar_t caption[256];
		wchar_t message[4096];
		if (!LoadResourceString(resourceModule, IDS_WARNING_CAPTION, caption, 256))
		{
			wcscpy(caption, PRODUCT_WARNING_CAPTION);
		}
		FormatError(message, 4096, id, PRODUCT_WARNING_MESSAGE, text);

		int count = 0;
		while (ShowCursor(TRUE) < 0)
		{
			count++;
		}
		if (MessageBoxW(mainWindow, message, caption, MB_SETFOREGROUND | MB_ICONQUESTION | MB_YESNO) != IDYES)
		{
			RenderMgr_Shutdown(true);
			exit(1);
		}
		for (int i = 0; i <= count; i++)
		{
			ShowCursor(FALSE);
		}
		return true;
	}

	// (ErrorHandler's box) an error's abort / retry / ignore: full screen
	// with a window open the game's own dialog (ignore, else retry), else a
	// message box (a stop icon unless a warning).
	int Main_ErrorBox(const char* text, const char* caption, bool warning)
	{
		if (clientConfig.display.fullscreen && Win3D_GetFirst())
		{
			return NN_GeneralDialogs_ShowFatalError(text) ? IDIGNORE : IDRETRY;
		}
		UINT type = MB_ABORTRETRYIGNORE;
		if (!warning)
		{
			type |= MB_ICONSTOP;
		}
		return MessageBoxA(NULL, text, caption, type);
	}

	// The ini file's [Data] - the fonts, rich fonts, sounds, voices, effects,
	// effect shapes, debris, intro, HUD and graph files - and [Resources]'
	// DLLs added to the rich text (an error report for one that does not
	// load); then audio\SoundCFG.ini.
	void Main_LoadData(const char* file)
	{
		INI_Reader ini;
		if (!ini.open(file, false))
		{
			return;
		}

		char path[MAX_PATH];
		while (ini.read_header())
		{
			if (ini.is_header("Data"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("fonts"))
					{
						Font_ReadFile(ini.get_value_string(), DALib::Data);
					}
					else if (ini.is_value("rich_fonts"))
					{
						RichDisplay_LoadFonts(ini.get_value_string(), DALib::Data);
					}
					else if (ini.is_value("sounds"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						SoundArch_Load(path, false);
					}
					else if (ini.is_value("voices"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						Voice_Load(path);
					}
					else if (ini.is_value("effects"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						EffectArch_Load(path, false);
					}
					else if (ini.is_value("effect_shapes"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						Effect_AddShapeFile(path);
					}
					else if (ini.is_value("debris"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						Debris_Load(path, false);
					}
					else if (ini.is_value("intro"))
					{
						char intro[MAX_PATH];
						GetFileSysPath(intro, ini.get_value_string(), DALib::Data);
						Intro_LoadIni(intro);
					}
					else if (ini.is_value("HUD"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						HUD_SetFile(path);
					}
					else if (ini.is_value("igraph"))
					{
						GetFileSysPath(path, ini.get_value_string(), NULL);
						GraphLib_Load(path);
					}
				}
			}
			else if (ini.is_header("Resources"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("DLL"))
					{
						// As shipped, a DLL that does not load is added as
						// NULL.
						HINSTANCE dll = LoadLibraryA(ini.get_value_string());
						if (!dll)
						{
							(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Couldn't load %s! Error code %d\n",
								__FILE__, __LINE__, ini.get_value_string(), GetLastError());
						}
						RichDisplay_AddResourceModule(dll);
					}
				}
			}
		}
		GetFileSysPath(path, "audio\\SoundCFG.ini", NULL);
		Sound_ReadConfig(path);
	}

	// The messages pumped while DataConfig::startup loads the [Data] files;
	// WM_QUIT cancels the startup.
	struct DataConfigPump : public DataConfig::ProgressCB
	{
		int progress(const char* value) override
		{
			Mouse_HandleEvents();
			MSG msg;
			while (PeekMessageA(&msg, NULL, 0, 0, PM_NOREMOVE))
			{
				if (!GetMessageA(&msg, NULL, 0, 0))
				{
					return 1;
				}
				if (IgnoreHotKey(&msg) || KeyMap_KeyMessage(msg.message, msg.wParam, msg.lParam))
				{
					continue;
				}
				TranslateMessage(&msg);
				DispatchMessageA(&msg);
			}
			return 0;
		}
	};

	// A DALib component the game cannot do without is missing.
	bool MissingComponent(const char* name)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: missing DA component (%s)\n", __FILE__, __LINE__,
			name);
		return false;
	}

	// The startup screen drawn (twice: both buffers of the swap chain).
	void DrawStartupScreen(const char* file)
	{
		Image image;
		glViewportCamera(nullptr, __FILE__, __LINE__);
		glClearColor(0.0f, 0.0f, 0.0f, 1.0f);
		if (image.load(file))
		{
			for (int i = 0; i < 2; i++)
			{
				if (RenderMgr_BeginScene())
				{
					glClear(GL_COLOR_BUFFER_BIT | GL_DEPTH_BUFFER_BIT);
					image.draw();
					RenderMgr_EndScene();
					RenderMgr_SwapBuffers();
				}
			}
		}
		image.release();
	}

	// The game's systems started: DALib, the data directory and DALib's
	// components (a missing Alchemy is only reported), the timing, the render
	// pipeline, PerfOptions.ini (its display mode), the machine's warnings
	// (the game ends unless they are accepted), the display mode of the
	// command line, the startup movies, the loading screen with the startup
	// screen, the ids, the [Data] files, the interface, the environments, the
	// chat, the tool tip and rollover windows, the effects' shapes. The
	// window's messages are pumped between the steps: false at WM_QUIT or a
	// failed step.
	bool Main_Startup(const CommandLine& commandLine)
	{
		int exitCode;
		if (!DALib::Startup(mainWindow, NULL))
		{
			return false;
		}
		DALib::OpenData(clientConfig.data_path);
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}

		if (!DALib::Data)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: could not find DATA directory (%s)\n",
				__FILE__, __LINE__, static_cast<const char*>(clientConfig.data_path));
			return false;
		}
		if (!DALib::Hardpoint)
		{
			return MissingComponent("IHardpoint");
		}
		if (!DALib::Renderer)
		{
			return MissingComponent("IRenderer");
		}
		if (!DALib::TextureLib)
		{
			return MissingComponent("ITextureLibrary");
		}
		if (!DALib::MaterialLib)
		{
			return MissingComponent("IMaterialLibrary");
		}
		if (!DALib::VertexBuffer)
		{
			return MissingComponent("IVertexBufferManager");
		}
		if (!DALib::Alchemy)
		{
			MissingComponent("IAlchemy");
		}
		if (!DALib::MaterialBatcher)
		{
			return MissingComponent("1.11_IMaterialBatcher2");
		}
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}

		Async::Startup();
		Timing::init();
		if (!RenderMgr_Startup())
		{
			Main_FatalError(IDS_NO_DIRECTX, nullptr);
		}

		DisplayMode mode;
		mode.fullscreen = true;
		const bool loaded = PerfOptions::Load("PerfOptions.ini", &mode);
		if (!Main_MachineWarnings(mainWindow))
		{
			return false;
		}
		mode.parse(commandLine);
		if (!RenderMgr_Init(mainWindow, mode, mode.fullscreen))
		{
			Main_FatalError(IDS_NO_3D_CARD, nullptr);
		}
		if (!loaded)
		{
			NN_Preferences_ApplyDefaults();
			PerfOptions::ApplyAll();
		}
		PerfOptions::Save("PerfOptions.ini");
		if (DALib::Alchemy)
		{
			DALib::Alchemy->create_vertex_buffer();
		}

		MediaPlayer::SetApproach(movieApproach);
		MediaPlayer::Startup();
		for (const TString<260>& movie : clientConfig.movie_files)
		{
			if (!movie.len)
			{
				continue;
			}
			MediaPlayer::PlayMovie(mainWindow, clientConfig.display.fullscreen,
				TempStr("%s\\%s", static_cast<const char*>(clientConfig.data_path), static_cast<const char*>(movie)));
			while (MediaPlayer::UpdateMovie())
			{
				if (!Main_PumpMessages(&exitCode))
				{
					MediaPlayer::StopMovie();
					return false;
				}
			}
			MediaPlayer::StopMovie();
		}
		MediaPlayer::Shutdown();

		const char* file;
		if (clientConfig.display.width >= 1280)
		{
			file = clientConfig.display.color_bpp == 32 ? "../Data/Interface/Intro/images/startupscreen_1280.tga" :
				"../Data/Interface/Intro/images/startupscreen_1280_16.bmp";
		}
		else
		{
			file = clientConfig.display.color_bpp == 32 ? "../Data/Interface/Intro/images/startupscreen.tga" :
				"../Data/Interface/Intro/images/startupscreen_16.bmp";
		}
		LoadingScreen_Register();
		LoadingScreen_SetImage(file);
		LoadingScreen_Show();
		DrawStartupScreen(file);
		RefreshLoadingProgress();
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}

		RefreshLoadingProgress();
		srand(timeGetTime());
		if (!CreateID(PRODUCT_NAME))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
				"Failed to initialize global ID maker instance.\n");
			return false;
		}
		RefreshLoadingProgress();

		DataConfigPump pump;
		const int result = DataConfig::startup(clientConfig.ini_file, &cliFactory, &pump);
		if (result == 1)
		{
			return false;
		}
		if (result)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
				"Config::startup() failed.\n");
			return false;
		}
		RefreshLoadingProgress();
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}

		Chat_RegisterStyles();
		Main_LoadData(clientConfig.ini_file);
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}

		RefreshLoadingProgress();
		Win3D_Init(clientConfig.display.width, clientConfig.display.height);
		InterfaceSound_Startup();
		rootWindow = Win3D_CreateWindow("WinDebug", "WinDebug", nullptr, 0);
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}
		Intro_Get()->init();
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}
		Space_Get()->init();
		if (!Main_PumpMessages(&exitCode))
		{
			return false;
		}
		Gameflow_Get()->init();
		MissionBriefing_Get()->init();
		FLIme_Init();
		InitializeRichText(screenHeight);
		ReinitializeRichTextFonts();
		DeviceTRC::set_image_root(clientConfig.data_path);
		Chat_Startup();
		Win3D_CreateWindow("ToolTip", "ToolTip", nullptr, 0);
		Win3D_CreateWindow("Rollover", "Rollover", nullptr, 0);
		RefreshLoadingProgress();
		Effect_LoadShapes();
		RefreshLoadingProgress();
		Timing_Update();
		LoadingScreen_Start();
		return true;
	}

	// Where the game starts: the intro without an account name and a
	// character's name (or on line without a valid server); else the server
	// joined and logged into, the characters asked for and the named one
	// selected - in a base or in space; STATE_QUIT (and the error report)
	// when one of them failed. (As shipped, any answer to the character
	// request but none counts.)
	int Main_GetInitialState()
	{
		const bool named = loginMgr.GetAccountName().length() && loginMgr.characterName[0];
		if (!named || !(SinglePlayer() || IsServerValid(&loginMgr.server)))
		{
			return STATE_INTRO;
		}

		if (ListServer_JoinAndLogin(clientConfig.ini_file) && loginMgr.RequestCharacters() != ANSWER_NONE &&
			loginMgr.SelectNamedCharacter())
		{
			return Player_InBase() ? STATE_BASE : STATE_SPACE;
		}

		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__, PRODUCT_ENVIRONMENT_ERROR);
		return STATE_QUIT;
	}

	// (atexit) the game's systems shut down: the gun wrappers, the loading
	// screen, the async loads, the environment, the server and the list
	// server, the four environments, the characters, the tool tip window,
	// the rollover, the chat, the neural net, the buttons' shapes, the
	// interface's root window and the windows, then the sounds, the data,
	// the effects, the fonts, the rich text, the debris, the voices, the
	// render manager and the options (the reputations still alive reported),
	// the materials, ALE, DALib, the DirectPlay client, the resource DLL, the
	// error handler, the ids, the strings, the IME and COM.
	void Main_Shutdown()
	{
		CGunWrapper::Shutdown();
		LoadingScreen_Destroy();
		Async::Shutdown();
		if (currentEnvironment)
		{
			currentEnvironment->leave();
			currentEnvironment = nullptr;
		}
		ListServer_Disconnect();
		loginMgr.Reset();
		loginMgr.CloseListServer();
		Intro_Get()->shutdown();
		Gameflow_Get()->shutdown();
		Space_Get()->shutdown();
		MissionBriefing_Get()->shutdown();
		CharacterInfo_Shutdown();
		if (toolTipWindow)
		{
			toolTipWindow->on_close();
			delete toolTipWindow;
		}
		Rollover_Destroy();
		Chat_Shutdown();
		NeuroNet_Destroy();
		ButtonControl_Unload();
		if (rootWindow)
		{
			Win3D_Destroy(rootWindow);
		}

		Win3D_Shutdown();
		InterfaceSound_Shutdown();
		Sound_Shutdown();
		DataConfig::shutdown();
		GraphLib_Shutdown();
		Effect_Shutdown();
		Effect_ClearShapeFiles();
		UIScroll_FreeShapes();
		Font_Shutdown();
		ShutdownRichText();
		Debris_Shutdown();
		EffectArch_Shutdown();
		Voice_Shutdown();
		SoundArch_Shutdown();
		RenderMgr_Shutdown(false);
		PerfOptions::Shutdown();
		if (Reputation::Vibe::Count())
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %d REP_INSTANCE(s) orphaned\n",
				__FILE__, __LINE__, Reputation::Vibe::Count());
		}
		MaterialLib_ReleaseAll();
		ALELib::Shutdown();
		DALib::CloseData();
		DALib::Shutdown(mainWindow);
		loginMgr.Cleanup();
		FreeLibrary(resourceModule);
		resourceModule = NULL;
		ErrorHandler::deactivate();
		CFLIDMaker::Shutdown();
		StringShutdown();
		FLIme_Shutdown();
		CoUninitialize();
	}

	// The game window's messages: imeui.dll's focus first; the mouse with the
	// focus; the close box to the exit dialog while a scene runs and no error
	// or network dialog is open; the application (de)activated - the render
	// manager told, a full screen's buffers destroyed when it goes inactive.
	LRESULT CALLBACK Main_WndProc(HWND hwnd, UINT message, WPARAM wParam, LPARAM lParam)
	{
		IMEFocus* focus = IMEFocus::GetSingleton();
		if (focus)
		{
			int result = 0;
			if (focus->WndProc(mainWindow, message, wParam, lParam, &result))
			{
				return result;
			}
		}

		switch (message)
		{
		case WM_ERASEBKGND:
			if (RenderMgr_IsDeviceReady())
			{
				return 1;
			}
			break;

		case WM_SETFOCUS:
			Mouse_Activate();
			break;

		case WM_KILLFOCUS:
			Mouse_Deactivate();
			break;

		case WM_CLOSE:
			DestroyWindow(hwnd);
			return 0;

		case WM_DESTROY:
			PostQuitMessage(0);
			return 0;

		case WM_ACTIVATEAPP:
			appActive = wParam == TRUE;
			appRunning = !SinglePlayer() || (clientConfig.runInactive && !clientConfig.display.fullscreen) || appActive;
			RenderMgr_Activate(appActive);
			if (!appActive && clientConfig.display.fullscreen)
			{
				DALib::Pipeline->destroy_buffers();
			}
			break;

		case WM_SYSKEYUP:
			return 0;

		case WM_NCHITTEST:
			if (clientConfig.display.fullscreen)
			{
				return HTCLIENT;
			}
			break;

		case WM_SYSCOMMAND:
			switch (wParam)
			{
			case SC_SCREENSAVE:
				return 0;

			case SC_CLOSE:
				if (RenderMgr_IsInScene())
				{
					if (!NN_GeneralDialogs_GetError() && !NN_GeneralDialogs_IsNetworkOperationOpen())
					{
						if (mainLoopRunning)
						{
							NN_Exit_Open(false);
						}
						else
						{
							quitRequested = true;
						}
					}
					return 0;
				}
				break;
			}
			break;

		case WM_MOUSEMOVE:
			Mouse_Reactivate(wParam, lParam);
			break;
		}
		return DefWindowProcA(hwnd, message, wParam, lParam);
	}

	// The spew file in the user's local data folder.
	void Main_OpenSpew()
	{
		char path[MAX_PATH];
		if (GetUserLocalDataPath(path))
		{
			strcat(path, "\\FLSpew.txt");
			ErrorHandler::new_log(path, -1, 7, false, false);
		}
	}

	// The state a frame asked for: STATE_QUIT the environment left and the
	// game quit; space, the mission briefing and the intro entered; the base
	// entered (as the intro asks when it comes from there); the refreshes;
	// STATE_CHARACTER the server joined and logged into again and the kept
	// character selected, then the base or space entered (back to the intro
	// when the character is not found). The environment to run on (null:
	// none).
	IEnvironment* Main_SwitchEnvironment(int state, IEnvironment* current)
	{
		IEnvironment* env = current;
		RefreshLoadingProgress();
		switch (state)
		{
		case STATE_CHARACTER:
			LoadingScreen_SetClear(true);
			LoadingScreen_Show();
			if (env)
			{
				env->leave();
			}
			ListServer_Disconnect();
			if (ListServer_JoinAndLogin(clientConfig.ini_file) && loginMgr.RequestCharacters() != ANSWER_NONE)
			{
				if (!loginMgr.SelectCharacter(characterID))
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Selection of character id %s failed\n",
						__FILE__, __LINE__, characterID.charFilename);
					returnToIntro = true;
				}
				else if (Player_InBase())
				{
					env = Gameflow_Get();
					if (!env->enter(true))
					{
						env = nullptr;
					}
				}
				else
				{
					env = Space_Get();
					if (!env->enter(false))
					{
						env = nullptr;
					}
				}
			}
			break;

		case STATE_BRIEFING:
			LoadingScreen_SetClear(true);
			LoadingScreen_Show();
			if (env)
			{
				env->leave();
			}
			env = MissionBriefing_Get();
			if (!env->enter(false))
			{
				env = nullptr;
			}
			break;

		case STATE_SPACE:
			LoadingScreen_SetClear(true);
			LoadingScreen_Show();
			if (env)
			{
				env->leave();
			}
			env = Space_Get();
			if (!env->enter(false))
			{
				env = nullptr;
			}
			break;

		case STATE_BASE:
		{
			LoadingScreen_SetClear(true);
			LoadingScreen_Show();
			bool fromIntro = true;
			if (!Win3D_Find("NN_Preferences"))
			{
				neuroNetDialogOpen = false;
			}
			if (env)
			{
				if (env->get_type() != ENVIRONMENT_INTRO)
				{
					fromIntro = false;
				}
				env->leave();
			}
			env = Gameflow_Get();
			if (!env->enter(fromIntro))
			{
				env = nullptr;
			}
			break;
		}

		case STATE_INTRO:
			if (env)
			{
				env->leave();
			}
			env = Intro_Get();
			env->enter(false);
			break;

		case STATE_REFRESH_SPACE:
			Space_Get()->unknown28();
			break;

		case STATE_REFRESH_BASE:
			Gameflow_Get()->unknown28();
			break;

		case STATE_QUIT:
			if (env)
			{
				env->leave();
			}
			env = nullptr;
			PostQuitMessage(0);
			break;
		}
		RefreshLoadingProgress();
		return env;
	}

	// A frame: the game time and the windows updated; on line a lost
	// connection reported (the intro's server page asked for unless it is
	// up), the server updated and its time elapsed; a server gone sends the
	// game back to the intro unless it is there; else the environment's
	// frame. The state asked for switches the environment; without one the
	// game quits.
	void Main_Update(double dt)
	{
		int state = STATE_NONE;
		if (!Timing_IsGameSuspended())
		{
			Timing::UpdateGlobalTime(dt);
		}

		bool serverChanged = false;
		if (lastServer != g_pServer)
		{
			serverChanged = true;
			lastServer = g_pServer;
		}

		if (!returnToIntro && !SinglePlayer() && serverConnectionLost)
		{
			if (serverConnected)
			{
				NN_GeneralDialogs_ShowError(IDS_CONNECTION_LOST, false, nullptr);
			}
			serverConnectionLost = false;
			serverConnected = false;
			ListServer_Disconnect();
			if (!Intro_InServerSelect())
			{
				Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
				returnToIntro = true;
			}
		}

		Win3D_Update(dt);
		if (g_pServer && !Timing_IsGameSuspended())
		{
			g_pServer->Update();
			g_pServer->ElapseTime(static_cast<float>(dt));
		}

		if (serverChanged && !g_pServer && currentEnvironment != Intro_Get())
		{
			if (!SinglePlayer())
			{
				Intro_SetReturnMode(INTRO_RETURN_SERVER_LIST);
			}
			returnToIntro = true;
		}
		else if (currentEnvironment && !returnToIntro)
		{
			state = currentEnvironment->update(static_cast<float>(dt));
		}

		if (returnToIntro)
		{
			state = STATE_INTRO;
			returnToIntro = false;
		}
		if (pendingState)
		{
			state = pendingState;
			pendingState = STATE_NONE;
		}
		if (state)
		{
			currentEnvironment = Main_SwitchEnvironment(state, currentEnvironment);
		}
		if (!currentEnvironment)
		{
			PostQuitMessage(0);
		}
	}

	// The command line's options: G the single player difficulty off, P
	// DirectPlay's source port (not 0), S a server's address.
	void Main_ParseOptions(const CommandLine& commandLine)
	{
		for (unsigned int i = 0; i < commandLine.count; i++)
		{
			const char* word = commandLine.words[i];
			if (word[0] != '+' && word[0] != '-')
			{
				continue;
			}

			const char* value = word + 2;
			switch (toupper(word[1]))
			{
			case 'G':
				commandLineG = true;
				break;
			case 'P':
			{
				const int port = atoi(value);
				if (port)
				{
					CDPClient::SetSourcePort(port);
				}
				break;
			}
			case 'S':
				loginMgr.AddServerAddress(value);
				break;
			}
		}
	}

	// A version as one number: the major and the minor (its low byte) above,
	// the build (its low 16 bits) below.
	unsigned int Main_MakeVersion(unsigned int major, unsigned int minor, unsigned int build)
	{
		return (((major << 8) | (minor & 0xFF)) << 16) | (build & 0xFFFF);
	}

	// WinMain's body (several clients may run at once; as shipped, a mutex
	// allowed one): started in the game's folder, which without the data's
	// animations runs FLServer.exe instead; the license agreed; DALib's error
	// boxes, COM, the shutdown at exit, the resource DLL and the version; the
	// command line and its options, the ini file's error handling, the spew
	// and the login settings; the window; once the game's systems are started,
	// the first environment and the frames until WM_QUIT (whose exit code it
	// returns).
	int Main_Run(HINSTANCE instance, const char* cmdLine)
	{
		int result = 1;
		char exePath[MAX_PATH];
		GetModuleFileNameA(NULL, exePath, MAX_PATH);
		char drive[_MAX_DRIVE];
		char dir[MAX_PATH];
		_splitpath(exePath, drive, dir, NULL, NULL);
		char folder[MAX_PATH];
		_makepath(folder, drive, dir, NULL, NULL);
		SetCurrentDirectoryA(folder);

		// As shipped, without the game's data the dedicated server is started
		// instead (by its original name).
		if (_access("..\\DATA\\CHARACTERS\\ANIMATIONS\\FACIALMALE.ANM", 0))
		{
			STARTUPINFOA startup = {};
			startup.cb = sizeof(startup);
			PROCESS_INFORMATION process = {};
			if (CreateProcessA("FLServer.exe", NULL, NULL, NULL, FALSE, NORMAL_PRIORITY_CLASS, NULL, NULL, &startup,
				&process))
			{
				CloseHandle(process.hProcess);
				CloseHandle(process.hThread);
			}
			return 1;
		}

		FatalErrorFn = Main_FatalError;
		CriticalWarningFn = Main_CriticalWarning;
		CoInitialize(NULL);
		atexit(Main_Shutdown);
		exeModule = instance;
		resourceModule = LoadLibraryA("resources.dll");
		RichDisplay_AddResourceModule(resourceModule);

		U32 major, minor, build;
		if (DACOM_GetDllVersion(exePath, &major, &minor, &build) != GR_OK)
		{
			major = 1;
			minor = 0;
			build = 11;
		}
		clientVersion = Main_MakeVersion(major, minor, build);

		CommandLine commandLine;
		commandLine.parse(cmdLine);
		Main_ParseOptions(commandLine);
		clientConfig.load(commandLine);
		ErrorHandler::activate(clientConfig.ini_file, Main_ErrorBox);
		Main_OpenSpew();
		ListServer_LoadSettings(commandLine, clientConfig.ini_file);
		if (commandLineX)
		{
			Main_EnableFPExceptions(true);
		}

		WNDCLASSA windowClass = {};
		windowClass.style = CS_DBLCLKS;
		windowClass.lpfnWndProc = Main_WndProc;
		windowClass.hInstance = exeModule;
		windowClass.hIcon = LoadIconA(exeModule, MAKEINTRESOURCEA(IDI_GAME));
		windowClass.hCursor = LoadCursorA(NULL, IDC_ARROW);
		windowClass.hbrBackground = static_cast<HBRUSH>(GetStockObject(BLACK_BRUSH));
		windowClass.lpszClassName = PRODUCT_NAME;
		RegisterClassA(&windowClass);
		mainWindow = RenderMgr_CreateWindow(PRODUCT_NAME, clientConfig.display, PRODUCT_NAME);
		ShowCursor(FALSE);

		if (Main_Startup(commandLine))
		{
			mainLoopRunning = true;
			if (quitRequested)
			{
				NN_Exit_Open(false);
			}
			currentEnvironment = Main_SwitchEnvironment(Main_GetInitialState(), nullptr);
			KeyMap_ActivateMap("IDR_ALWAYS_PRESENT");
			for (;;)
			{
				UpdateGameTime();
				const double dt = Timing_GetDelta();
				if (!Main_PumpMessages(&result))
				{
					break;
				}
				if (appRunning)
				{
					Main_Update(dt);
				}
			}
		}
		return result;
	}

	// An exception on its way out gives the screen and the cursor back.
	int Main_ExceptionFilter()
	{
		RenderMgr_Shutdown(true);
		ShowCursor(TRUE);
		return EXCEPTION_CONTINUE_SEARCH;
	}
}

int WINAPI WinMain(HINSTANCE instance, HINSTANCE previous, LPSTR cmdLine, int show)
{
	int result = 1;
	__try
	{
		result = Main_Run(instance, cmdLine);
	}
	__except (Main_ExceptionFilter())
	{
	}
	return result;
}

bool Main_InIntro()
{
	return currentEnvironment && currentEnvironment->get_type() == ENVIRONMENT_INTRO;
}

bool Main_PumpMessages(int* exitCode)
{
	Mouse_HandleEvents();
	MSG msg;
	while (PeekMessageA(&msg, NULL, 0, 0, PM_NOREMOVE))
	{
		if (!GetMessageA(&msg, NULL, 0, 0))
		{
			*exitCode = static_cast<int>(msg.wParam);
			return false;
		}
		if (IgnoreHotKey(&msg) || KeyMap_KeyMessage(msg.message, msg.wParam, msg.lParam))
		{
			continue;
		}
		TranslateMessage(&msg);
		DispatchMessageA(&msg);
	}
	return true;
}

void UpdateGameTime()
{
	// On line the raw delta: the server's clock runs on while the game is
	// paused.
	Timing_Update();
	if (SinglePlayer())
	{
		gameTime += Timing_GetDelta();
	}
	else
	{
		gameTime += Timing_GetRawDelta();
	}
}

void Main_EnableFPExceptions(bool on)
{
	if (on)
	{
		_clearfp();
		const unsigned int control = _controlfp(0, 0);
		_control87(control & ~(_EM_INVALID | _EM_ZERODIVIDE | _EM_OVERFLOW), _MCW_EM);
	}
	else
	{
		_control87(_MCW_EM, _MCW_EM);
	}
}

void Main_ReturnToIntro()
{
	returnToIntro = true;
}

bool Main_IsReturningToIntro()
{
	return returnToIntro;
}

void Main_SetCharacter(const CHARACTER_ID& id, bool skipAutosave)
{
	if (id.is_valid())
	{
		pendingState = STATE_CHARACTER;
		characterID = id;
		if (skipAutosave)
		{
			g_pServer->CharacterSkipAutosave(clientID);
		}
	}
}

void CommandLine::parse(const char* line)
{
	// A quoted part is kept whole, without its quotes. A longer line is cut
	// at the buffer's size, words past the 16th are ignored.
	count = 0;
	strncpy(buffer, line, sizeof(buffer) - 1);
	buffer[sizeof(buffer) - 1] = 0;
	char* p = buffer;
	for (;;)
	{
		p += strspn(p, " \t");
		char* word = p;
		int length = 0;
		char c = *p;
		while (c)
		{
			p++;
			if (strchr(" \t", c))
			{
				break;
			}
			if (c == '"')
			{
				char q;
				while ((q = *p) != 0)
				{
					p++;
					if (q == '"')
					{
						break;
					}
					word[length++] = q;
				}
				if (!q)
				{
					break;
				}
			}
			else
			{
				word[length++] = c;
			}
			c = *p;
		}
		word[length] = 0;
		if (!*word || count == sizeof(words) / sizeof(words[0]))
		{
			break;
		}
		words[count++] = word;
	}
}
