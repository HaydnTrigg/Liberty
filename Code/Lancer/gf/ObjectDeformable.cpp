#include <Core/Immortal.h>
#include <Core/Utf16.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>

#include <iterator>
#include <vector>

#include <Common/CharPlaceInfo.h>
#include <Common/Common.h>
#include <Common/CostumeDescriptions.h>
#include <Common/DetailSwitchTable.h>
#include <Common/Rect.h>
#include <Common/Reputation.h>
#include <Common/RtcSlider.h>
#include <Common/ScriptBehavior.h>
#include <Common/SetpointProperties.h>
#include <Common/Universe.h>
#include <Common/accessory.h>
#include <Common/bodypart.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <Deformable2/IDeformable.h>
#include <EngBase/IAnim.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <RendComp/ICamera.h>
#include <Server/IServer.h>

#include "Config.h"
#include "cmn/CliArch.h"
#include "cmn/EngineCamera.h"
#include "cmn/MaterialLib.h"
#include "cmn/MiscUtil.h"
#include "cmn/Mouse.h"
#include "cmn/RenderMgr.h"
#include "cmn/Timing.h"
#include "gf/CharacterInfo.h"
#include "gf/CharacterObject.h"
#include "gf/LocationController.h"
#include "gf/NavBar.h"
#include "gf/RoomControl.h"
#include "gf/Script.h"
#include "gf/ScriptSequence.h"
#include "Interface/MouseRay.h"
#include "Interface/Win3D.h"
#include "network/ServerConnect.h"
#include "nn/Player.h"
#include "nn/ToolTip.h"
#include "supt/BaseCamera.h"

/*
 * gf/ObjectDeformable.cpp
 *
 * The characters of the rooms: a deformable of the costume's parts (body,
 * head, hands - their meshes and material libraries, the levels of detail by
 * their switch tables; the characters of the low detail setting share one),
 * the accessories' models on their hardpoints, the character's own script
 * played on it (a script sequence of the room), the hotspot the mouse talks to
 * the character through (its name as the tool tip, the cursor of what it
 * offers, a click opens the vendor's window or starts the bar's behavior), and
 * the character's lines of the generic voice messages (get_line).
 */

namespace
{
	// The deformable the characters of the low detail setting share (made on
	// its first use).
	DeformableModel& SharedModel()
	{
		// Made on first use and never destroyed: Main_Shutdown (atexit) may
		// still use it.
		static Immortal<DeformableModel> modelStorage;
		static DeformableModel& model = modelStorage;
		return model;
	}

	// get_line's result.
	char lineBuffer[256];

	// The behavior's callback: the vendor's window opened.
	void OpenVendor(uintptr_t user1, uintptr_t user2, bool aborted)
	{
		reinterpret_cast<CharacterObject*>(user1)->open_vendor();
	}

	// The cursors of the script behaviors' kinds (ScriptBehavior::offerType).
	const char* const behaviorCursors[] =
	{
		"talk_blowoff",
		"talk_bribe",
		"talk_rumor",
		"talk_mission",
		"talk_info",
		"talk_story",
	};
}

