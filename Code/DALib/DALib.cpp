#include <DACOM.h>

#include "DALib.h"
#include "Internal.h"

#include <Alchemy/IAlchemy.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IAnim.h>
#include <EngBase/IChannel.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <ReadFile/FileSys.h>
#include <RendComp/IRenderer.h>
#include <RendComp/VMesh/IVMesh.h>
#include <RP9/RenderPipeline.h>
#include <RP9/RPDraw.h>
#include <RP9/RPIndexBuffer.h>
#include <RP9/RPVertexBuffer.h>
#include <RP9/VertexBufferManager.h>
#include <Shading/IMaterialAnimation.h>
#include <Shading/IMaterialBatcher.h>
#include <Shading/IMaterialLibrary.h>
#include <Shading/ITextureLibrary.h>
#include <Sound/ISoundManager.h>
#include <Sound/IStreamer.h>
#include <System/ISystem.h>

#include <windows.h>
#include <unknwn.h>
#include <io.h>
#include <stdlib.h>

/*
 * DALib.cpp
 *
 * Startup and shutdown of the Digital Anvil component libraries.
 *
 * The DA libraries are DACOM components. DACOM.INI lists the DLLs to load and
 * the components that make up the two containers the game uses:
 *
 *	[System]	the system container (system.dll) aggregates the platform
 *				services: render pipeline (rp9.dll), texture / material
 *				libraries and the material batcher (shading.dll,
 *				flmaterials.dll), vertex buffer manager, sound manager and
 *				streamer, Alchemy effects
 *
 *	[Engine]	the engine (engbase.dll) aggregates the scene components:
 *				renderer and mesh libraries (rendcomp.dll), animation,
 *				hardpoints, channels, deformable meshes
 *
 * Startup() creates both, asks them for the interfaces below and keeps one
 * reference to each in the exported DALib::... globals. Shutdown() gives the
 * references back in the reverse order of their dependencies and complains
 * when somebody else still holds on to a component.
 *
 * Order of destruction (see Shutdown):
 *
 *	1. effect library		needs Alchemy and the renderer
 *	2. engine components	channel, animation, renderer, hardpoint, deformable
 *	3. engine				the count Release() returns must reach zero here
 *	4. system components	texture library, material batcher / library,
 *							Alchemy, effect runtime, vertex buffers, streamer,
 *							sound manager, the three render pipeline interfaces
 *	5. render pipeline		the last reference to it brings the system
 *							container down; references that are still out are
 *							forced off
 *	6. DACOM
 */

DALIB_DEC void (*FatalErrorFn)(unsigned int id, const char* text) = nullptr;
DALIB_DEC bool (*CriticalWarningFn)(unsigned int id, const char* text) = nullptr;

namespace DALib
{
	IEngine2*				Engine2 = nullptr;
	IEngine*				Engine = nullptr;
	IStreamer2*				Streamer = nullptr;
	IAnimation2*			Anim = nullptr;
	IChannel*				Channel = nullptr;
	IRenderer2*				Renderer = nullptr;
	IHardpoint*				Hardpoint = nullptr;
	ITextureLibrary2*		TextureLib = nullptr;
	IRenderPipeline*		Pipeline = nullptr;
	IRPDraw*				RPDraw = nullptr;
	IRPIndexBuffer*			RPIndexBuffer = nullptr;
	IRPVertexBuffer*		RPVertexBuffer = nullptr;
	IFileSystem*			Data = nullptr;
	ICOManager*				Dacom = nullptr;
	ISoundManager*			Sound = nullptr;
	IDeformable*			Deform = nullptr;
	IMaterialLibrary*		MaterialLib = nullptr;
	IMaterialBatcher2*		MaterialBatcher = nullptr;
	IMatAnimLibrary*		MatAnimLibrary = nullptr;
	IVMeshLibrary*			VMeshLibrary = nullptr;
	IVertexBufferManager*	VertexBuffer = nullptr;
	IAlchemy*				Alchemy = nullptr;
	IFxRuntime*				FxRuntime = nullptr;
	IFxEffectLibrary*		FxEffectLibrary = nullptr;
}

// The reference count the last Release() returned. Shutdown() looks at it to
// see whether the engine and the system container are really gone.
static U32 g_refCount = 0;

template <class Type>
static void ReleaseComponent(Type*& component)
{
	if (component != nullptr)
	{
		g_refCount = component->Release();
		component = nullptr;
	}
}

