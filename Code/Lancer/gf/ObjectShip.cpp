#include <stdio.h>
#include <string.h>

#include <Common/Archetype.h>
#include <Common/CollisionGroupDesc.h>
#include <Common/Common.h>
#include <Common/EquipDesc.h>
#include <Common/EquipDescList.h>
#include <Common/HardpointSummary.h>
#include <Common/RtcSlider.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <Alchemy/IAlchemy.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/EffectArch.h"
#include "cmn/FadeToBlack.h"
#include "cmn/MiscUtil.h"
#include "cmn/Sound.h"
#include "cmn/SoundArch.h"
#include "gf/RoomControl.h"
#include "gf/RoomShips.h"
#include "gf/ScriptSequence.h"
#include "gf/ShipObject.h"
#include "nn/Player.h"
#include "supt/LightsCamera.h"
#include "supt/Support.h"

/*
 * gf/ObjectShip.cpp
 *
 * The player's ship in the rooms of the bases: the model of the player's ship
 * placed by its "HpMount" hardpoint, its destroyed collision groups taken off
 * (their damage models on), its equipment and lights mounted, the flames of
 * its engine on the HpEngineNN hardpoints (the engine's flame_effect) and the
 * engine's sounds (character_loop_sound, rumble_sound) that the scripts'
 * player engine entities drive (gf/ScriptPsys, gf/ScriptSound), and the
 * scripts played on it: the landing's and the launch's.
 */

// The flame of an engine on a hardpoint of the model: the effect follows the
// hardpoint's frame; once it is told to stop (its lifetime over,
// stop_engines) it plays out and ends.
struct EngineEffect
{
	~EngineEffect()
	{
		effect.stop();
	}

	// The flame effect of the engine archetype on the hardpoint's part at the
	// frame, for the time (below 0: until it is stopped).
	void start(unsigned int engine, float time, INSTANCE_INDEX part, const Vector& position, const Matrix& orientation);

	// The effect moved to the hardpoint's frame and advanced; stopped at the
	// end of its lifetime, released once it has played out.
	void update(float dt);

	void set_sparam(float sparam)
	{
		if (effect.effect != nullptr)
		{
			effect.effect->set_sparam(sparam);
		}
	}

	// The emission stopped: the effect plays out.
	void finish()
	{
		if (effect.effect != nullptr)
		{
			effect.effect->remove_nodes(1);
		}
		finishing = true;
		lifetime = 0.0f;
	}

	AlchemyEffect effect;
	INSTANCE_INDEX instance = -1;		// the hardpoint's part
	Csys frame;							// the hardpoint's in its part
	bool finishing = false;
	float lifetime = 0.0f;				// seconds (below 0: until it is stopped)
};

// A sound of an engine on a hardpoint of the model.
struct EngineSound
{
	// A looping sound plays out.
	~EngineSound()
	{
		stop();
	}

	// The sound played (looped, 3D) at the hardpoint.
	void play(const ID_String& id)
	{
		SoundParams params;
		params.position = DALib::Engine->get_position(instance);
		params.loop = true;
		params.is_3d = true;
		Sound_Play(SoundArch_Find(id), &params, &sound, false);
	}

	// The loop ended (the sound plays out).
	void stop()
	{
		if (sound != nullptr)
		{
			sound->set_loop(false);
		}
	}

	void set_volume(float volume)
	{
		if (sound != nullptr)
		{
			sound->set_volume(volume);
		}
	}

	// The sound follows the hardpoint.
	void update()
	{
		if (instance != -1 && sound != nullptr)
		{
			sound->set_position(DALib::Engine->get_position(instance));
		}
	}

	INSTANCE_INDEX instance = -1;		// the hardpoint's part
	Sound::Source* sound = nullptr;		// Sound_Play's
};

namespace
{
	// The player's ship of the room (the last one loaded; cleared by its
	// destructor).
	ShipObject* player = nullptr;