void DeformableModel::load(const bodypart* const* parts)
{
	// Under the "low_character_lod" slider the first level of detail is left
	// out.
	int dynamic_lods = 2;
	U32 flags = 0;
	if (RtcSlider::is_enabled("low_character_lod"))
	{
		flags = DPD_SKIP_FIRST_LOD;
		dynamic_lods = 3;
	}

	DeformPartDesc part_descs[CHARACTER_PARTS];
	for (DeformPartDesc& desc : part_descs)
	{
		desc.num_meshes = 0;
		desc.meshes = nullptr;
		desc.skeleton_parent = nullptr;
		desc.file_name = nullptr;
		desc.flags = 0;
		desc.num_dynamic_lods = static_cast<U32>(-1);
	}

	// The parts with a mesh, in order.
	DeformPartMeshDesc meshes[CHARACTER_PARTS][CHARACTER_PART_LODS];
	char files[CHARACTER_PARTS][1024];
	int count = 0;
	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		if (parts[i] == nullptr || parts[i]->mesh.length() == 0)
		{
			continue;
		}

		strcpy(files[count], GetFullFilename(parts[i]->get_mesh()));
		for (DeformPartMeshDesc& mesh : meshes[count])
		{
			mesh.mesh_parent = nullptr;
			mesh.mesh_name = nullptr;
		}
		DeformPartDesc& desc = part_descs[count];
		desc.num_meshes = CHARACTER_PART_LODS;
		desc.meshes = meshes[count];
		desc.skeleton_parent = nullptr;
		desc.file_name = files[count];
		desc.flags = flags;
		desc.num_dynamic_lods = i == 0 ? static_cast<U32>(-1) : dynamic_lods;
		count++;
	}

	DeformDesc desc;
	desc.parts = part_descs;
	desc.num_parts = count;
	RefreshLoadingProgress();

	// The parts' material libraries are loaded while the deformable is made.
	MaterialLibEntry* libs[CHARACTER_PARTS];
	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		if (parts[i] != nullptr && parts[i]->mesh.length() != 0)
		{
			libs[i] = MaterialLib_Load(parts[i]->get_mesh(), true, -1);
		}
	}
	RefreshLoadingProgress();

	DALib::Deform->create(deformable, desc);
	RefreshLoadingProgress();

	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		if (parts[i] != nullptr && parts[i]->mesh.length() != 0)
		{
			MaterialLib_Release(&libs[i]);
		}
	}
	RefreshLoadingProgress();

	// The distances the levels switch at: the lod fraction (percent) through
	// the part's switch table; the last level at the table's end.
	int index = 0;
	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		if (parts[i] == nullptr || parts[i]->mesh.length() == 0)
		{
			lods[i] = 0;
			tables[i] = nullptr;
			continue;
		}

		DetailSwitchTable* table = parts[i]->get_switch_table();
		lods[i] = desc.parts[index].num_meshes;
		for (int j = 0; j < lods[i]; j++)
		{
			distances[i][j] = table->get_switch_distance(desc.parts[index].meshes[j].lod_fraction * 100.0f);
			tables[i] = table;
		}
		if (lods[i] > 0)
		{
			distances[i][lods[i] - 1] = table->get_switch_distance(0.0f);
		}
		index++;
	}
}

void DeformableModel::release()
{
	if (deformable != nullptr)
	{
		DALib::Deform->destroy(deformable);
	}
	deformable = nullptr;
	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		lods[i] = 0;
		tables[i] = nullptr;
	}
}

void ObjectDeformable_ReleaseSharedModel()
{
	SharedModel().release();
}

CharacterDesc::CharacterDesc()
{
	place = nullptr;
	unplaced = false;
	index = -1;
	csys.set_identity();
}

CharacterObject::CharacterObject(RoomObject* room, const CharacterDesc& desc)
	: SupportObject(room)
{
	hotspot = nullptr;
	type = VENDOR_NONE;
	place = nullptr;
	for (int& index : mesh_index)
	{
		index = -1;
	}
	for (int i = 0; i < CHARACTER_ACCESSORIES; i++)
	{
		accessories[i] = -1;
		accessory_hardpoints[i].clear();
	}
	accessory_count = 0;
	hover = false;
	name = nullptr;
	hardpoints.clear();
	sequence = nullptr;
	script_name = nullptr;
	started = false;
	scripted_state = 0;
	motions = 0;
	aims = 0;
	dirty = false;
	has_last = false;
	init(desc);
}

CharacterObject::~CharacterObject()
{
	if (scripted_state == 1)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Character is being destroyed while still scripted, GAME IS ABOUT TO CRASH!!!\n");
	}
	if (sequence != nullptr)
	{
		sequence = nullptr;
		started = false;
		malloc_strfree(&script_name);
	}
	for (int i = 0; i < accessory_count; i++)
	{
		if (accessories[i] != -1)
		{
			DALib::Engine->destroy_instance(accessories[i]);
			accessories[i] = -1;
		}
		accessory_hardpoints[i].destroy();
	}
	accessory_count = 0;
	malloc_wstrfree(&name);
	hardpoints.destroy();
	if (!low_detail)
	{
		model.release();
	}
	delete hotspot;
	hotspot = nullptr;
}

void CharacterObject::stop_script()
{
	if (sequence != nullptr)
	{
		scriptSequences.destroy(sequence);
		sequence = nullptr;
		started = false;
		malloc_strfree(&script_name);
	}
}

void CharacterObject::set_script(const char* script, bool place_entities)
{
	if (script != nullptr && script_name != nullptr && _stricmp(script, script_name) == 0)
	{
		return;
	}

	stop_script();
	malloc_strcpy(&script_name, script);
	sequence = create_sequence(script, place_entities);
	if (scripted_state == 0 && sequence != nullptr)
	{
		sequence->start();
		started = true;
	}
}

