#include <windows.h>

#include <algorithm>
#include <list>

#include <Common/Archetype.h>
#include <Common/CBeam.h>
#include <Common/CEScanner.h>
#include <Common/CEqObj.h>
#include <Common/CEquip.h>
#include <Common/CShip.h>
#include <Common/CSimple.h>
#include <Common/CacheString.h>
#include <Common/CmnAsteroid.h>
#include <Common/Common.h>
#include <Common/DamageList.h>
#include <Common/ID_String.h>
#include <Common/INI_Reader.h>
#include <Common/MetaList.h>
#include <Common/PhySys.h>
#include <Common/TString.h>
#include <Common/Universe.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <FLMaterials/IFLAppearance.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "PerfOptions.h"
#include "cmn/CliArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/EngineLight.h"
#include "cmn/OpenGL.h"
#include "cmn/ShapeDB.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "cmn/Timing.h"
#include "cmn/Voice.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "space/ClientHandlers.h"
#include "space/CliAsteroid.h"
#include "space/GameLit.h"
#include "space/GameObject.h"
#include "space/Nebula.h"
#include "space/ObjDB.h"
#include "space/PlanetRing.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/SpaceDust.h"
#include "space/StarEffects.h"
#include "space/StarSphere.h"
#include "space/StarSys.h"
#include "space/TradeLane.h"

/*
 * space/StarSys.cpp
 *
 * The client's star system. StarSys_Load reads the system file: the solars'
 * archetypes preloaded, then its sections - [SystemInfo] (the clear colour,
 * the far clip plane), [Music], [Archetype] (archetypes, sounds and voice
 * lines kept loaded while the system is), [Ambient], [Background] (the star
 * sphere), [Dust], [LightSource], [Object] (space/Solar.cpp's Solar_Create),
 * [TexturePanels], [Asteroids] and [Nebula]. StarSys_Unload lets everything
 * go again; the archetypes in use when the system is left stay loaded until
 * the next one is in.
 *
 * Each frame StarSys_Update moves the nebulae, rings and asteroids and picks
 * the music: the system's (or its zone's, or the mission's) space music,
 * danger - a hostile on the scanner -, battle - a hostile fired at the
 * player or was hit by him - or the mission's own music. The nebulae give
 * the zone, the fog and the ambient light of a point.
 */

namespace
{
	// The music categories.
	enum MusicCategory
	{
		MUSIC_SPACE = 0,
		MUSIC_DANGER = 1,
		MUSIC_BATTLE = 2,
		MUSIC_SPECIAL = 3,				// the mission's own
		MUSIC_NONE = 4,					// the player's ship jumps
	};

	// The zone property of the zones with music of their own.
	const unsigned long ZONE_MUSIC = 0x00400000;

	// How often the scanner is looked at for hostiles (s).
	const float DANGER_INTERVAL = 2.0f;

	// The value the danger timer is reset to: the scanner looked at the next
	// frame.
	const float DANGER_NOW = 1000.0f;

	// The star_sphere option's name (a string resource).
	const int IDS_STAR_SPHERE = 1403;

	// Liberty: an object is lit by up to this many game lights (the shipped
	// game: the four strongest), so that the many lights of beam weapons do
	// not go missing.
	const int MAX_OBJECT_LIGHTS = 128;

	// A voice line kept loaded while the system is.
	struct VoiceLine
	{
		unsigned int voice;
		unsigned int line;
	};

	// The archetypes in use when a system is left, kept loaded until the next
	// one is in.
	std::list<Archetype::Root*> switchArchetypes;

	struct SystemSwitchArchEnumerator : public Archetype::ArchEnumerator
	{
		bool enumerate(Archetype::Root* arch) override
		{
			if (arch->GetRef() > 0)
			{
				arch->AddRef();
				switchArchetypes.push_back(arch);
			}
			return true;
		}
	};

	RGB spaceColor = {0, 0, 64};				// space_color (the screen is cleared with it)
	unsigned char systemAmbient[3];				// [Ambient] color
	RGB ambient;								// the system's ambient light, brightened by the option
	RGB zoneAmbient;							// blended with a nebula's

	const Universe::ISystem* currentSystem = nullptr;

	// The music: the system's of each category, the mission's (0: the
	// system's), the mission's fade time (-1: music_fade_time) and whether it
	// loops.
	unsigned int musicSpace;
	unsigned int musicDanger;
	unsigned int musicBattle;
	unsigned int musicSpecial;
	unsigned int overrideSpace;
	unsigned int overrideDanger;
	unsigned int overrideBattle;
	unsigned int overrideSpecial;
	float musicFade;
	bool musicLoop;