	// The values of ShipObject::script_state.
	enum ScriptState
	{
		SCRIPT_NONE = 0,
		SCRIPT_LAUNCH = 1,
		SCRIPT_LANDING = 2,
	};

	// The sequence of a script played on the ship ended: after the launch's
	// the base is left.
	void ScriptDone(uintptr_t user1, uintptr_t user2, bool aborted)
	{
		ShipObject* ship = reinterpret_cast<ShipObject*>(user1);
		if (ship->script_state == SCRIPT_LAUNCH)
		{
			Support_EndInSpaceflight();
		}
		else if (ship->script_state == SCRIPT_LANDING)
		{
			ship->script_state = SCRIPT_NONE;
		}
	}

	// Whether the debug options let the ship be drawn.
	bool IsShipDrawn()
	{
		return GetConfigOption(CONFIG_OBJECTS) && GetConfigOption(CONFIG_SHIPS);
	}

	// The engine of an equipment list (nullptr: none).
	const EquipDesc* FindEngine(const EquipDescList* list)
	{
		for (const EquipDesc& item : list->equip)
		{
			const Archetype::Equipment* equipment = Archetype::GetEquipment(item.get_arch_id());
			if (equipment != nullptr && equipment->get_class_type() == Archetype::ENGINE)
			{
				return &item;
			}
		}
		return nullptr;
	}
}

ShipObject* ShipObject_GetPlayer()
{
	return player;
}

ShipDesc::ShipDesc()
{
	ship = nullptr;
	position = Vector(0.0f, 0.0f, 0.0f);
	orientation.set_identity();
	launch_script = nullptr;
	casts_shadow = false;
	floor_height = 0.0f;
	equipment = nullptr;
}

ShipDesc::~ShipDesc()
{
	malloc_strfree(&launch_script);
}

void EngineEffect::start(unsigned int engine, float time, INSTANCE_INDEX part, const Vector& position, const Matrix& orientation)
{
	effect.stop();
	instance = part;
	finishing = false;
	lifetime = 0.0f;
	frame.orient = orientation;
	frame.pos = position;

	const Archetype::Equipment* equipment = Archetype::GetEquipment(engine);
	if (equipment->get_class_type() == Archetype::ENGINE)
	{
		const ID_String& flame = static_cast<const Archetype::CliEQEngine*>(equipment->cliObj)->flameEffect;
		if (!flame.IsEmpty())
		{
			const EffectArch* arch = EffectArch_Find(flame.id);
			if (arch != nullptr)
			{
				if (effect.start(arch->vis_effect))
				{
					finishing = false;
					lifetime = time;
				}
			}
			else
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Cannot load engine flame effect ID=%u, name=%s\n", __FILE__, __LINE__,
					flame.id, flame.get_string());
			}
		}
	}
	update(0.0f);
}

void EngineEffect::update(float dt)
{
	IFxEffect* fx = effect.get_effect();
	if (fx == nullptr)
	{
		return;
	}

	const Transform transform = DALib::Engine->get_transform(instance) * frame.get_transform();
	fx->set_transform(0, &transform);
	fx->update_transforms(dt);
	fx->update(dt);
	if (!finishing)
	{
		if (lifetime >= 0.0f)
		{
			lifetime -= dt;
			if (lifetime <= 0.0f)
			{
				finish();
			}
		}
	}
	else if (fx->lacks_nodes(4))
	{
		effect.stop();
	}
}

ShipObject::ShipObject(RoomObject* room, const ShipDesc& desc)
	: SupportObject(room)
{
	ship = nullptr;
	launch_script = nullptr;
	casts_shadow = false;
	equipment_list = nullptr;
	instance = -1;
	equipment.init();
	engines = nullptr;
	engine_sounds = nullptr;
	rumble_sounds = nullptr;
	script_state = SCRIPT_NONE;
	init(desc);
}

ShipObject::~ShipObject()
{
	delete equipment_list;
	malloc_strfree(&launch_script);
	unload();
	if (instance != -1)
	{
		DALib::Engine->destroy_instance(instance);
	}
	player = nullptr;
}