void CharacterObject::init(const CharacterDesc& desc)
{
	RefreshLoadingProgress();
	properties = desc.properties;
	place = desc.place;
	place_index = desc.index;
	low_detail = properties.occupancy == 1;

	type = VENDOR_NONE;
	if (place != nullptr)
	{
		SetpointProperties setpoint;
		setpoint.extract_from_name(place->name);
		const char* role = setpoint.role.c_str();
		if (_stricmp(role, "bartender") == 0)
		{
			type = VENDOR_BARTENDER;
		}
		else if (_stricmp(role, "trader") == 0)
		{
			type = VENDOR_TRADER;
		}
		else if (_stricmp(role, "shipdealer") == 0)
		{
			type = VENDOR_SHIP_DEALER;
		}
		else if (_stricmp(role, "equipment") == 0)
		{
			type = VENDOR_EQUIPMENT_DEALER;
		}
	}

	// The costume's parts and accessories.
	const CostumeDescriptions* costumes = GetCostumeDescriptions();
	const bodypart* parts[CHARACTER_PARTS];
	parts[0] = costumes->find_bodypart(0, properties.costume.body);
	parts[1] = costumes->find_bodypart(1, properties.costume.head);
	parts[2] = costumes->find_bodypart(2, properties.costume.leftHand);
	parts[3] = costumes->find_bodypart(3, properties.costume.rightHand);
	const accessory* accessory_list[CHARACTER_ACCESSORIES];
	for (int i = 0; i < properties.costume.accessories; i++)
	{
		accessory_list[i] = costumes->find_accessory(properties.costume.accessory[i]);
	}

	if (!low_detail)
	{
		model.load(parts);
	}
	else
	{
		// As shipped: the shared deformable is made of the first low detail
		// character's costume.
		DeformableModel& shared = SharedModel();
		if (shared.deformable == nullptr)
		{
			shared.load(parts);
		}
		model = shared;
	}

	INSTANCE_INDEX root = -1;
	DALib::Deform->get_root(get_deformable(), root);
	if (root != -1)
	{
		DALib::Deform->set_position(get_deformable(), desc.csys.pos);
		set_floor_height(desc.csys.pos.y);
		DALib::Deform->set_orientation(get_deformable(), desc.csys.orient);
	}
	hardpoints.analyze_instance(root);
	RefreshLoadingProgress();

	// The accessories' models, each connected by its hardpoint to the
	// character's.
	for (int i = 0; i < properties.costume.accessories; i++)
	{
		const accessory* item = accessory_list[i];
		if (item == nullptr || item->mesh.length() == 0)
		{
			continue;
		}

		std::vector<Archetype::MaterialLibRef> libs;
		for (const std::string& material : item->get_materials())
		{
			libs.push_back(Archetype::MaterialLibRef(UniqueCacheString(material.c_str()), -1));
		}
		accessories[i] = LoadModelInstance(item->get_mesh(), DALib::Data, nullptr, 0, &libs, &materials, nullptr);
		accessory_hardpoints[i].analyze_instance(accessories[i]);
		if (accessories[i] != -1)
		{
			const char* character_hardpoint = item->get_character_hardpoint();
			const char* accessory_hardpoint = item->get_accessory_hardpoint();
			const int parent = hardpoints.find_name(character_hardpoint);
			const int child = accessory_hardpoints[i].find_name(accessory_hardpoint);
			if (parent != -1 && child != -1)
			{
				DALib::Hardpoint->connect(hardpoints.get_instance(parent), PartName(character_hardpoint),
					accessory_hardpoints[i].get_instance(child), PartName(accessory_hardpoint));
			}
		}
	}
	accessory_count = properties.costume.accessories;
	RefreshLoadingProgress();

	hotspot = new CharacterHotspot;
	hotspot->target = this;
	hotspot->set_owner(this, 0);
	update_hotspot();

	name = nullptr;
	if (properties.individualName != 0)
	{
		LoadResourceStringCopy(&name, properties.individualName);
	}
	else if (!properties.name.empty())
	{
		malloc_wstrcpy(&name, AsU16(properties.name.c_str()));
	}

	// The character's script, started at a random time.
	skip_update = true;
	set_script(properties.script.c_str(), desc.unplaced);
	if (sequence != nullptr)
	{
		sequence->advance(1.0f);
	}
	const float start = rand() * (1.0f / 32768.0f);
	if (sequence != nullptr && start > 0.0f)
	{
		sequence->advance(start);
	}
	set_render_type(0);
	set_light_group(0);
	set_sort_group(0);
}