	int musicCategory = MUSIC_SPACE;
	unsigned int currentMusic = 0;				// the music played
	bool crossfading = false;					// a new category's music fades in
	float crossfadeTime = 0.0f;
	bool battleTrigger = false;					// a hostile fired at the player or was hit by him
	float dangerTimer = 0.0f;					// since the scanner was looked at
	bool danger = false;						// a hostile on the scanner

	double collisionTime = 0.0;					// until then the player's ship collides with nothing (multiplayer)

	StarSphere starSphere;
	std::list<INebula*> nebulae;
	ShapeMap texturePanels;						// [TexturePanels]

	std::list<Archetype::Root*> solarArchetypes;		// the system's solars' (until it is loaded)
	std::list<Archetype::Root*> preloadedArchetypes;	// [Archetype]
	std::list<ID_String> sounds;						// [Archetype] snd
	std::list<VoiceLine> voiceLines;					// [Archetype] voice

	// The star_sphere option: the background's detail.
	void SetStarSphereDetail(float value)
	{
		if (value > 0.75f)
		{
			starSphere.detail = 3;
		}
		else if (value > 0.5f)
		{
			starSphere.detail = 2;
		}
		else if (value > 0.001f)
		{
			starSphere.detail = 1;
		}
		else
		{
			starSphere.detail = 0;
		}
	}

	PerfOptions::Registrar starSphereOption(new PerfOptions::CallbackClass("star_sphere", SetStarSphereDetail),
		IDS_STAR_SPHERE);

	// An archetype of the system file kept loaded (with its materials) until
	// the system is.
	void PreloadArchetype(const char* name, Archetype::AClassType type)
	{
		// (The shipped game goes on with an uninitialised archetype for an
		// unknown one or another type.)
		Archetype::Root* arch = nullptr;

		switch (type)
		{
		case Archetype::ROOT:
			arch = Archetype::GetSimple(Archetype::GetSimpleID(ID_String(name)));
			break;

		case Archetype::SOLAR:
		{
			unsigned int id = Archetype::GetSolarID(ID_String(name));
			if (IsNullID(id))
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: unknown Solar archetype (%s)\n", __FILE__,
					__LINE__, name);
				break;
			}
			arch = Archetype::GetSolar(id);
			break;
		}