void ShipObject::init(const ShipDesc& desc)
{
	ship = desc.ship;
	position = desc.position;
	orientation = desc.orientation;
	malloc_strcpy(&launch_script, desc.launch_script);
	casts_shadow = desc.casts_shadow;
	set_floor_height(desc.floor_height);
	equipment_list = new EquipDescList;
	*equipment_list = *desc.equipment;
	script_state = SCRIPT_NONE;
	load();
	set_render_type(0);
	set_light_group(3);
	set_sort_group(0);
	set_running_lights(false);
}

void ShipObject::unload()
{
	for (int i = 0; i < equipment.count; i++)
	{
		equipment.unmount(i);
	}
	delete[] engines;
	delete[] engine_sounds;
	delete[] rumble_sounds;
	engines = nullptr;
	engine_sounds = nullptr;
	rumble_sounds = nullptr;
	equipment.release();
}

void ShipObject::load()
{
	player = this;
	unload();
	if (instance != -1)
	{
		DALib::Engine->destroy_instance(instance);
		instance = -1;
	}

	Archetype::CliRoot* root = static_cast<Archetype::CliRoot*>(ship->cliObj);
	ARCHETYPE_INDEX arch = -1;
	instance = LoadModelInstance(ship->archName, DALib::Data, nullptr, 0, &root->materialLibs, &materials, &arch);
	if (instance != -1)
	{
		ShipObject_ApplyDamage(instance);
		Csys csys;
		csys.init(position, orientation);
		MountInstance(instance, csys);
		set_envmap(*static_cast<const char*>(root->envmapMaterial) != '\0');
		equipment.load(instance);
		if (RtcSlider::is_enabled("ship_loadouts"))
		{
			equipment.attach(equipment_list);
			equipment.attach_lights(equipment_list);
		}
		create_engines();
	}
	apply_lods(root, arch);
}

void ShipObject::update(double dt)
{
	if (!IsShipDrawn())
	{
		return;
	}

	for (int i = 0; i < equipment.count; i++)
	{
		engine_sounds[i].update();
		rumble_sounds[i].update();
		engines[i].update(static_cast<float>(dt));
	}
	DALib::Anim->update_instance(instance, static_cast<float>(dt));
	DALib::Engine->update_instance(instance, 0, static_cast<float>(dt));
	if (running_lights)
	{
		equipment.update_lights(static_cast<float>(dt));
	}
}

void ShipObject::draw(ICamera* camera)
{
	if (IsShipDrawn() && !GetConfigOption(CONFIG_LIKE_PETAL) && instance != -1 && camera != nullptr)
	{
		if (casts_shadow)
		{
			room->draw_shadow(instance, get_floor_height(), false);
		}
		room->draw_object(this);
	}
}

void ShipObject::draw_lights(ICamera* camera)
{
	if (IsShipDrawn() && running_lights)
	{
		equipment.draw_lights(camera);
	}
}

void ShipObject::draw_effects(ICamera* camera)
{
	if (IsShipDrawn() && GetConfigOption(CONFIG_EFFECTS) && GetConfigOption(CONFIG_PARTICLES))
	{
		for (int i = 0; i < equipment.count; i++)
		{
			engines[i].effect.draw(camera);
		}
	}
}

void ShipObject::create_engines()
{
	const int count = equipment.count;
	engines = new EngineEffect[count];
	engine_sounds = new EngineSound[count];
	rumble_sounds = new EngineSound[count];
	for (int i = 0; i < count; i++)
	{
		engine_sounds[i].instance = equipment.hardpoints->get_instance(i);
		rumble_sounds[i].instance = equipment.hardpoints->get_instance(i);
	}
}