// The render pipeline as the interface it is (see DALib.h).
static IRenderPipeline8B*& PipelineInterface()
{
	return reinterpret_cast<IRenderPipeline8B*&>(DALib::Pipeline);
}

// Creates the system container, an aggregate: the inner component is
// initialized through IAggregateComponent before the container interface is
// taken from it.
static ISystemContainer* CreateSystemContainer()
{
	ISystemContainer* system = nullptr;
	IDAComponent* inner;
	IAggregateComponent* aggregate;
	AGGDESC adesc = "SystemContainer";

	if (DALib::Dacom->CreateInstance(&adesc, (void**)&inner) == GR_OK)
	{
		GENRESULT result = inner->QueryInterface(IID_IAggregateComponent, (void**)&aggregate);

		if (result == GR_OK)
		{
			result = aggregate->Initialize();
			aggregate->Release();
		}

		if (result == GR_OK)
		{
			if (inner->QueryInterface(IID_ISystemContainer, (void**)&system) == GR_OK)
			{
				inner->Release();
			}
		}
	}

	return system;
}

// Hands DACOM its configuration: the given file or, without one, DACOM.INI
// in the current directory or else next to this DLL.
static GENRESULT SetConfiguration(const char* iniFile)
{
	if (iniFile != nullptr)
	{
		return DALib::Dacom->SetINIConfig(iniFile);
	}

	if (_access("DACOM.INI", 4) == 0)
	{
		return DALib::Dacom->SetINIConfig("DACOM.INI");
	}

	char module[MAX_PATH];
	char drive[_MAX_DRIVE];
	char dir[_MAX_DIR];
	char path[_MAX_PATH];

	GetModuleFileNameA(g_hInstance, module, sizeof(module));
	_splitpath(module, drive, dir, nullptr, nullptr);
	_makepath(path, drive, dir, "DACOM.INI", nullptr);

	return DALib::Dacom->SetINIConfig(path);
}

// Starts the sound manager and the streamer. Returns false when one of them
// failed; it is released then, and the game runs without it.
static bool StartSound(HWND hWnd)
{
	bool started = true;

	if (DALib::Sound != nullptr)
	{
		if (DALib::Sound->startup(hWnd, SM_USE_2D_HARDWARE | SM_USE_3D_HARDWARE | SM_USE_RIGHT_HANDED_SYSTEM | SM_USE_3D_SOFTWARE_LIGHT) != GR_OK)
		{
			started = false;
			DALib::Sound->shutdown();
			ReleaseComponent(DALib::Sound);
		}
	}

	if (DALib::Streamer != nullptr)
	{
		// The streamer plays through the DirectSound device of the sound
		// manager, if that has one.
		IUnknown* directSound = nullptr;

		if (DALib::Sound != nullptr)
		{
			DALib::Sound->get_directsound_interface((void**)&directSound);
		}

		STREAMERDESC sdesc;

		sdesc.lpDSound = reinterpret_cast<IDirectSound*>(directSound);
		sdesc.hMainWindow = hWnd;
		sdesc.uMsg = 0;

		if (!DALib::Streamer->Init(&sdesc))
		{
			started = false;
			ReleaseComponent(DALib::Streamer);
		}

		ReleaseComponent(directSound);
	}

	return started;
}