		case Archetype::ASTEROID:
		{
			unsigned int id = Archetype::GetAsteroidID(ID_String(name));
			if (IsNullID(id))
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: unknown Asteroid archetype (%s)\n", __FILE__,
					__LINE__, name);
				break;
			}
			arch = Archetype::GetAsteroid(id);
			break;
		}

		default:
			break;
		}

		if (arch == nullptr)
		{
			return;
		}

		static_cast<Archetype::CliRoot*>(arch->cliObj)->InitMaterials(false);
		arch->AddRef();
		solarArchetypes.push_back(arch);
	}

	// The archetypes of the system file's solars loaded.
	void PreloadSolars(const char* file)
	{
		INI_Reader ini;
		if (!ini.open(file, false))
		{
			return;
		}
		while (ini.read_header())
		{
			if (!ini.is_header("Object"))
			{
				continue;
			}
			while (ini.read_value())
			{
				if (ini.is_value("archetype"))
				{
					PreloadArchetype(ini.get_value_string(), Archetype::SOLAR);
				}
			}
		}
	}

	// The archetypes of a list let go, the list emptied.
	void ReleaseList(std::list<Archetype::Root*>& archetypes)
	{
		for (Archetype::Root* arch : archetypes)
		{
			arch->Release();
		}
		archetypes.clear();
	}

	// An [Archetype] section: its archetypes, sounds and voice lines kept
	// loaded while the system is.
	void PreloadArchetypes(INI_Reader& ini)
	{
		while (ini.read_value())
		{
			const char* name = ini.get_value_string();
			if (ini.is_value("snd"))
			{
				Sound_AddRef(ID_String(name), 1);
				sounds.push_back(ID_String(name));
				continue;
			}
			if (ini.is_value("voice"))
			{
				unsigned int voice = CreateID(ini.get_value_string(0));
				unsigned int line = CreateID(ini.get_value_string(1));
				StarSys_PreloadVoiceLine(voice, line);
				continue;
			}

			ID_String id(name);
			Archetype::Root* arch = nullptr;
			if (ini.is_value("ship"))
			{
				arch = Archetype::GetShipByName(id);
			}
			else if (ini.is_value("equipment"))
			{
				arch = Archetype::GetEquipmentByName(id);
			}
			else if (ini.is_value("simple"))
			{
				arch = Archetype::GetSimpleByName(id);
			}
			else if (ini.is_value("solar"))
			{
				arch = Archetype::GetSolarByName(id);
			}
			else if (ini.is_value("asteroid"))
			{
				arch = Archetype::GetAsteroidByName(id);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown (or old-style) preload archetype\n  (%s)",
					__FILE__, __LINE__, ini.get_line_ptr());
			}

			if (arch != nullptr)
			{
				arch->load();
				if (arch->cliObj != nullptr)
				{
					arch->cliObj->load(true);
				}
				preloadedArchetypes.push_back(arch);
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Failed to preload archetype\n  %s", __FILE__,
					__LINE__, ini.get_line_ptr());
			}
		}
	}

	// The system file read.
	void LoadSystemFile(const char* file)
	{
		ObjDB_FreeSpatial();
		ResetCameraFarDistance();

		bool asteroidsLoaded = false;

		INI_Reader ini;
		if (!ini.open(file, false))
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: unknown system (%s)\n", __FILE__, __LINE__, file);
			ObjDB_BuildSpatial();
			return;
		}

		while (ini.read_header())
		{
			if (ini.is_header("System") || ini.is_header("SystemInfo"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("space_color"))
					{
						spaceColor.r = static_cast<U8>(ini.get_value_float(0));
						spaceColor.g = static_cast<U8>(ini.get_value_float(1));
						spaceColor.b = static_cast<U8>(ini.get_value_float(2));
					}
					else if (ini.is_value("space_farclip"))
					{
						SetCameraFarDistance(ini.get_value_float(0));
					}
				}
			}
			else if (ini.is_header("Music"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("space"))
					{
						musicSpace = CreateID(ini.get_value_string());
					}
					else if (ini.is_value("danger"))
					{
						musicDanger = CreateID(ini.get_value_string());
					}
					else if (ini.is_value("battle"))
					{
						musicBattle = CreateID(ini.get_value_string());
					}
					else if (ini.is_value("explore"))
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: explore music is obsolete in system file %s, valid types are space, danger and battle",
							__FILE__, __LINE__, file);
					}
				}
			}
			else if (ini.is_header("Archetype"))
			{
				PreloadArchetypes(ini);
			}
			else if (ini.is_header("Ambient"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("color"))
					{
						systemAmbient[0] = static_cast<unsigned char>(ini.get_value_float(0));
						systemAmbient[1] = static_cast<unsigned char>(ini.get_value_float(1));
						systemAmbient[2] = static_cast<unsigned char>(ini.get_value_float(2));
					}
				}
			}
			else if (ini.is_header("Background"))
			{
				starSphere.read(ini);
			}
			else if (ini.is_header("Dust"))
			{
				CacheString dust;
				while (ini.read_value())
				{
					if (ini.is_value("spacedust"))
					{
						dust = ini.get_value_string();
					}
				}
				SpaceDust_SetSystem(dust);
			}
			else if (ini.is_header("LightSource"))
			{
				GameLight* light = new GameLight;
				light->read(ini);
				light->release();
			}
			else if (ini.is_header("Object"))
			{
				Solar_Create(ini);
			}
			else if (ini.is_header("TexturePanels"))
			{
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						texturePanels.load(GetFullFilename(ini.get_value_string()), nullptr);
					}
				}
			}
			else if (ini.is_header("Asteroids"))
			{
				if (!asteroidsLoaded)
				{
					CmnAsteroid::Load(currentSystem != nullptr ? currentSystem->get_id() : 0);
					asteroidsLoaded = true;
				}

				TString<256> field;
				TString<64> zone;
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						field = ini.get_value_string();
					}
					else if (ini.is_value("zone"))
					{
						zone = ini.get_value_string();
					}
				}
				CliAsteroid_CreateField(field, zone);
			}
			else if (ini.is_header("Nebula"))
			{
				INebula* nebula = nullptr;
				TString<256> field;
				TString<64> zone;
				while (ini.read_value())
				{
					if (ini.is_value("file"))
					{
						field = ini.get_value_string();
						if (nebula == nullptr)
						{
							nebula = Nebula_Create();
						}
					}
					else if (ini.is_value("zone"))
					{
						zone = ini.get_value_string();
					}
				}
				if (nebula != nullptr)
				{
					// A nebula whose zone is missing is dropped.
					nebula->load(field, zone);
					if (nebula->get_zone())
					{
						nebulae.push_back(nebula);
					}
					else
					{
						Nebula_Destroy(nebula);
					}
				}
			}
		}
		ini.close();

		ObjDB_BuildSpatial();
	}

	// PhySys's collision filter (multiplayer): beams collide; the player's
	// ship (or what the player owns) only once its delay is over; the other
	// objects not (the server decides).
	IVP_BOOL CollisionFilter(IVP_Real_Object* a, IVP_Real_Object* b)
	{
		if (SinglePlayer() || a == nullptr || b == nullptr)
		{
			return IVP_TRUE;
		}

		CObject* objectA = static_cast<CObject*>(a->client_data);
		CObject* objectB = static_cast<CObject*>(b->client_data);
		if (CBeam::cast(objectA) != nullptr || CBeam::cast(objectB) != nullptr)
		{
			return IVP_TRUE;
		}

		CSimple* simpleA = CSimple::cast(objectA);
		CSimple* simpleB = CSimple::cast(objectB);
		unsigned int ownerA = simpleA != nullptr ? simpleA->ownerPlayer : 0;
		unsigned int ownerB = simpleB != nullptr ? simpleB->ownerPlayer : 0;
		if (ownerA == clientID || ownerB == clientID)
		{
			return Timing_GetTotalTime() <= collisionTime ? IVP_FALSE : IVP_TRUE;
		}
		return IVP_FALSE;
	}

	// The system file's archetypes, sounds and voice lines let go.
	void ReleaseArchetypes()
	{
		ReleaseList(preloadedArchetypes);

		for (const ID_String& sound : sounds)
		{
			Sound_Release(sound);
		}
		sounds.clear();

		for (const VoiceLine& line : voiceLines)
		{
			VoiceProfile* profile = Voice_Find(line.voice);
			if (profile == nullptr)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice %u is invalid\n", __FILE__, __LINE__,
					line.voice);
				continue;
			}

			Archetype::ISound* sound = profile->find_line(line.line);
			if (sound != nullptr)
			{
				sound->Release();
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice message %u is invalid for voice %u\n",
					__FILE__, __LINE__, line.line, line.voice);
			}
		}
		voiceLines.clear();
	}

	// The other object is hostile to the player.
	bool IsHostile(GameObject* object)
	{
		return NeuroNet_GetAttitude(Space_GetPlayer(), object) == -1;
	}

	// A hostile on the player's scanner.
	bool HostileOnScanner()
	{
		CShip* ship = CShip::cast(Space_GetPlayer());
		if (ship == nullptr)
		{
			return false;
		}

		CEScanner* scanner = static_cast<CEScanner*>(ship->equipManager.FindFirst(CEquip::SCANNER_TYPE));
		if (scanner == nullptr)
		{
			return false;
		}

		for (int i = 0; i < scanner->scanList.count; i++)
		{
			IObjRW* object = scanner->scanList.list[i].get();
			if (object != nullptr && IsHostile(static_cast<GameObject*>(object)))
			{
				return true;
			}
		}
		return false;
	}
}