INSTANCE_INDEX CharacterObject::get_instance()
{
	INSTANCE_INDEX root = -1;
	DALib::Deform->get_root(get_deformable(), root);
	return root;
}

void CharacterObject::set_floor_height(float height)
{
	DALib::Deform->set_floor_height(get_deformable(), height);
	floor_height = height;
	dirty = true;
}

void CharacterObject::update(double dt)
{
	if (!GetConfigOption(CONFIG_OBJECTS) || !GetConfigOption(CONFIG_CHARACTERS))
	{
		return;
	}

	// The scripts let go of it: its own script again.
	if (scripted_state == 2)
	{
		scripted_state = 0;
		resume_script();
		skip_update = true;
	}

	// Dirty once it moved (or before its place was ever kept).
	const Vector position = DALib::Engine->get_position(get_instance());
	const Matrix orientation = DALib::Engine->get_orientation(get_instance());
	if (!has_last || memcmp(&position, &last_position, sizeof(Vector)) != 0 || memcmp(&orientation, &last_orientation, sizeof(Matrix)) != 0)
	{
		dirty = true;
	}
	last_position = position;
	last_orientation = orientation;
	has_last = true;

	if (motions != 0 || aims != 0 || dirty)
	{
		DALib::Anim->update_instance(get_instance(), static_cast<float>(dt));
		DALib::Engine->update_instance(get_instance(), 0, static_cast<float>(dt));
	}

	if (Win3D_GetMouseOver() != nullptr)
	{
		Mouse_SetCursor("arrow", false);
		hover = false;
	}

	// The name as the tool tip, above the hotspot.
	if (hover && name != nullptr)
	{
		ToolTipInfo tip;
		tip.id = static_cast<int>(reinterpret_cast<INT_PTR>(this));
		tip.text = reinterpret_cast<const wchar_t*>(name);
		const Rect rect = hotspot->get_rect();
		Vector pos = ScreenToWorld(interfaceCamera, static_cast<float>(rect.x), static_cast<float>(rect.y - 30));
		pos.normalize();
		tip.pos = pos;
		tip.offset = Vector(0.0f, 0.0f, 0.0f);
		tip.hasPos = true;
		ToolTip_Request(tip);
	}
}

void CharacterObject::update_lods(ICamera* camera)
{
	float distance = 1.0f;
	const INSTANCE_INDEX root = get_instance();
	if (root != -1)
	{
		distance = (DALib::Engine->get_position(root) - camera->get_position()).magnitude();
	}
	const float fov = camera->get_fovx();
	const float width = static_cast<float>(screenWidth);

	int count = 0;
	for (int i = 0; i < CHARACTER_PARTS; i++)
	{
		if (model.lods[i] <= 0)
		{
			continue;
		}

		// The first level whose distance is not exceeded.
		const float d = model.tables[i]->adjust_distance(distance, fov, width);
		int lod = -1;
		for (int j = 0; j < model.lods[i]; j++)
		{
			if (model.distances[i][j] >= d)
			{
				lod = j;
				break;
			}
		}

		// Under the "low_character_lod" slider, past the table's full detail
		// distance, one less detailed (the body's last stays, the others go).
		if (lod != -1 && RtcSlider::is_enabled("low_character_lod") && model.tables[i]->get_switch_distance(100.0f) < d)
		{
			if (lod + 1 < model.lods[i])
			{
				lod++;
			}
			else if (i == 0)
			{
				lod = model.lods[0] - 1;
			}
			else
			{
				lod = -1;
			}
		}
		mesh_index[count++] = lod;
	}
	for (; count < CHARACTER_PARTS; count++)
	{
		mesh_index[count] = -1;
	}
}

void CharacterObject::draw(ICamera* camera)
{
	if (!GetConfigOption(CONFIG_OBJECTS) || !GetConfigOption(CONFIG_CHARACTERS) || GetConfigOption(CONFIG_LIKE_PETAL))
	{
		return;
	}

	ICamera* room_camera = room->get_camera();
	hotspot->update_rect(room_camera);
	float radius;
	Vector center;
	DALib::Deform->get_bounding_sphere(get_deformable(), &radius, &center);
	if (!IsVisible(room_camera, center, radius) || camera == nullptr)
	{
		return;
	}

	const INSTANCE_INDEX root = get_instance();
	if (root != -1)
	{
		update_lods(camera);
		DALib::Deform->update(get_deformable(), static_cast<float>(Timing_GetDelta()), mesh_index);
		room->draw_shadow(root, get_floor_height(), true);
		room->light_object(this);
		vis_state vis;
		DALib::Deform->render(get_deformable(), camera, mesh_index, nullptr, vis, 0);
	}
}