void ShipObject::add_item(int result, unsigned int arch, unsigned short id, const CacheString& hardpoint, int count, float status)
{
	// Cargo is not mounted.
	if (hardpoint.value == EquipDesc::CARGO_BAY_HP_NAME.value)
	{
		return;
	}

	const int index = equipment.hardpoints->find_name(hardpoint);
	if (index == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: missing hardpoint (%s)", __FILE__, __LINE__, hardpoint.value);
		return;
	}
	if (result == 0)
	{
		equipment.mount(index, Archetype::GetEquipment(arch));
	}
}

void ShipObject::remove_item(int result, unsigned int arch, unsigned short id, const CacheString& hardpoint, int count)
{
	if (hardpoint.value == EquipDesc::CARGO_BAY_HP_NAME.value)
	{
		return;
	}

	const int index = equipment.hardpoints->find_name(hardpoint);
	if (index == -1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: missing hardpoint (%s)", __FILE__, __LINE__, hardpoint.value);
		return;
	}
	if (result == 0)
	{
		equipment.unmount(index);
	}
}

Csys ShipObject_GetHardpointCsys(const HardpointSummary* hardpoints, const char* name, INSTANCE_INDEX instance)
{
	Csys csys;
	const int index = hardpoints->find_name(name);
	if (index == -1)
	{
		csys.set_identity();
		return csys;
	}

	// The hardpoint's frame relative to the instance.
	const INSTANCE_INDEX part = hardpoints->get_instance(index);
	const HardpointInfo& info = hardpoints->get_info(index);
	const Transform local(info.orientation, info.point);
	const Transform& part_transform = DALib::Engine->get_transform(part);
	const Transform& transform = DALib::Engine->get_transform(instance);
	csys.set_transform(local.get_inverse() * (part_transform.get_inverse() * transform));
	return csys;
}

void ShipObject::play_landing_script(const char* script)
{
	// From black.
	FadeToBlack_SetAlpha(1.0f);
	FadeToBlack_Fade(0.0f, 1.0 / fadeTime);

	ScriptSequence* sequence = scriptSequences.create(room, false);
	sequence->add_script(script);
	sequence->set_binding_method(0);
	sequence->set_letterbox(true);
	sequence->set_place_entities(true);
	sequence->set_restore_camera(true);
	sequence->set_camera_priority(1);
	sequence->set_callback(ScriptDone, reinterpret_cast<uintptr_t>(this), 0);
	sequence->set_room_props(true);
	sequence->start();
	script_state = SCRIPT_LANDING;
}

void ShipObject::launch()
{
	if (launch_script == nullptr)
	{
		Support_EndInSpaceflight();
		return;
	}

	ScriptSequence* sequence = scriptSequences.create(room, false);
	sequence->add_script(launch_script);
	sequence->set_binding_method(0);
	sequence->set_letterbox(true);
	sequence->fade_out = true;
	sequence->set_place_entities(true);
	sequence->set_restore_camera(false);
	sequence->set_camera_priority(1);
	sequence->set_transition(true);
	sequence->set_callback(ScriptDone, reinterpret_cast<uintptr_t>(this), 0);
	sequence->start();

	// The base's state reports the launch at its next frame.
	script_state = SCRIPT_LAUNCH;
	Support_LaunchShip();
}

void ShipObject::start_engines()
{
	const EquipDesc* engine = FindEngine(Player_GetEquipment());
	if (engine == nullptr)
	{
		return;
	}

	HardpointSummary* hardpoints = equipment.hardpoints;
	for (int i = 1; i <= ship->numExhaustNozzles; i++)
	{
		char name[32];
		sprintf(name, "HpEngine%02d", i);
		const int index = hardpoints->find_name(name);
		if (index != -1)
		{
			const HardpointInfo& info = hardpoints->get_info(index);
			engines[index].start(engine->archID, -1.0f, hardpoints->get_instance(index), info.point, info.orientation);
		}
	}
}

void ShipObject::stop_engines()
{
	for (int i = 0; i < equipment.count; i++)
	{
		engines[i].finish();
	}
}

