#include <windows.h>

#include <Common/Archetype.h>
#include <Common/CEqObj.h>
#include <Common/CObject.h>
#include <Common/CSolar.h>
#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/ObjectType.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DACOM/TSmartPointer.h>
#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <RendComp/ICamera.h>
#include <RendComp/SphereMesh/ISphereMesh.h>

#include "Config.h"
#include "Interface/Colors.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/Mouse.h"
#include "cmn/RGBA.h"
#include "cmn/ShapeDB.h"
#include "cmn/SoundArch.h"
#include "cmn/Wireframe.h"
#include "space/CreateEffect.h"
#include "space/HUD_Waypoint.h"
#include "space/JumpGateEffect.h"
#include "space/ObjDB.h"
#include "space/PlanetRing.h"
#include "space/Solar.h"
#include "space/Space.h"
#include "space/StarEffects.h"
#include "space/StarSys.h"
#include "space/TradeLane.h"

/*
 * space/Solar.cpp
 *
 * The client's solars. Solar_Create makes one from an [Object] section of
 * the system file (space/StarSys.cpp): the CSolar from the section, then the
 * solar's own keys. A solar with a star draws and sizes itself through the
 * star, a waypoint draws as a marker scaled with the player's distance, a
 * jump gate or hole keeps its JumpGateEffect while it is open, and a docking
 * solar plays its open and close sounds. Solar_SetLodScale hands the detail
 * level to the planets' sphere meshes.
 */

namespace
{
	// A waypoint's marker grows with the player's distance beyond this, up to
	// MAX_WAYPOINT_SCALE times.
	const float WAYPOINT_SCALE_DISTANCE = 2500.0f;
	const float MAX_WAYPOINT_SCALE = 99.0f;

	// The colour of a waypoint's outline.
	const RGBA WAYPOINT_OUTLINE(255, 128, 255, 255);

	// The renderer's result from which the waypoint's outline is drawn.
	const int OUTLINE_VISIBILITY = 3;

	// What a star's drawing returns as the visibility.
	const unsigned short STAR_VISIBILITY = 4;

	const unsigned int GATE_TYPES = OBJ_JUMP_GATE | OBJ_JUMP_HOLE;

	// The solar types that take no hits: the planets, moons, suns and black
	// holes.
	const unsigned int UNHIT_TYPES = OBJ_MOON | OBJ_PLANET | OBJ_SUN | OBJ_BLACKHOLE;
	const unsigned int PLANETARY_TYPES = OBJ_MOON | OBJ_PLANET | OBJ_SUN;

	// INotify::SYSTEM_GATE's states.
	enum GateState
	{
		GATE_OPENING = 0,
		GATE_OPEN = 1,
		GATE_CLOSING = 2,
		GATE_CLOSED = 3,
	};

	CSolar* GetCSolar(Solar* solar)
	{
		return CSolar::cast(solar);
	}

	// The open or close sound of the solar's client archetype, at the solar.
	void PlayDockSound(Solar* solar, bool open)
	{
		const Archetype::CliSolar* cli = static_cast<const Archetype::CliSolar*>(GetCSolar(solar)->solararch()->cliObj);
		EffectArch arch;
		arch.snd_effect = SoundArch_Find(open ? cli->openSound : cli->closeSound);
		Transform identity;
		basicEffectFactory.create(&arch, solar, solar->get_index(), &identity, nullptr);
	}
}

Solar::Solar() : EquippedObj(OBJDB_SOLAR), star(nullptr), ringActive(true), burnColor(1.0f, 1.0f, 1.0f),
	jumpGateEffect(nullptr)
{
}

Solar::~Solar()
{
	delete jumpGateEffect;

	if (cobj != nullptr)
	{
		CEqObj::cast(cobj)->disconnect(clientObjDB);
		CEqObj::cast(cobj)->disconnect(static_cast<INotify*>(this));
	}
}

bool Solar::find_cobject(const unsigned int& id)
{
	cobj = CObject::Find(id, CObject::CSOLAR_OBJECT);
	advise(true);
	GetCSolar(this)->connect(static_cast<INotify*>(this));
	return cobj != nullptr;
}

void Solar::make_cobject(Archetype::Root* arch)
{
	create_cobject(CObject::CSOLAR_OBJECT, arch);
	GetCSolar(this)->open(arch);
	GetCSolar(this)->connect(static_cast<INotify*>(this));
}

void Solar::on_created()
{
	EquippedObj::on_created();
	zone = StarSys_FindZone(get_position(), &zoneImmersion, nullptr);
}