void CharacterObject::resume_script()
{
	if (sequence != nullptr)
	{
		if (started)
		{
			sequence->restart();
		}
		else
		{
			sequence->start();
			started = true;
		}
	}
	else
	{
		set_script(properties.script.c_str(), false);
	}
}

ScriptSequence* CharacterObject::create_sequence(const char* script, bool place_entities)
{
	if (script == nullptr || *script == '\0')
	{
		return nullptr;
	}

	ScriptSequence* created = scriptSequences.create(room, false);
	if (created == nullptr)
	{
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "Cannot allocate thorn script\n");
		return nullptr;
	}

	// The script's frame on the placement's.
	IScriptEngine* engine = ThornScriptLoad(script);
	const Csys script_csys = ThornScriptGetCsys(engine, nullptr);
	Csys frame;
	frame.set_identity();
	const char* place_name = nullptr;
	if (place != nullptr)
	{
		place_name = place->name;
		frame = CharacterInfo_RelativeCsys(script_csys, place->csys);
	}
	created->add_script(script, 0, frame, engine);
	created->bindings.add(this, nullptr);
	created->set_binding_method(1);
	created->set_keep_script(true);
	created->set_looping(true);
	created->set_letterbox(false);
	created->set_place_entities(place_entities);
	created->set_restore_camera(false);
	created->set_freeze_time(false);
	created->set_camera_priority(0);
	created->set_callback(nullptr, 0, 0);
	if (place_name != nullptr)
	{
		created->set_name(place_name);
	}
	return created;
}

void CharacterObject::begin_scripted(bool keep_script)
{
	if (!keep_script)
	{
		stop_script();
		scripted_state = 1;
	}
	skip_update = true;
}

void CharacterObject::end_scripted(bool keep_script)
{
	skip_update = false;
	if (keep_script)
	{
		// As shipped: the sequence is forgotten, not destroyed.
		sequence = nullptr;
		started = false;
		malloc_strfree(&script_name);
	}
	else
	{
		scripted_state = 2;
	}
}

void CharacterObject::play_script(const char* script, bool place_entities)
{
	set_script(script, place_entities);
}

INSTANCE_INDEX CharacterObject::find_part(const char* name)
{
	// A cached part, or the first free cache slot.
	int slot = -1;
	for (int i = 0; i < 5; i++)
	{
		if (parts[i].used && parts[i].name != nullptr && _stricmp(parts[i].name, name) == 0 && parts[i].instance != -1)
		{
			return parts[i].instance;
		}
		if (slot < 0 && !parts[i].used)
		{
			slot = i;
		}
	}
	if (slot < 0)
	{
		slot = 0;
	}

	const INSTANCE_INDEX instance = CompoundInstanceFindFirstName(get_instance(), name);
	if (instance != -1)
	{
		CharacterPart& part = parts[slot];
		part.instance = instance;
		free(part.name);
		part.name = _strdup(name);
		part.used = true;
	}
	return instance;
}

void CharacterObject::add_motion(SCRIPT_INST motion)
{
	if (motion != -1)
	{
		motions++;
	}
}

void CharacterObject::remove_motion(SCRIPT_INST motion)
{
	if (motion != -1)
	{
		motions--;
	}
}

void CharacterObject::add_aim(HANDLE aim)
{
	if (aim != reinterpret_cast<HANDLE>(-1))
	{
		aims++;
	}
}

void CharacterObject::remove_aim(HANDLE aim)
{
	if (aim != reinterpret_cast<HANDLE>(-1))
	{
		aims--;
	}
}