// ---- The background --------------------------------------------------------------

void StarSys_DrawBackground(ICamera* camera)
{
	if (GetConfigOption(CONFIG_BACKGROUND) && GetConfigOption(CONFIG_STARS))
	{
		starSphere.draw(camera);
	}
}

void StarSphere::draw(ICamera* camera)
{
	if (!GetConfigOption(CONFIG_BACKGROUND))
	{
		return;
	}

	update();

	COMPTR<IFLAppearance> appearance;
	if (DALib::Engine->QueryInterface(IID_IFLAppearance, appearance) != GR_OK)
	{
		return;
	}
	if (basicStars.is_valid())
	{
		appearance->render_starsphere(camera, basicStars.instance);
	}
	if (complexStars.is_valid())
	{
		appearance->render_starsphere(camera, complexStars.instance);
	}
	if (nebulae.is_valid())
	{
		appearance->render_starsphere(camera, nebulae.instance);
	}
}

// ---- The music ---------------------------------------------------------------------

void StarSys_OnShipDamaged(GameObject* ship, const DamageList* damage)
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr)
	{
		return;
	}

	unsigned int id = player->get_id();
	unsigned int inflictor = damage->get_inflictor_id();
	bool battle = false;
	if (ship->get_id() == id && IsHostile(ObjDB_FindByID(inflictor, OBJDB_ANY)))
	{
		battle = true;
	}
	if (inflictor == id && IsHostile(ship))
	{
		battle = true;
	}
	if (battle)
	{
		battleTrigger = true;
	}
}

