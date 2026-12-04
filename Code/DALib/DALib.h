#pragma once

#ifndef DALIB_H
#define DALIB_H

#include <windows.h>

/*
 * DALib.h
 *
 * Freelancer's glue over the Digital Anvil component libraries.
 *
 * DALib::Startup() brings up DACOM, creates the system container and the
 * engine and acquires the component interfaces every game module uses; the
 * pointers are exported from the DLL as the globals below, which is where the
 * game and its other modules (Common, Server, RemoteClient, ...) take them
 * from.
 *
 * DALib.dll also holds the DirectPlay networking classes (DPClient.h,
 * DPServer.h, DPClientProxy.h, DPMsgList.h, DPMessage.h), the connection to
 * the global server list (GunWrapper.h) and the MD5 digest (MD5Hash.h).
 *
 * The game, RemoteServer and RemoteClient derive their connections from the
 * exported networking classes.
 */

#ifndef DALIB_DEC
#define DALIB_DEC __declspec(dllimport)
#endif

struct ICOManager;
struct IFileSystem;
struct IEngine;
struct IEngine2;
struct IAnimation2;
struct IChannel;
struct IRenderer2;
struct IHardpoint;
struct IDeformable;
struct IStreamer2;
struct ISoundManager;
struct IRenderPipeline;
struct IRPDraw;
struct IRPIndexBuffer;
struct IRPVertexBuffer;
struct ITextureLibrary2;
struct IMaterialLibrary;
struct IMaterialBatcher2;
struct IMatAnimLibrary;
struct IVMeshLibrary;
struct IVertexBufferManager;
struct IAlchemy;
struct IFxRuntime;
struct IFxEffectLibrary;

//-----------------------------------------------------------------------------
// Application hooks. The game installs them; DALib reports through them.
//-----------------------------------------------------------------------------

extern DALIB_DEC void (*FatalErrorFn)(unsigned int id, const char* text);

// Returns whether to go on.
extern DALIB_DEC bool (*CriticalWarningFn)(unsigned int id, const char* text);

// The warnings DALib reports through CriticalWarningFn.
enum
{
	DALIB_WARNING_SOUND_INIT_FAILED = 211,		// the sound manager or the streamer did not start
	DALIB_WARNING_DIRECTPLAY_MISSING = 212,		// DirectPlay 8 is not installed
};

//-----------------------------------------------------------------------------

namespace DALib
{
	extern DALIB_DEC IEngine2*				Engine2;
	extern DALIB_DEC IEngine*				Engine;
	extern DALIB_DEC IStreamer2*			Streamer;
	extern DALIB_DEC IAnimation2*			Anim;
	extern DALIB_DEC IChannel*				Channel;
	extern DALIB_DEC IRenderer2*			Renderer;
	extern DALIB_DEC IHardpoint*			Hardpoint;
	extern DALIB_DEC ITextureLibrary2*		TextureLib;

	// The render pipeline is published under the name of its current
	// revision: the object is an IRenderPipeline8B (<RP9/RenderPipeline.h>).
	// The type of the pointer keeps the name the game modules import.
	extern DALIB_DEC IRenderPipeline*		Pipeline;

	extern DALIB_DEC IRPDraw*				RPDraw;
	extern DALIB_DEC IRPIndexBuffer*		RPIndexBuffer;
	extern DALIB_DEC IRPVertexBuffer*		RPVertexBuffer;
	extern DALIB_DEC IFileSystem*			Data;
	extern DALIB_DEC ICOManager*			Dacom;
	extern DALIB_DEC ISoundManager*			Sound;
	extern DALIB_DEC IDeformable*			Deform;
	extern DALIB_DEC IMaterialLibrary*		MaterialLib;
	extern DALIB_DEC IMaterialBatcher2*		MaterialBatcher;
	extern DALIB_DEC IMatAnimLibrary*		MatAnimLibrary;
	extern DALIB_DEC IVMeshLibrary*			VMeshLibrary;
	extern DALIB_DEC IVertexBufferManager*	VertexBuffer;
	extern DALIB_DEC IAlchemy*				Alchemy;
	extern DALIB_DEC IFxRuntime*			FxRuntime;
	extern DALIB_DEC IFxEffectLibrary*		FxEffectLibrary;

	// Starts DACOM from 'iniFile' (NULL: DACOM.INI in the current directory,
	// else next to the DLL), then creates the system container, the engine
	// and the effect library. The sound components are optional: when they
	// fail to start, the application is asked through CriticalWarningFn
	// whether to go on without sound, and its answer is the result.
	DALIB_DEC bool Startup(HWND hWnd, const char* iniFile);

	// Opens the directory 'path' as the data file system (DALib::Data).
	DALIB_DEC void OpenData(const char* path);
	DALIB_DEC void CloseData();

	// Releases everything Startup() acquired and shuts DACOM down.
	DALIB_DEC void Shutdown(HWND hWnd);

	// The DirectPlay application id of Freelancer's network sessions: what
	// a CDPServer hosts with when it is given no other, and what the client
	// transport connects to. {A690F026-26F0-4E57-ACA0-ECF868E48D21}
	inline constexpr GUID APPLICATION_GUID =
	{ 0xa690f026, 0x26f0, 0x4e57, { 0xac, 0xa0, 0xec, 0xf8, 0x68, 0xe4, 0x8d, 0x21 } };
}

#endif // DALIB_H