const char* CharacterObject::get_line(const char* line)
{
	// The voice profile's prefix by the costume's gender.
	const int gender = GetCostumeDescriptions()->get_costume_gender(properties.costume);
	if (gender == 1)
	{
		strcpy(lineBuffer, "gcs_ml_");
	}
	else if (gender == 2)
	{
		strcpy(lineBuffer, "gcs_fm_");
	}
	else
	{
		lineBuffer[0] = '\0';
		(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: %s", __FILE__, __LINE__,
			"Invalid gender for character, cannot find GCS voice profile message name\n");
	}

	if (_stricmp(line, CharacterLine5) == 0)
	{
		// The base's name: its nickname without "_base".
		strcat(lineBuffer, "W02aF_");
		strcat(lineBuffer, Universe::get_base(room->base)->get_nickname());
		const size_t length = strlen(lineBuffer);
		const size_t suffix = strlen("_base");
		if (length > suffix && _stricmp(&lineBuffer[length - suffix], "_base") == 0)
		{
			lineBuffer[length - suffix] = '\0';
		}
		return lineBuffer;
	}

	if (_stricmp(line, CharacterLine6) == 0)
	{
		const char* run_by = Universe::get_base(room->base)->get_base_run_by();
		strcat(lineBuffer, run_by);
		if (*run_by == '\0')
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR),
				"%s(%d) : *** ERROR: No BGCS_base_run_by specified for base %s, cannot resolve voice profile message %s\n", __FILE__,
				__LINE__, Universe::get_base(room->base)->get_nickname(), line);
		}
		return lineBuffer;
	}

	// The character's faction.
	const char* prefix = nullptr;
	if (_stricmp(line, CharacterLine1) == 0 || _stricmp(line, CharacterLine2) == 0)
	{
		prefix = "D06aG_";
	}
	else if (_stricmp(line, CharacterLine3) == 0 || _stricmp(line, CharacterLine4) == 0)
	{
		prefix = "A03aG_";
	}
	if (prefix != nullptr)
	{
		strcat(lineBuffer, prefix);
		const unsigned int faction = properties.affiliation;
		TString<16> nickname;
		Reputation::get_nickname(nickname, faction);
		strcat(lineBuffer, nickname.data);
		return lineBuffer;
	}

	(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: Unknown GCS generic voice profile message %s\n", __FILE__, __LINE__, line);
	return lineBuffer;
}

void CharacterObject::update_hotspot()
{
	// A character without a behavior that sells nothing cannot be clicked.
	hotspot->enabled = properties.behavior != -1 || type != VENDOR_NONE;
}

void CharacterObject::on_hotspot_enter(int id, const POINT* point)
{
	if (Win3D_HasCapture())
	{
		return;
	}

	// The cursor of what it offers: its behavior's, else the vendor's.
	hover = true;
	const char* cursor = "talk_blowoff";
	if (type == VENDOR_TRADER)
	{
		cursor = "talk_commodity_dealer";
	}
	else if (type == VENDOR_SHIP_DEALER)
	{
		cursor = "talk_ship_dealer";
	}
	else if (type == VENDOR_EQUIPMENT_DEALER)
	{
		cursor = "talk_equip_dealer";
	}

	if (properties.behavior != -1)
	{
		const ScriptBehavior* behavior = locationController.get_script_behaviors(room->room)->find(properties.behavior);
		if (behavior != nullptr)
		{
			if (!behavior->skippable)
			{
				cursor = "talk_story";
			}
			else if (behavior->offerType >= 0 && behavior->offerType < static_cast<int>(std::size(behaviorCursors)))
			{
				cursor = behaviorCursors[behavior->offerType];
			}
		}
	}
	Mouse_SetCursor(cursor, false);
}

void CharacterObject::on_hotspot_leave(int id, const POINT* point)
{
	if (!Win3D_HasCapture())
	{
		Mouse_SetCursor("arrow", false);
		hover = false;
		ToolTip_Hide();
	}
}

void CharacterObject::open_vendor()
{
	// The NavBar's entries of the dealers (the bartender has none).
	switch (type)
	{
	case VENDOR_TRADER:
		NavBar_SelectEntry(5);
		break;
	case VENDOR_SHIP_DEALER:
		NavBar_SelectEntry(7);
		break;
	case VENDOR_EQUIPMENT_DEALER:
		NavBar_SelectEntry(8);
		break;
	}
}

void CharacterObject::on_hotspot_click(int id, const POINT* point)
{
	if (Win3D_HasCapture())
	{
		return;
	}

	on_hotspot_leave(id, point);

	// The character's faction is seen (flags 0x41 with the server told).
	const unsigned int faction = properties.affiliation;
	if (faction != static_cast<unsigned int>(-1))
	{
		unsigned char state = 0;
		Player_GetVisitedState(faction, state);
		if (!(state & 1))
		{
			state |= 0x41;
			Player_SetVisitedState(faction, state, true);
		}
	}

	if (NavBar_OpenDealer(this, type) || scripted_state != 0)
	{
		return;
	}

	if (properties.behavior != -1)
	{
		CharacterInfo_StartBehavior(this, room, place, properties.behavior, OpenVendor, reinterpret_cast<uintptr_t>(this));
		g_pServer->GFObjSelect(properties.get_key(), clientID);
	}
	else
	{
		open_vendor();
	}
}