bool DALib::Startup(HWND hWnd, const char* iniFile)
{
	Dacom = DACOM_Acquire();

	if (Dacom == nullptr || SetConfiguration(iniFile) != GR_OK)
	{
		OutputDebugStringA("ERROR: creating DACOM with INI file\n");
		return false;
	}

	bool result = true;

	//
	// the system container and its components
	//

	ISystemContainer* system = CreateSystemContainer();

	if (system != nullptr)
	{
		system->LoadSystemComponents();

		system->QueryInterface(IID_ISoundManager, (void**)&Sound);
		system->QueryInterface(IID_IStreamer2, (void**)&Streamer);
		system->QueryInterface(IID_IRenderPipeline8B, (void**)&Pipeline);
		if (Pipeline != nullptr)
		{
			PipelineInterface()->QueryInterface(IID_IRPDraw, (void**)&RPDraw);
			PipelineInterface()->QueryInterface(IID_IRPIndexBuffer, (void**)&RPIndexBuffer);
			PipelineInterface()->QueryInterface(IID_IRPVertexBuffer, (void**)&RPVertexBuffer);
		}
		system->QueryInterface(IID_ITextureLibrary2, (void**)&TextureLib);
		system->QueryInterface(IID_IMaterialLibrary, (void**)&MaterialLib);
		system->QueryInterface(IID_IMaterialBatcher2, (void**)&MaterialBatcher);
		system->QueryInterface(IID_IVertexBufferManager, (void**)&VertexBuffer);
		system->QueryInterface(IID_IAlchemy, (void**)&Alchemy);
		system->QueryInterface(IID_IFxRuntime, (void**)&FxRuntime);
		system->QueryInterface(IID_IMatAnimLibrary, (void**)&MatAnimLibrary);
		system->QueryInterface(IID_IVMeshLibrary, (void**)&VMeshLibrary);

		// The sound components are optional: the application decides whether
		// to go on without them.
		if (!StartSound(hWnd))
		{
			result = ReportCriticalWarning(DALIB_WARNING_SOUND_INIT_FAILED);
		}
	}

	//
	// the engine and its components
	//

	DACOMDESC desc = "Engine";

	if (Dacom->CreateInstance(&desc, (void**)&Engine) == GR_OK)
	{
		Engine->load_engine_components(system);

		Engine->QueryInterface(IID_IAnimation2, (void**)&Anim);
		Engine->QueryInterface(IID_IRenderer2, (void**)&Renderer);
		Engine->QueryInterface(IID_IHardpoint, (void**)&Hardpoint);
		Engine->QueryInterface(IID_IDeformable, (void**)&Deform);
		Engine->QueryInterface(IID_IChannel, (void**)&Channel);
		Engine->QueryInterface(IID_IEngine2, (void**)&Engine2);
	}

	desc = "FxEffectLibrary";

	if (Dacom->CreateInstance(&desc, (void**)&FxEffectLibrary) == GR_OK)
	{
		FxEffectLibrary->Initialize(Alchemy, Alchemy);
	}

	if (system != nullptr)
	{
		system->Release();
	}

	return result;
}

void DALib::OpenData(const char* path)
{
	DAFILEDESC fdesc = path;

	fdesc.lpImplementation = "DOS";

	Dacom->CreateInstance(&fdesc, (void**)&Data);
}

void DALib::CloseData()
{
	ReleaseComponent(Data);
}

void DALib::Shutdown(HWND hWnd)
{
	OutputDebugStringA("DALib::Shutdown () ENTER\n");

	if (FxEffectLibrary != nullptr)
	{
		FxEffectLibrary->Shutdown();
	}

	IRenderPipeline8B* pipeline = PipelineInterface();

	ReleaseComponent(FxEffectLibrary);

	//
	// engine components
	//

	ReleaseComponent(Channel);
	ReleaseComponent(Anim);
	ReleaseComponent(Renderer);
	ReleaseComponent(Hardpoint);
	ReleaseComponent(Deform);
	ReleaseComponent(Engine2);
	ReleaseComponent(Engine);

	if (g_refCount != 0)
	{
		GENERAL_WARNING("DA ENGINE: trailing references");
	}

	//
	// system components
	//

	ReleaseComponent(TextureLib);
	ReleaseComponent(MaterialBatcher);
	ReleaseComponent(MaterialLib);

	if (Alchemy != nullptr)
	{
		Alchemy->clear_nodes();
		Alchemy->release_vertex_buffer();
		ReleaseComponent(Alchemy);
	}

	ReleaseComponent(FxRuntime);

	if (VertexBuffer != nullptr)
	{
		VertexBuffer->cleanup();
		ReleaseComponent(VertexBuffer);
	}

	ReleaseComponent(Streamer);

	if (Sound != nullptr)
	{
		Sound->shutdown();
		ReleaseComponent(Sound);
	}

	ReleaseComponent(RPDraw);
	ReleaseComponent(RPIndexBuffer);
	ReleaseComponent(RPVertexBuffer);

	if (Pipeline != nullptr)
	{
		PipelineInterface()->shutdown();
		ReleaseComponent(PipelineInterface());
	}

	// The count of the last component that was released, which is the
	// pipeline if there was one, has to be zero by now. (Without a pipeline,
	// as on the dedicated server, the shipped code releases through NULL
	// here when the count is not.)
	while (g_refCount != 0 && pipeline != nullptr)
	{
		GENERAL_WARNING("******* DA SYSTEM: trailing references *******");
		g_refCount = pipeline->Release();
	}

	if (Dacom != nullptr)
	{
		Dacom->ShutDown();
		Dacom = nullptr;
	}

	OutputDebugStringA("DALib::Shutdown () EXIT\n");
}