void Solar::update(float dt)
{
	// In multiplayer the server runs the solar's behaviour.
	if (!SinglePlayer())
	{
		GetCSolar(this)->update(dt, CObject::UPDATE_DUMB);
	}
	EquippedObj::update(dt);
	if (jumpGateEffect != nullptr)
	{
		jumpGateEffect->update(dt);
	}
	if (star != nullptr)
	{
		star->update(dt);
	}
}

void Solar::notify(INotify::Event event, void* data)
{
	switch (event)
	{
	case INotify::DOCK_ANIMATION:
		if (GetCSolar(this)->eqobjarch()->dockingCamera)
		{
			PlayDockSound(this, *static_cast<bool*>(data));
		}
		break;

	case INotify::SYSTEM_GATE:
		switch (*static_cast<int*>(data))
		{
		case GATE_OPENING:
			PlayDockSound(this, true);
			if ((get_object_type() & GATE_TYPES) != 0 && jumpGateEffect == nullptr)
			{
				jumpGateEffect = new JumpGateEffect(this);
			}
			break;

		case GATE_CLOSING:
			PlayDockSound(this, false);
			if ((get_object_type() & GATE_TYPES) != 0 && jumpGateEffect != nullptr)
			{
				jumpGateEffect->close();
			}
			break;

		case GATE_CLOSED:
			if ((get_object_type() & GATE_TYPES) != 0)
			{
				delete jumpGateEffect;
				jumpGateEffect = nullptr;
			}
			break;
		}
		break;

	case INotify::SET_SHIELD_INTERNAL:
		// A trade lane ring's shield went on or off: the ring's state.
		if (GetCSolar(this)->is_lane_ring())
		{
			ringActive = Tradelane_SetRingState(this, *static_cast<unsigned char*>(data));
		}
		break;

	default:
		break;
	}

	EquippedObj::notify(event, data);
}

float Solar::get_radius(Vector& center)
{
	if (star != nullptr)
	{
		center = star->get_center();
		return star->get_radius();
	}

	// A planet's sphere: its instance's, in the world.
	if (GetCSolar(this)->is_planetary())
	{
		float radius = 0.0f;
		DALib::Engine->get_instance_bounding_sphere(get_index(), 0, &radius, &center);
		center = get_transform().rotate_translate(center);
		return radius;
	}

	return GameObject::get_radius(center);
}

ObjectLod Solar::draw(ICamera* camera, ObjectLod lod, const Transform* modifier, IMaterial* appearance)
{
	ObjectLod result(0, -1);
	CSolar* solar = GetCSolar(this);

	if (star != nullptr)
	{
		if (GetConfigOption(CONFIG_SUN))
		{
			star->draw(camera);
			return ObjectLod(STAR_VISIBILITY, -1);
		}
	}
	else if ((solar->type & PLANETARY_TYPES) != 0)
	{
		if (GetConfigOption(CONFIG_PLANETS))
		{
			result = EquippedObj::draw(camera, lod, modifier, appearance);
		}
	}
	else if ((solar->type & OBJ_BLACKHOLE) == 0)
	{
		if (!solar->is_waypoint())
		{
			result = EquippedObj::draw(camera, lod, modifier, appearance);
		}
		else if (Mouse_IsEnabled() && hudWaypoint != nullptr)
		{
			// The HUD's waypoint while it is targeted: a marker in the
			// waypoint colour, larger with the player's distance, faded with
			// the waypoint, with an outline.
			bool shown = hudWaypoint->is_targeted();
			float alpha = hudWaypoint->get_fade();
			if (shown)
			{
				RGBA color = waypointColor;
				float scale = 1.0f;
				GameObject* player = Space_GetPlayer();
				if (player != nullptr)
				{
					float distance = (get_position() - player->get_position()).magnitude();
					if (distance > WAYPOINT_SCALE_DISTANCE)
					{
						scale = distance * (1.0f / 2000.0f);
						if (scale > MAX_WAYPOINT_SCALE)
						{
							scale = MAX_WAYPOINT_SCALE;
						}
					}
				}

				color.a = static_cast<BYTE>(color.a * alpha);
				result = ObjectLod(static_cast<unsigned short>(Wireframe_DrawSolid(camera, get_index(), true, &color, false, scale,
					false, 0)), -1);
				if (result.visibility >= OUTLINE_VISIBILITY && solar->is_waypoint())
				{
					color = WAYPOINT_OUTLINE;
					color.a = static_cast<BYTE>(alpha * 255.0f);
					Wireframe_Draw(camera, get_index(), true, &color, false, scale, 0);
				}
			}
		}
	}

	return result;
}