void ShipObject::set_engine_sparam(float sparam)
{
	for (int i = 0; i < equipment.count; i++)
	{
		engines[i].set_sparam(sparam);
	}
}

void ShipObject::start_engine_sounds()
{
	// The first engine's, as start_engines.
	const EquipDesc* item = FindEngine(Player_GetEquipment());
	if (item == nullptr)
	{
		return;
	}

	const Archetype::CliEQEngine* engine =
		static_cast<const Archetype::CliEQEngine*>(Archetype::GetEquipment(item->get_arch_id())->cliObj);
	for (int i = 1; i <= ship->numExhaustNozzles; i++)
	{
		char name[32];
		sprintf(name, "HpEngine%02d", i);
		const int index = equipment.hardpoints->find_name(name);
		if (index != -1)
		{
			engine_sounds[index].play(engine->characterLoopSound);
			rumble_sounds[index].play(engine->rumbleSound);
		}
	}
}

void ShipObject::stop_engine_sounds()
{
	for (int i = 0; i < equipment.count; i++)
	{
		engine_sounds[i].stop();
		rumble_sounds[i].stop();
	}
}

void ShipObject::set_engine_sound_volume(float volume)
{
	for (int i = 0; i < equipment.count; i++)
	{
		engine_sounds[i].set_volume(volume);
		rumble_sounds[i].set_volume(volume);
	}
}

void ShipObject::reload()
{
	load();
}

void ShipObject_ApplyDamage(INSTANCE_INDEX instance)
{
	const Archetype::Ship* ship = Archetype::GetShip(Player_GetShipArch());
	const CollisionGroupList* groups = Player_GetCollisionGroups();

	// The parts of the destroyed groups destroyed.
	int count = 0;
	INSTANCE_INDEX* instances = nullptr;
	CompoundInstanceList(instance, &count, &instances);
	for (const CollisionGroupDesc& desc : *groups)
	{
		if (desc.health != 0.0f)
		{
			continue;
		}
		for (int i = 0; i < count; i++)
		{
			const char* name = DALib::Engine->get_instance_part_name(instances[i]).name;
			if (name == nullptr)
			{
				name = "";
			}
			const Archetype::CollisionGroup* group = ship->get_group_by_id(desc.id);
			if (group != nullptr && _stricmp(name, group->obj) == 0)
			{
				DALib::Engine->destroy_instance(instances[i]);
				instances[i] = -1;
			}
		}
	}

	// Their damage models connected in their place.
	HardpointSummary hardpoints;
	hardpoints.analyze_instance(instance);
	for (const CollisionGroupDesc& desc : *groups)
	{
		if (desc.health != 0.0f)
		{
			continue;
		}
		const Archetype::CollisionGroup* group = ship->get_group_by_id(desc.id);
		if (group == nullptr)
		{
			continue;
		}
		for (const Archetype::DamageObjInfo& damage : group->parentDmgObjs)
		{
			const char* hardpoint = damage.dmgHp;
			const Archetype::Root* root = Archetype::GetSimple(damage.dmgObj.id);
			if (root == nullptr || root->cliObj == nullptr)
			{
				continue;
			}
			const Archetype::CliRoot* cli = static_cast<const Archetype::CliRoot*>(root->cliObj);
			const INSTANCE_INDEX child = LoadModelInstance(root->archName, DALib::Data, nullptr, 0, &cli->materialLibs, nullptr, nullptr);
			DALib::Hardpoint->connect(hardpoints.find_name_instance(hardpoint), PartName(hardpoint), child, PartName("DpConnect"));
		}
	}
	hardpoints.destroy();
	delete[] instances;
}

void ShipObject::set_equipment(const EquipDescList* list)
{
	delete equipment_list;
	equipment_list = new EquipDescList;
	*equipment_list = *list;
}

void ShipObject::set_ship(unsigned int id)
{
	ship = Archetype::GetShip(id);
}

HardpointSummary* ShipObject::get_hardpoints()
{
	return equipment.hardpoints;
}