void StarSys_OnPlayerFired(unsigned int ship)
{
	GameObject* player = Space_GetPlayer();
	if (player == nullptr || ship != player->get_id())
	{
		return;
	}

	CShip* cship = CShip::cast(ObjDB_FindByID(ship, OBJDB_ANY));
	if (cship == nullptr)
	{
		return;
	}
	IObjRW* target = cship->get_target();
	if (target != nullptr && IsHostile(static_cast<GameObject*>(target)))
	{
		battleTrigger = true;
	}
}

void StarSys_SetMusicOverride(unsigned int space, unsigned int danger, unsigned int battle, unsigned int special,
	float fade, bool once)
{
	overrideSpace = space;
	overrideDanger = danger;
	overrideBattle = battle;
	overrideSpecial = special;
	musicFade = fade;
	musicLoop = !once;
}

void StarSys_ClearMusicOverride()
{
	overrideSpecial = 0;
	overrideBattle = 0;
	overrideDanger = 0;
	overrideSpace = 0;
	musicFade = -1.0f;
	musicLoop = true;
}

void StarSys_PreloadVoiceLine(unsigned int voice, unsigned int line)
{
	VoiceProfile* profile = Voice_Find(voice);
	if (profile == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice %u is invalid\n", __FILE__, __LINE__, voice);
		return;
	}

	Archetype::ISound* sound = profile->find_line(line);
	if (sound == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: Voice message %u is invalid for voice %u\n",
			__FILE__, __LINE__, line, voice);
		return;
	}

	sound->AddRef();
	voiceLines.push_back({voice, line});
}

bool StarSys_IsVoiceLinePreloaded(unsigned int voice, unsigned int line)
{
	for (const VoiceLine& entry : voiceLines)
	{
		if (entry.line == line && entry.voice == voice)
		{
			return true;
		}
	}
	return false;
}

// ---- The system --------------------------------------------------------------------

void StarSys_SetCollisionDelay(double seconds)
{
	collisionTime = Timing_GetTotalTime() + seconds;
}

void StarSys_Load(unsigned int system)
{
	RefreshLoadingProgress();

	// An invalid system is loaded empty (no file to read).
	char file[MAX_PATH] = "";
	currentSystem = Universe::get_system(system);
	if (currentSystem == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Player trying to ENTER invalid system");
	}
	else
	{
		Universe::get_filename(file, currentSystem->get_file());
	}

	musicSpecial = overrideSpecial = 0;
	musicBattle = overrideBattle = 0;
	musicDanger = overrideDanger = 0;
	musicSpace = overrideSpace = 0;
	musicLoop = true;
	musicFade = -1.0f;

	musicCategory = MUSIC_SPACE;
	currentMusic = 0;
	crossfading = false;
	crossfadeTime = 0.0f;
	battleTrigger = false;
	dangerTimer = DANGER_NOW;
	danger = false;

	PreloadSolars(file);

	PhySys::m_pCollisionFilter = CollisionFilter;
	PhySys::Startup(system);

	RefreshLoadingProgress();
	LoadSystemFile(file);
	RefreshLoadingProgress();

	ReleaseList(solarArchetypes);

	RefreshLoadingProgress();

	CEqObj* player = CEqObj::cast(Space_GetPlayer());
	if (player != nullptr)
	{
		player->connect(clientObjDB);
	}

	// The archetypes kept over the system switch let go.
	ReleaseList(switchArchetypes);
}