void Solar::activate_object(bool activate, unsigned int param)
{
	CSolar* solar = CSolar::cast(cobj);
	if ((solar->type & OBJ_TRADELANE_RING) != 0)
	{
		Tradelane_ActivateRing(this, param, activate);
	}
	if (!SinglePlayer())
	{
		solar->activate(activate, param);
	}
}

void Solar::hit_by_object(const CollisionInfo& info, unsigned short sub_obj, GameObject* other, unsigned short other_sub_obj)
{
	if ((GetCSolar(this)->type & UNHIT_TYPES) == 0)
	{
		EquippedObj::hit_by_object(info, sub_obj, other, other_sub_obj);
	}
}

void Solar::hit_by_munition(const CollisionInfo& info, unsigned short sub_obj, GameObject* munition)
{
	if ((GetCSolar(this)->type & UNHIT_TYPES) == 0)
	{
		EquippedObj::hit_by_munition(info, sub_obj, munition);
	}
}

void Solar::explode(const Vector* position)
{
	EquippedObj::explode(position);
}

void Solar::load(INI_Reader& ini)
{
	EquippedObj::on_created();

	while (ini.read_value())
	{
		if (ini.is_value("ring"))
		{
			TString<32> ringZone(ini.get_value_string(0));
			TString<260> file(ini.get_value_string(1));
			PlanetRing_Create()->load(file, ringZone);
		}
		else if (ini.is_value("burn_color"))
		{
			Vector color(static_cast<float>(ini.value_num(0)), static_cast<float>(ini.value_num(1)),
				static_cast<float>(ini.value_num(2)));
			burnColor = color * (1.0f / 255.0f);
		}
		else if (ini.is_value("dock_script"))
		{
			dockScript = ini.get_value_string();
		}
		else if (ini.is_value("voice"))
		{
			GetCSolar(this)->voiceID = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("jump_effect"))
		{
			jumpEffect.id = CreateID(ini.get_value_string());
		}
		else if (ini.is_value("star"))
		{
			star = StarEffects_Create(this);
			char file[MAX_PATH];
			GetFileSysPath(file, "solar\\stararch.ini", DALib::Data);
			star->load(file, ini.get_value_string());
		}
	}

	zone = StarSys_FindZone(get_position(), &zoneImmersion, nullptr);
}

JumpGateEffect* Solar::get_jump_gate_effect()
{
	return jumpGateEffect;
}

void Solar_SetLodScale(float scale)
{
	float lod = scale + scale - 1.0f;
	if (lod > 1.0f)
	{
		lod = 1.0f;
	}
	else if (lod < 0.0f)
	{
		lod = 0.0f;
	}

	// The tessellation from 7 to 10 levels, the pixel error from 3 down to 1
	// (as shipped: a whole number of pixels).
	int level = static_cast<int>(3.0f * lod + 7.0f);
	int pixelError = static_cast<int>(3.5f - (lod + lod));

	for (GameObject* object = ObjDB_First(OBJDB_SOLAR); object != nullptr; object = object->next)
	{
		if ((CSolar::cast(object)->type & PLANETARY_TYPES) == 0)
		{
			continue;
		}

		COMPTR<ISphereMesh> mesh;
		if (DALib::Engine->query_instance_interface(CSimple::cast(object)->get_index(), IID_ISphereMesh,
			reinterpret_cast<IDAComponent**>(static_cast<ISphereMesh**>(mesh))) < GR_OK)
		{
			continue;
		}
		mesh->set_max_tessellation_level(level);
		mesh->set_pixel_error(static_cast<float>(pixelError));
	}
}

bool Solar_Create(INI_Reader& ini)
{
	INI_Reader::State state;
	ini.get_state(state);

	Archetype::Solar* arch = nullptr;
	CSolar::CreateParms parms;
	CSolar::ReadObj(ini, arch, parms);
	parms.objectDB = clientObjDB;
	if (arch == nullptr)
	{
		return false;
	}

	arch->load();
	Solar* solar = new Solar;
	solar->make_cobject(arch);
	CSolar::cast(solar)->init(parms);
	arch->cliObj->load(true);
	ShapeDB_LoadEquipment(parms.equipment, true);
	ShapeDB_HookUpInstanceMaterials(solar->get_index());

	// The section read again for the solar's own keys.
	ini.set_state(state);
	solar->load(ini);
	ObjDB_Add(solar, false);
	arch->Release();
	return true;
}