void StarSys_Unload(GameObject* keep)
{
	if (keep != nullptr)
	{
		SystemSwitchArchEnumerator enumerator;
		Archetype::EnumSimples(&enumerator);
		Archetype::EnumShips(&enumerator);
		Archetype::EnumSolars(&enumerator);
		Archetype::EnumAsteroids(&enumerator);
		Archetype::EnumDynamicAsteroids(&enumerator);
		Archetype::EnumEquipment(&enumerator);
	}

	MetaList<GameObject> kept;
	kept.append(keep);
	if (keep != nullptr)
	{
		keep->reset_zone();
	}

	RefreshLoadingProgress();
	CliAsteroid_DestroyFields();
	if (!SinglePlayer())
	{
		CmnAsteroid::Unload(StarSys_GetSystem());
	}

	RefreshLoadingProgress();
	Tradelane_ReleaseAll();
	ObjDB_RemoveAll(&kept);
	GameLight_ClearTree();
	GameLight_Restart();
	PhySys::Shutdown(StarSys_GetSystem());

	RefreshLoadingProgress();
	starSphere.release();

	RefreshLoadingProgress();
	SpaceDust_Shutdown();

	RefreshLoadingProgress();
	StarEffects_DestroyAll();

	for (INebula* nebula : nebulae)
	{
		Nebula_Destroy(nebula);
	}
	nebulae.clear();

	PlanetRing_DestroyAll();
	texturePanels.unload();
	ReleaseArchetypes();

	RefreshLoadingProgress();
}

void StarSys_Shutdown()
{
	StarSys_Unload(nullptr);
}

unsigned int StarSys_GetSystem()
{
	return currentSystem != nullptr ? currentSystem->get_id() : 0;
}

const Universe::ISystem* StarSys_GetCurrentSystem()
{
	return currentSystem;
}

void StarSys_Update(float dt)
{
	ICamera* camera = GetCurrentCamera();
	if (camera != nullptr)
	{
		SpaceDust_Update(currentSystem, camera);
	}
	else
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"No active camera available upon StarSys update");
	}

	if (GetConfigOption(CONFIG_EFFECTS))
	{
		if (GetConfigOption(CONFIG_NEBULA))
		{
			for (INebula* nebula : nebulae)
			{
				nebula->update(camera, dt);
			}
		}

		for (IPlanetRing* ring : PlanetRing_GetRings())
		{
			ring->update(camera, dt);
		}
	}

	if (CliAsteroid_GetFieldCount() > 0)
	{
		if (!SinglePlayer() && GetConfigOption(CONFIG_ASTEROIDS))
		{
			CmnAsteroid::Update(clientObjDB, dt);
		}
		CliAsteroid_Update(camera, dt);
	}

	// The mission's music played once is over: the system's again.
	Sound::Source* music = nullptr;
	if (Sound_GetMusic(&music))
	{
		if (music->is_finished())
		{
			StarSys_ClearMusicOverride();
		}
		music->Release();
	}

	unsigned int space = overrideSpace == 0 ? musicSpace : overrideSpace;
	unsigned int dangerMusic = overrideDanger == 0 ? musicDanger : overrideDanger;
	unsigned int battleMusic = overrideBattle == 0 ? musicBattle : overrideBattle;
	unsigned int special = overrideSpecial == 0 ? musicSpecial : overrideSpecial;

	// The zone the player's ship is in may have its own space music.
	if (overrideSpace == 0)
	{
		GameObject* player = Space_GetPlayer();
		if (currentSystem != nullptr && player != nullptr)
		{
			const Universe::IZone* zone = currentSystem->find_zone_with_properties(player->get_position(), ZONE_MUSIC);
			if (zone != nullptr)
			{
				ID_String zoneMusic = zone->get_music();
				if (!zoneMusic.IsEmpty())
				{
					space = zoneMusic.id;
				}
			}
		}
	}

	bool battle = musicCategory == MUSIC_BATTLE;
	bool triggered = battleTrigger;
	battleTrigger = false;

	GameObject* player = Space_GetPlayer();
	bool jumping = player != nullptr && static_cast<Ship*>(player)->jumpState != 0;

	// Another battle trigger in battle keeps the battle music on longer.
	if (battle && triggered)
	{
		crossfading = true;
		crossfadeTime = 0.0f;
	}

	if (crossfading)
	{
		crossfadeTime += dt;
		if (crossfadeTime >= MUSIC_CROSS_FADE_DELAY)
		{
			crossfading = false;
			crossfadeTime = 0.0f;
			dangerTimer = DANGER_NOW;
		}
	}

	if (special != 0)
	{
		crossfading = false;
	}

	if (crossfading)
	{
		return;
	}

	dangerTimer += dt;
	if (dangerTimer >= DANGER_INTERVAL)
	{
		danger = HostileOnScanner();
		dangerTimer = 0.0f;
	}

	int category;
	if (triggered)
	{
		category = MUSIC_BATTLE;
	}
	else if (danger)
	{
		category = MUSIC_DANGER;
	}
	else
	{
		category = jumping ? MUSIC_NONE : MUSIC_SPACE;
	}
	if (special != 0)
	{
		category = MUSIC_SPECIAL;
	}

	if (category != musicCategory)
	{
		musicCategory = category;
		crossfading = true;
		crossfadeTime = 0.0f;
	}

	unsigned int id = 0;
	switch (musicCategory)
	{
	case MUSIC_SPACE:
		id = space;
		break;
	case MUSIC_DANGER:
		id = dangerMusic;
		break;
	case MUSIC_BATTLE:
		id = battleMusic;
		break;
	case MUSIC_SPECIAL:
		id = special;
		break;
	default:
		break;
	}

	if (currentMusic != id)
	{
		ID_String music;
		music.id = id;
		Sound_PlayMusic(music, musicLoop, musicFade);
		currentMusic = id;
	}
}

// ---- The nebulae and the lights ------------------------------------------------------

void StarSys_GetClearColor(const Vector& position, unsigned char color[3])
{
	float immersion;
	INebula* nebula = StarSys_FindZone(position, &immersion, nullptr);
	if (nebula != nullptr && immersion >= 1.0f)
	{
		Vector fog = nebula->get_fog_color();
		color[0] = static_cast<unsigned char>(fog.x * 255.0f);
		color[1] = static_cast<unsigned char>(fog.y * 255.0f);
		color[2] = static_cast<unsigned char>(fog.z * 255.0f);
	}
	else
	{
		color[0] = spaceColor.r;
		color[1] = spaceColor.g;
		color[2] = spaceColor.b;
	}
}

std::list<INebula*>& StarSys_GetNebulae()
{
	return nebulae;
}

INebula* StarSys_FindZone(const Vector& position, float* immersion, INebula* first)
{
	if (GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_NEBULA))
	{
		if (first != nullptr)
		{
			float value = first->get_immersion(position);
			if (value > 0.0f)
			{
				if (immersion != nullptr)
				{
					*immersion = value;
				}
				return first;
			}
		}

		for (INebula* nebula : nebulae)
		{
			float value = nebula->get_immersion(position);
			if (value > 0.0f)
			{
				if (immersion != nullptr)
				{
					*immersion = value;
				}
				return nebula;
			}
		}
	}

	if (immersion != nullptr)
	{
		*immersion = 0.0f;
	}
	return nullptr;
}

const RGB& StarSys_GetBackgroundColor()
{
	return spaceColor;
}

const RGB& StarSys_GetAmbient()
{
	int brightness = GetConfigOption(CONFIG_AMBIENT);
	ambient.r = static_cast<U8>((std::min)(255, systemAmbient[0] + brightness));
	ambient.g = static_cast<U8>((std::min)(255, systemAmbient[1] + brightness));
	ambient.b = static_cast<U8>((std::min)(255, systemAmbient[2] + brightness));
	return ambient;
}

void StarSys_LightObject(const Vector& position, float radius, ICamera* camera, INebula* zone, float immersion, bool all)
{
	glDisable(GL_FOG);

	if (!GetConfigOption(CONFIG_LIGHTING))
	{
		EngineLight::disable_all();
		RGB white = {255, 255, 255};
		EngineLight::set_ambient(white);
		return;
	}

	const RGB* light = &StarSys_GetAmbient();
	if (zone != nullptr)
	{
		const RGB* color = zone->get_ambient();
		if (color != nullptr)
		{
			zoneAmbient.r = static_cast<U8>((color->r - ambient.r) * immersion + ambient.r + 0.5);
			zoneAmbient.g = static_cast<U8>((color->g - ambient.g) * immersion + ambient.g + 0.5);
			zoneAmbient.b = static_cast<U8>((color->b - ambient.b) * immersion + ambient.b + 0.5);
			light = &zoneAmbient;
		}
		Vector fog = zone->get_color();
		glFog(&fog.x, zone->get_fog_start(), zone->get_fog_end(position));
	}

	EngineLight::set_ambient(*light);

	EngineLight* lights[MAX_OBJECT_LIGHTS];
	int count = GameLight_Find(lights, MAX_OBJECT_LIGHTS, position, radius, all);
	EngineLight::update_all(lights, count, camera, &position);
}
