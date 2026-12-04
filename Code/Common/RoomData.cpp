#include <math.h>
#include <string.h>

#include <DALib/DALib.h>
#include <EngBase/IEngine.h>
#include <EngBase/IHardpoint.h>
#include <THORN/ThornInterface.h>

#include "Common.h"
#include "CommonInternal.h"
#include "Csys.h"
#include "HardpointSummary.h"
#include "INI_Reader.h"
#include "PetalInterfaceDatabase.h"
#include "RoomData.h"
#include "RtcSlider.h"
#include "option_spec.h"

/*
 * RoomData.cpp
 *
 * The rooms of the bases. A room's ini file names its set script (a thorn
 * script whose compounds become props, its cameras cameras, its lights
 * lights, its markers setpoints) and places characters, ships, hotspots and
 * flashing lights at the setpoints; fixup binds the room to its engine
 * instance (the camera and the flashing lights' hardpoints).
 *
 * The strings of the rooms and their parts, but for the cameras' names, are
 * on the C heap (malloc_strcpy).
 */

namespace
{
	// The hotspot behaviours.
	option_spec HotspotBehaviors[] =
	{
		{ "ExitDoor", 1 },
		{ "NewsVendor", 2 },
		{ "MissionVendor", 3 },
		{ "Launch", 4 },
		{ "StartDealer", 5 },
		{ "StartShipDealer", 7 },
		{ "FrontDesk", 6 },
		{ "StartEquipDealer", 8 },
		{ "MoveRight", 9 },
		{ "MoveLeft", 10 },
		{ "VirtualRoom", 11 },
		{ "Repair", 12 },
	};

	// The ambient script kinds (AmbientScriptInfo::type).
	const unsigned int AMBIENT_SCRIPT_AMBIENT = 1;
	const unsigned int AMBIENT_SCRIPT_TRAFFIC = 2;
	const unsigned int AMBIENT_SCRIPT_ONCE = 3;

	// How a flashing light set places its lights (FlashLightSetInfo::kind).
	const int FLASHLIGHT_SET = 1;			// at its points
	const int FLASHLIGHT_LINE = 2;			// on the line between its first two points

	// The defaults of a room's camera.
	const float CAMERA_FOV = 35.0f;
	const float CAMERA_NEAR = 0.25f;
	const float CAMERA_FAR = 1000000.0f;
}

//-----------------------------------------------------------------------------
// The parts of a room
//-----------------------------------------------------------------------------

RoomCameraInfo::RoomCameraInfo()
{
	clear();
}

void RoomCameraInfo::clear()
{
	name.clear();
	csys.set_identity();
	fov = CAMERA_FOV;
	znear = CAMERA_NEAR;
	zfar = CAMERA_FAR;
}

RoomLightInfo::RoomLightInfo()
{
	clear();
}

RoomLightInfo::~RoomLightInfo()
{
}

void RoomLightInfo::clear()
{
	csys.set_identity();
	dir = Vector(0.0f, 0.0f, -1.0f);
	lightGroup = 0;
}

void RoomLightInfo::destroy()
{
}

RoomPropInfo::RoomPropInfo()
{
	clear();
}

RoomPropInfo::~RoomPropInfo()
{
	destroy();
}

void RoomPropInfo::clear()
{
	templateName = nullptr;
	name = nullptr;
	category = -1;
	csys.set_identity();
	thornFlag2 = true;
	thornFlag4 = true;
	fog = true;
	hardpoint = false;
	lightGroup = 0;
	sortGroup = 0;
	renderType = 0;
	loadout = nullptr;
	priority = 0;
	runningLights = false;
}

void RoomPropInfo::destroy()
{
	malloc_strfree(&templateName);
	malloc_strfree(&name);
	malloc_strfree(&loadout);
}

SetpointInfo::SetpointInfo()
{
	clear();
}

SetpointInfo::~SetpointInfo()
{
	destroy();
}

void SetpointInfo::clear()
{
	name = nullptr;
	csys.set_identity();
	properties.clear();
}

void SetpointInfo::destroy()
{
	malloc_strfree(&name);
	clear();
}

CharPlaceInfo::CharPlaceInfo()
{
	clear();
}

CharPlaceInfo::~CharPlaceInfo()
{
	destroy();
}

void CharPlaceInfo::clear()
{
	name = nullptr;
	startScript = nullptr;
	csys.set_identity();
	occupancy = static_cast<unsigned long>(-1);
	posture = -1;
	type = 0;
}

void CharPlaceInfo::destroy()
{
	malloc_strfree(&name);
	malloc_strfree(&startScript);
	clear();
}

bool CharPlaceInfo::is_named(const char* placement_name) const
{
	return name != nullptr && _stricmp(name, placement_name) == 0;
}

ShipPlaceInfo::ShipPlaceInfo()
{
	clear();
}

ShipPlaceInfo::~ShipPlaceInfo()
{
	destroy();
}

void ShipPlaceInfo::clear()
{
	name = nullptr;
	player = false;
	forSale = false;
	landingScript = nullptr;
	launchingScript = nullptr;
	csys.set_identity();
}

void ShipPlaceInfo::destroy()
{
	malloc_strfree(&name);
	malloc_strfree(&landingScript);
	malloc_strfree(&launchingScript);
	clear();
}

RoomButtonInfo::RoomButtonInfo()
{
	clear();
}

RoomButtonInfo::~RoomButtonInfo()
{
	destroy();
}

void RoomButtonInfo::clear()
{
	name = nullptr;
	behavior = -1;
	roomSwitch = nullptr;
	virtualRoom = nullptr;
	setVirtualRoom = nullptr;
	stateSend = 0;
	stateRead = 0;
	for (char*& transition : stateTransitions)
	{
		transition = nullptr;
	}
}

void RoomButtonInfo::destroy()
{
	malloc_strfree(&name);
	malloc_strfree(&roomSwitch);
	malloc_strfree(&virtualRoom);
	malloc_strfree(&setVirtualRoom);
	for (char*& transition : stateTransitions)
	{
		malloc_strfree(&transition);
	}
	clear();
}

FlashLightSetInfo::FlashLightSetInfo()
{
	clear();
}

FlashLightSetInfo::~FlashLightSetInfo()
{
	destroy();
}

void FlashLightSetInfo::clear()
{
	color = Vector(1.0f, 1.0f, 1.0f);
	scale = 2.0f;
	gap = 0.1f;
	blink = 0.2f;
	endPause = 1.0f;
	kind = 0;
	for (int i = 0; i < 64; i++)
	{
		hardpoints[i] = nullptr;
		setpoints[i] = nullptr;
		points[i].set_identity();
	}
	pointCount = 0;
	lineLights = 0;
	lightCount = 0;
	for (Csys& light : lightCsys)
	{
		light.set_identity();
	}
}

void FlashLightSetInfo::destroy()
{
	for (int i = 0; i < 64; i++)
	{
		malloc_strfree(&hardpoints[i]);
		malloc_strfree(&setpoints[i]);
	}
	clear();
}

// (The readers keep the points and a line's lights to 64.)
void FlashLightSetInfo::add_light_csys(const Csys& csys)
{
	lightCsys[lightCount] = csys;
	lightCount++;
}

// Places the set's lights: finds each point (a hardpoint of the room's
// object, through the engine's transform of the hardpoint's instance, or a
// setpoint of the room), then puts a light at each point or interpolates the
// line's lights between the first two points.
void FlashLightSetInfo::fixup(INSTANCE_INDEX, const HardpointSummary* summary, const RoomData* room)
{
	unfixup();
	for (int i = 0; i < pointCount; i++)
	{
		if (hardpoints[i] != nullptr)
		{
			const HardpointInfo* info = summary->get_info_by_name(hardpoints[i]);
			if (info != nullptr)
			{
				const INSTANCE_INDEX instance = summary->find_name_instance(hardpoints[i]);
				points[i].set_transform(DALib::Engine->get_transform(instance) * Transform(info->orientation, info->point));
			}
			else
			{
				COMMON_ERROR("Cannot find hardpoint %s in the ONE room object\n", hardpoints[i]);
			}
		}
		if (setpoints[i] != nullptr)
		{
			const SetpointInfo* setpoint = room->find_setpoint(setpoints[i], "");
			if (setpoint != nullptr)
			{
				points[i] = setpoint->csys;
			}
			else
			{
				COMMON_ERROR("Cannot find setpoint %s\n", setpoints[i]);
			}
		}
	}

	if (kind == FLASHLIGHT_SET)
	{
		for (int i = 0; i < pointCount; i++)
		{
			add_light_csys(points[i]);
		}
	}
	else if (kind == FLASHLIGHT_LINE)
	{
		for (int i = 0; i < lineLights; i++)
		{
			const float t = static_cast<float>(i) / static_cast<float>(lineLights - 1);
			add_light_csys(Csys_interpolate(points[0], points[1], t));
		}
	}
}

void FlashLightSetInfo::unfixup()
{
	lightCount = 0;
}

AmbientScriptInfo::AmbientScriptInfo()
{
	clear();
}

AmbientScriptInfo::~AmbientScriptInfo()
{
	destroy();
}

void AmbientScriptInfo::clear()
{
	type = 0;
	name = nullptr;
	priority = 0;
}

void AmbientScriptInfo::destroy()
{
	malloc_strfree(&name);
}

//-----------------------------------------------------------------------------
// RoomData
//-----------------------------------------------------------------------------

RoomData::RoomData()
{
	clear();
}

RoomData::~RoomData()
{
	destroy();
}

// Forgets everything (without freeing it).
void RoomData::clear()
{
	baseID = 0;
	roomID = 0;
	nickname = nullptr;
	iniFile = nullptr;
	for (int i = 0; i < 32; i++)
	{
		scripts[i] = nullptr;
		scriptLoops[i] = false;
	}
	numScripts = 0;
	goodscartScript = nullptr;
	goodscartID = 0;
	hasCutoffShadowZ = false;
	cutoffShadowZ = 0.0f;
	extraShadowHeightOffset = 0.0f;
	music.clear();
	musicLooped = true;
	ambientSound.clear();
	ambientColor = Vector(1.0f, 1.0f, 1.0f);
	shadowSourcePosition = Vector(0.0f, 0.0f, 0.0f);
	shadowSourceDirection = Vector(0.0f, 1.0f, 0.0f);
	shadowSourceColor = Vector(0.0f, 0.0f, 0.0f);
	glareSourcePosition = Vector(0.0f, 0.0f, 0.0f);
	glareSourceDirection = Vector(0.0f, 1.0f, 0.0f);
	ambientSoundLooped = true;
	hasShadowSource = false;
	shadowSourceDirectional = true;
	hasGlareSource = false;
	glareSourceDirectional = true;
	glareSourceColor = Vector(0.0f, 0.0f, 0.0f);
	cameraName = nullptr;
	camera.clear();
	cameras.clear();
	lights.clear();
	props.clear();
	setpoints.clear();
	placements.clear();
	shipPlacements.clear();
	hotspots.clear();
	flashlightSets.clear();
	ambientScripts.clear();
}

void RoomData::destroy()
{
	malloc_strfree(&nickname);
	malloc_strfree(&iniFile);
	for (int i = 0; i < numScripts; i++)
	{
		malloc_strfree(&scripts[i]);
	}
	malloc_strfree(&goodscartScript);
	music.clear();
	ambientSound.clear();
	malloc_strfree(&cameraName);
	camera.clear();
	cameras.destroy();
	lights.destroy();
	props.destroy();
	setpoints.destroy();
	placements.destroy();
	shipPlacements.destroy();
	hotspots.destroy();
	flashlightSets.destroy();
	ambientScripts.destroy();
	clear();
}

// Names the room (BaseData::read_Room_block); load reads it later.
void RoomData::init(unsigned int base, unsigned int room, const char* name, const char* file)
{
	baseID = base;
	roomID = room;
	malloc_strcpy(&nickname, name);
	malloc_strcpy(&iniFile, file);
	loaded = false;
}

void RoomData::load()
{
	if (!loaded)
	{
		read_from_ini(iniFile);
	}
	loaded = true;
}

// Does nothing: a loaded room stays loaded.
void RoomData::unload()
{
}

// Binds the room to its engine instance (-1: none): the camera, and the
// flashing lights at the instance's hardpoints.
void RoomData::fixup(INSTANCE_INDEX instance)
{
	setup_Camera();

	HardpointSummary summary;
	if (instance != -1)
	{
		summary.analyze_instance(instance);
	}
	fixup_FlashLight_list(instance, &summary);
	summary.destroy();
}

void RoomData::unfixup()
{
	unsetup_Camera();
	unfixup_FlashLight_list();
}

// The set script: its compounds become props, its cameras cameras (and
// setpoints of the same name), its lights lights (LtShadowSource and
// LtGlareSource are the room's shadow and glare sources), its markers
// setpoints and its scene the room's ambient colour. Then every setpoint
// whose name marks a character placement becomes one.
void RoomData::read_set_script(const char* script)
{
	IScriptEngine* engine = ThornScriptLoad(script);
	if (engine == nullptr)
	{
		return;
	}

	const int count = engine->get_entity_count();
	for (int i = 0; i < count; i++)
	{
		const ThornEntity* entity = engine->get_entity_data(i);
		Csys csys;
		csys.init(entity->m_position, entity->m_orientation);
		const char* name = entity->m_label;

		switch (entity->m_entityType)
		{
		case K_ENTITY_COMPOUND:
			{
				const bool fog = ThornGetUserString(engine, i, "nofog") == nullptr;
				const bool hardpoint = ThornGetUserString(engine, i, "hardpoint") != nullptr;
				const char* categoryName = ThornGetUserString(engine, i, "category");
				if (categoryName == nullptr)
				{
					COMMON_ERROR("Entity %s in hardpoint script %s does not have a category.\nIt might be incorrectly marked as a reference.",
						name, script);
					break;
				}

				const int category = PetalInterfaceDatabase::get_category(categoryName);
				const char* loadout = ThornGetUserString(engine, i, "loadout");
				if (loadout == nullptr)
				{
					loadout = "";
				}
				unsigned long priority = 0;
				const char* priorityName = ThornGetUserString(engine, i, "priority");
				if (priorityName != nullptr)
				{
					RtcSlider::validate_setting(priorityName, script);
					priority = CreateID(priorityName);
				}
				const bool runningLights = ThornGetUserString(engine, i, "running_lights") != nullptr;
				add_set_script_Prop(entity->m_templateName, name, category, csys, (entity->m_thornFlags & 2) != 0,
					(entity->m_thornFlags & 4) != 0, fog, hardpoint || category == 0, entity->m_lightGroup, entity->m_sortGroup,
					ThornGetRenderType(entity, script), loadout, priority, runningLights);
			}
			break;

		case K_ENTITY_CAMERA:
			{
				const ThornCameraProperties properties = static_cast<const ThornCameraEntity*>(entity)->props;
				add_set_script_Camera(i, csys, name, &properties);
				add_set_script_Setpoint(i, csys, name, entity);
			}
			break;

		case K_ENTITY_LIGHT:
			{
				const ThornLightProperties properties = static_cast<const ThornLightEntity*>(entity)->props;
				const D3DCOLORVALUE& diffuse = properties.d3d_light.Diffuse;
				if (_stricmp(entity->m_label, "LtShadowSource") == 0)
				{
					hasShadowSource = true;
					if (properties.d3d_light.Type == D3DLIGHT_DIRECTIONAL)
					{
						Vector direction = csys.orient * properties.direction;
						direction.normalize();
						shadowSourceDirectional = true;
						shadowSourceDirection = direction;
					}
					else
					{
						shadowSourceDirectional = false;
						shadowSourcePosition = csys.pos;
					}
					shadowSourceColor = Vector(diffuse.r, diffuse.g, diffuse.b);
				}
				else if (_stricmp(entity->m_label, "LtGlareSource") == 0)
				{
					hasGlareSource = true;
					if (properties.d3d_light.Type == D3DLIGHT_DIRECTIONAL)
					{
						Vector direction = csys.orient * properties.direction;
						const float scale = 1.0f / static_cast<float>(sqrt(direction.x * direction.x +
							(direction.y * direction.y + direction.z * direction.z)));
						direction.x *= scale;
						direction.y *= scale;
						direction.z *= scale;
						glareSourceDirectional = true;
						glareSourceDirection = direction;
					}
					else
					{
						glareSourceDirectional = false;
						glareSourcePosition = csys.pos;
					}
					glareSourceColor = Vector(diffuse.r, diffuse.g, diffuse.b);
				}
				else if (properties.on)
				{
					add_set_script_light(i, csys, &properties, entity->m_lightGroup);
				}
			}
			break;

		case K_ENTITY_MARKER:
			add_set_script_Setpoint(i, csys, name, entity);
			break;

		case K_ENTITY_SCENE:
			{
				const LightRGB& ambient = static_cast<const ThornSceneEntity*>(entity)->props.ambient;
				ambientColor.x = static_cast<float>(ambient.r * (1.0 / 255.0));
				ambientColor.y = static_cast<float>(ambient.g * (1.0 / 255.0));
				ambientColor.z = static_cast<float>(ambient.b * (1.0 / 255.0));
			}
			break;

		default:
			break;
		}
	}
	ThornScriptDestroy(&engine);

	for (int i = 0; i < setpoints.count(); i++)
	{
		const SetpointInfo* setpoint = setpoints[i];
		if (setpoint->properties.valid)
		{
			CharPlaceInfo* place = placements.add();
			malloc_strcpy(&place->name, setpoint->name);
			place->csys = setpoint->csys;
			place->occupancy = setpoint->properties.occupancy;
			place->posture = setpoint->properties.posture;
			place->type = setpoint->properties.special;
		}
	}
}

// scene = [all,] ambient|traffic|once, script.thn [, priority]
void RoomData::read_ambient_script(INI_Reader* ini)
{
	char values[4][256];
	int count = 0;
	for (; count < 4 && !ini->is_value_empty(count); count++)
	{
		strcpy(values[count], ini->get_value_string(count));
	}

	const int first = count >= 1 && _stricmp(values[0], "all") == 0 ? 1 : 0;
	count -= first;
	if (count != 2 && count != 3)
	{
		COMMON_ERROR("Invalid scene = specification in [Room] block in file %s\nExpecting: scene = ambient|traffic|once, script.thn, [priority]\n",
			ini->get_file_name());
		return;
	}

	const char* kind = values[first];
	const char* script = values[first + 1];
	const char* priorityName = count == 3 ? values[first + 2] : nullptr;

	unsigned int type;
	if (_stricmp(kind, "ambient") == 0)
	{
		type = AMBIENT_SCRIPT_AMBIENT;
	}
	else if (_stricmp(kind, "traffic") == 0)
	{
		type = AMBIENT_SCRIPT_TRAFFIC;
		COMMON_WARNING("traffic ambient is obsolete in room .ini %s\n", ini->get_file_name());
	}
	else if (_stricmp(kind, "once") == 0)
	{
		type = AMBIENT_SCRIPT_ONCE;
	}
	else
	{
		COMMON_ERROR("Invalid scene = specification in [Room] block in file %s\nExpecting: scene = ambient|traffic|once, script.thn\n",
			ini->get_file_name());
		return;
	}

	unsigned long priority = 0;
	if (priorityName != nullptr)
	{
		RtcSlider::validate_setting(priorityName, ini->get_file_name());
		priority = CreateID(priorityName);
	}

	AmbientScriptInfo* ambient = ambientScripts.add();
	ambient->type = type;
	malloc_strcpy(&ambient->name, script);
	ambient->priority = priority;
}

void RoomData::read_RoomInfo_block(INI_Reader* ini)
{
	while (ini->read_value())
	{
		if (ini->is_value("set_script"))
		{
			read_set_script(ini->get_value_string());
		}
		else if (ini->is_value("mesh"))
		{
			COMMON_WARNING("mesh is obsolete in %s, use the setscript to specify the room mesh\n", ini->get_file_name());
		}
		else if (ini->is_value("animation") || ini->is_value("animation_oneshot"))
		{
			if (numScripts < 32)
			{
				malloc_strcpy(&scripts[numScripts], ini->get_value_string());
				scriptLoops[numScripts] = ini->is_value("animation");
				numScripts++;
			}
			else
			{
				COMMON_WARNING("more than 32 animations in %s\n", ini->get_file_name());
			}
		}
		else if (ini->is_value("background_script"))
		{
			COMMON_WARNING("background_script is obsolete in %s, use scene\n", ini->get_file_name());
		}
		else if (ini->is_value("background_script_oneshot"))
		{
			COMMON_WARNING("background_script_oneshot is obsolete in %s, use scene\n", ini->get_file_name());
		}
		else if (ini->is_value("mission_vendor_type"))
		{
			COMMON_WARNING("mission_vendor_type is obsolete in %s\n", ini->get_file_name());
		}
		else if (ini->is_value("goodscart_script"))
		{
			malloc_strcpy(&goodscartScript, ini->get_value_string());
			goodscartID = 0;
			if (!ini->is_value_empty(1))
			{
				const char* priorityName = ini->get_value_string(1);
				RtcSlider::validate_setting(priorityName, ini->get_file_name());
				goodscartID = CreateID(priorityName);
			}
		}
		else if (ini->is_value("goodscart_script_fighter"))
		{
			COMMON_WARNING("goodscart_script_fighter is obsolete in %s, use goodscart_script\n", ini->get_file_name());
		}
		else if (ini->is_value("goodscart_script_elite"))
		{
			COMMON_WARNING("goodscart_script_elite is obsolete in %s, use goodscart_script\n", ini->get_file_name());
		}
		else if (ini->is_value("goodscart_script_freighter"))
		{
			COMMON_WARNING("goodscart_script_freighter is obsolete in %s, use goodscart_script\n", ini->get_file_name());
		}
		else if (ini->is_value("cutoff_shadow_z"))
		{
			hasCutoffShadowZ = true;
			cutoffShadowZ = ini->get_value_float(0);
		}
		else if (ini->is_value("extra_shadow_height_offset"))
		{
			extraShadowHeightOffset = ini->get_value_float(0);
		}
		else if (ini->is_value("news_material"))
		{
			COMMON_ERROR("news_material is obsolete in %s\n", ini->get_file_name());
		}
		else if (ini->is_value("is_outside"))
		{
			COMMON_WARNING("is_outside is obsolete in %s\n", ini->get_file_name());
		}
		else if (ini->is_value("scene"))
		{
			read_ambient_script(ini);
		}
		else
		{
			warn(ini, false);
		}
	}
}

// music / ambient = sound [, oneshot]
void RoomData::read_Sound_block(INI_Reader* ini)
{
	while (ini->read_value())
	{
		if (ini->is_value("music"))
		{
			music = ini->get_value_string(0);
			musicLooped = ini->is_value_empty(1) || _stricmp(ini->get_value_string(1), "oneshot") != 0;
		}
		else if (ini->is_value("ambient"))
		{
			ambientSound = ini->get_value_string(0);
			ambientSoundLooped = ini->is_value_empty(1) || _stricmp(ini->get_value_string(1), "oneshot") != 0;
		}
		else
		{
			warn(ini, false);
		}
	}
}

void RoomData::add_set_script_light(unsigned long, const Csys& csys, const ThornLightProperties* properties,
	unsigned char lightGroup)
{

	RoomLightInfo* light = lights.add();
	light->csys = csys;
	light->dir = properties->direction;
	memcpy(light->d3dLight, &properties->d3d_light, sizeof(light->d3dLight));
	light->lightGroup = lightGroup;
}

void RoomData::add_set_script_Prop(const char* templateName, const char* name, int category, const Csys& csys, bool flag2,
	bool flag4, bool fog, bool hardpoint, unsigned char lightGroup, signed char sortGroup, unsigned long renderType,
	const char* loadout, unsigned long priority, bool runningLights)
{
	RoomPropInfo* prop = props.add();
	malloc_strcpy(&prop->templateName, templateName);
	malloc_strcpy(&prop->name, name);
	prop->category = category;
	prop->csys = csys;
	prop->thornFlag2 = flag2;
	prop->thornFlag4 = flag4;
	prop->fog = fog;
	prop->hardpoint = hardpoint;
	prop->lightGroup = lightGroup;
	prop->sortGroup = sortGroup;
	prop->renderType = renderType;
	malloc_strcpy(&prop->loadout, loadout);
	prop->priority = priority;
	prop->runningLights = runningLights;
}

void RoomData::add_set_script_Camera(unsigned long, const Csys& csys, const char* name, const ThornCameraProperties* properties)
{
	RoomCameraInfo* info = cameras.add();
	info->name = name != nullptr ? name : "";
	info->csys = csys;
	info->fov = properties->h_fov;
	info->znear = properties->near_plane;
	info->zfar = properties->far_plane;
}

void RoomData::add_set_script_Setpoint(unsigned long, const Csys& csys, const char* name, const ThornEntity*)
{
	SetpointInfo* setpoint = setpoints.add();
	malloc_strcpy(&setpoint->name, name);
	setpoint->csys = csys;
	setpoint->properties.extract_from_name(name);
}

// [Camera] name = the set script's camera the room is seen through.
void RoomData::read_Camera_block(INI_Reader* ini)
{
	while (ini->read_value())
	{
		if (ini->is_value("name"))
		{
			malloc_strcpy(&cameraName, ini->get_value_string());
		}
		else if (ini->is_value("index"))
		{
			COMMON_WARNING("index is obsolete in %s, use a camera name\n", ini->get_file_name());
		}
		else if (ini->is_value("near_plane"))
		{
			COMMON_WARNING("near_plane is obsolete in %s, use a camera name\n", ini->get_file_name());
		}
		else if (ini->is_value("far_plane"))
		{
			COMMON_WARNING("far_plane is obsolete in %s, use a camera name\n", ini->get_file_name());
		}
		else
		{
			warn(ini, false);
		}
	}
}

// The room's camera: a copy of the set script's camera [Camera] names, or one
// of three built-in debug views; the default camera when the room names
// none or a camera the script does not have.
void RoomData::setup_Camera()
{
	camera.clear();
	if (cameraName == nullptr)
	{
		return;
	}

	if (_stricmp(cameraName, "debug_detailtest") == 0)
	{
		camera.csys.pos = Vector(-1.002f, 1.418f, 2.807f);
		camera.csys.orient = Matrix(Vector(0.985f, -0.0013f, -0.1724f), Vector(-0.0308f, 0.9826f, -0.1828f),
			Vector(0.1696f, 0.1853f, 0.9679f));
	}
	else if (_stricmp(cameraName, "debug_straight_up") == 0)
	{
		camera.csys.pos = Vector(0.0f, 0.0f, 0.0f);
		camera.csys.orient = Matrix(Vector(1.0f, 0.0f, 0.0f), Vector(0.0f, 0.0f, 1.0f), Vector(0.0f, -1.0f, 0.0f));
	}
	else if (_stricmp(cameraName, "debug_anim") == 0)
	{
		camera.csys.pos = Vector(-2.816f, 1.19f, 4.999f);
		camera.csys.orient = Matrix(Vector(0.040315f, -0.10296f, -0.99387f), Vector(-0.17504f, 0.97857f, -0.10848f),
			Vector(0.98374f, 0.17834f, 0.021429f));
	}
	else
	{
		for (int i = 0; i < cameras.count(); i++)
		{
			if (_stricmp(cameraName, cameras[i]->name.c_str()) == 0)
			{
				camera = *cameras[i];
				break;
			}
		}
	}
}

void RoomData::unsetup_Camera()
{
	camera.clear();
}

// The last camera of that name (in any case); a warning when there is none.
const RoomCameraInfo* RoomData::find_camera(const char* name, const char* script) const
{
	const RoomCameraInfo* found = nullptr;
	for (int i = 0; i < cameras.count(); i++)
	{
		if (_stricmp(name, cameras[i]->name.c_str()) == 0)
		{
			found = cameras[i];
		}
	}
	if (found == nullptr)
	{
		COMMON_WARNING("script %s calls for camera %s which does not exist in room .ini = %s\n", script, name, iniFile);
	}
	return found;
}

// The last camera whose name has the same generic part (see
// make_setpoint_name_generic).
const RoomCameraInfo* RoomData::find_camera_generic(const char* name, const char* script) const
{
	char generic[1024];
	make_setpoint_name_generic(name, generic);

	const RoomCameraInfo* found = nullptr;
	for (int i = 0; i < cameras.count(); i++)
	{
		char cameraGeneric[1024];
		make_setpoint_name_generic(cameras[i]->name.c_str(), cameraGeneric);
		if (_stricmp(generic, cameraGeneric) == 0)
		{
			found = cameras[i];
		}
	}
	if (found == nullptr)
	{
		COMMON_ERROR("script %s calls for a camera name matching */%s/*, but none exist in room .ini = %s\n", script, generic,
			iniFile);
	}
	return found;
}

// The last setpoint of that name (in any case); an error when there is none.
const SetpointInfo* RoomData::find_setpoint(const char* name, const char* script) const
{
	const SetpointInfo* found = nullptr;
	for (int i = 0; i < setpoints.count(); i++)
	{
		if (_stricmp(name, setpoints[i]->name) == 0)
		{
			found = setpoints[i];
		}
	}
	if (found == nullptr)
	{
		COMMON_ERROR("script %s calls for setpoint %s which does not exist in room .ini = %s\n", script, name, iniFile);
	}
	return found;
}

// The last setpoint whose name has the same generic part.
const SetpointInfo* RoomData::find_setpoint_generic(const char* name, const char* script) const
{
	char generic[1024];
	make_setpoint_name_generic(name, generic);

	const SetpointInfo* found = nullptr;
	for (int i = 0; i < setpoints.count(); i++)
	{
		char setpointGeneric[1024];
		make_setpoint_name_generic(setpoints[i]->name, setpointGeneric);
		if (_stricmp(generic, setpointGeneric) == 0)
		{
			found = setpoints[i];
		}
	}
	if (found == nullptr)
	{
		COMMON_ERROR("script %s calls for setpoint %s which does not exist in room .ini = %s\n", script, name, iniFile);
	}
	return found;
}

// The last character placement of that name (in any case).
CharPlaceInfo* RoomData::find_CharacterPlacement(const char* name)
{
	CharPlaceInfo* found = nullptr;
	for (int i = 0; i < placements.count(); i++)
	{
		if (_stricmp(name, placements[i]->name) == 0)
		{
			found = placements[i];
		}
	}
	return found;
}

// The setpoint of that name: its name (where the caller has none yet) and its
// Csys.
const SetpointInfo* RoomData::apply_setpoint(const char* name, char** setpointName, Csys* csys, const char* script)
{
	const SetpointInfo* setpoint = find_setpoint(name, script);
	if (setpoint == nullptr)
	{
		return nullptr;
	}
	if (setpointName != nullptr && *setpointName == nullptr)
	{
		malloc_strcpy(setpointName, setpoint->name);
	}
	*csys = setpoint->csys;
	return setpoint;
}

// The part of a setpoint name between its first and its last slash
// ("a/b/c" -> "b"); "" when it has fewer than two.
void RoomData::make_setpoint_name_generic(const char* name, char* generic)
{
	const char* first = strchr(name, '/');
	if (first != nullptr)
	{
		strcpy(generic, first + 1);
		char* last = strrchr(generic, '/');
		if (last != nullptr)
		{
			*last = 0;
			return;
		}
	}
	generic[0] = 0;
}

// [CharacterPlacement]: the start script of the placement of that name.
void RoomData::read_CharacterPlacement_block(INI_Reader* ini)
{
	char* name = nullptr;
	char* startScript = nullptr;
	while (ini->read_value())
	{
		if (ini->is_value("name"))
		{
			malloc_strcpy(&name, ini->get_value_string());
		}
		else if (ini->is_value("start_script"))
		{
			malloc_strcpy(&startScript, ini->get_value_string());
		}
		else if (ini->is_value("zoom_in"))
		{
			COMMON_ERROR("zoom_in in file %s is obsolete\n", ini->get_file_name());
		}
		else if (ini->is_value("zoom_out"))
		{
			COMMON_ERROR("zoom_out in file %s is obsolete\n", ini->get_file_name());
		}
		else
		{
			warn(ini, false);
		}
	}

	if (name == nullptr)
	{
		COMMON_ERROR("[CharacterPlacement] in file %s did not supply name\n", ini->get_file_name());
		malloc_strfree(&startScript);
		return;
	}

	CharPlaceInfo* place = find_CharacterPlacement(name);
	if (place != nullptr)
	{
		malloc_strcpy(&place->startScript, startScript);
	}
	else
	{
		COMMON_ERROR("[CharacterPlacement] in file %s refers to setpoint %s which does not exist\n", ini->get_file_name(), name);
	}
	malloc_strfree(&name);
	malloc_strfree(&startScript);
}

void RoomData::read_PlayerShipPlacement_block(INI_Reader* ini)
{
	ShipPlaceInfo* place = shipPlacements.add();
	place->player = true;
	place->forSale = false;
	while (ini->read_value())
	{
		if (ini->is_value("name"))
		{
			apply_setpoint(ini->get_value_string(), &place->name, &place->csys, ini->get_file_name());
		}
		else if (ini->is_value("landing_script"))
		{
			malloc_strcpy(&place->landingScript, ini->get_value_string());
		}
		else if (ini->is_value("launching_script"))
		{
			malloc_strcpy(&place->launchingScript, ini->get_value_string());
		}
		else
		{
			warn(ini, false);
		}
	}
}

void RoomData::read_ForSaleShipPlacement_block(INI_Reader* ini)
{
	ShipPlaceInfo* place = shipPlacements.add();
	place->player = false;
	place->forSale = true;
	while (ini->read_value())
	{
		if (ini->is_value("name"))
		{
			apply_setpoint(ini->get_value_string(), &place->name, &place->csys, ini->get_file_name());
		}
		else
		{
			warn(ini, false);
		}
	}
}

void RoomData::read_Hotspot_block(INI_Reader* ini)
{
	RoomButtonInfo* hotspot = hotspots.add();
	while (ini->read_value())
	{
		if (ini->is_value("name"))
		{
			malloc_strcpy(&hotspot->name, ini->get_value_string());
		}
		else if (ini->is_value("behavior"))
		{
			char* behavior = nullptr;
			malloc_strcpy(&behavior, ini->get_value_string());
			hotspot->behavior = select_option_from_string(behavior, HotspotBehaviors,
				static_cast<int>(sizeof(HotspotBehaviors) / sizeof(HotspotBehaviors[0])), ini->get_file_name());
			malloc_strfree(&behavior);
		}
		else if (ini->is_value("zoom_in"))
		{
			// (The shipped message prints the address of INI_Reader::get_name
			// for the file name.)
			COMMON_ERROR("zoom_in is obsolete in ini file %s\n", ini->get_name());
		}
		else if (ini->is_value("zoom_out"))
		{
			COMMON_ERROR("zoom_out is obsolete in ini file %s\n", ini->get_name());
		}
		else if (ini->is_value("room_switch"))
		{
			malloc_strcpy(&hotspot->roomSwitch, ini->get_value_string());
		}
		else if (ini->is_value("virtual_room"))
		{
			malloc_strcpy(&hotspot->virtualRoom, ini->get_value_string());
		}
		else if (ini->is_value("set_virtual_room"))
		{
			malloc_strcpy(&hotspot->setVirtualRoom, ini->get_value_string());
		}
		else if (ini->is_value("state_send"))
		{
			hotspot->stateSend |= static_cast<int>(ini->get_value_float(0));
		}
		else if (ini->is_value("state_read"))
		{
			hotspot->stateRead |= static_cast<int>(ini->get_value_float(0));
		}
		else if (ini->is_value("state_transition"))
		{
			// The first free one of four (more are ignored).
			for (char*& transition : hotspot->stateTransitions)
			{
				if (transition == nullptr)
				{
					malloc_strcpy(&transition, ini->get_value_string());
					break;
				}
			}
		}
		else
		{
			warn(ini, false);
		}
	}
}

// [FlashlightSet] and [FlashlightLine]: the lights' look and their points
// (and a line's number of lights).
void RoomData::read_FlashLightSet_block(INI_Reader* ini)
{
	FlashLightSetInfo* set = flashlightSets.add();
	set->kind = FLASHLIGHT_SET;
	while (ini->read_value())
	{
		if (ini->is_value("color"))
		{
			set->color = ini->get_vector();
		}
		else if (ini->is_value("icolor"))
		{
			set->color = ini->get_vector() / 255.0f;
		}
		else if (ini->is_value("scale"))
		{
			set->scale = ini->get_value_float(0);
		}
		else if (ini->is_value("gap"))
		{
			set->gap = ini->get_value_float(0);
		}
		else if (ini->is_value("blink"))
		{
			set->blink = ini->get_value_float(0);
		}
		else if (ini->is_value("endpause"))
		{
			set->endPause = ini->get_value_float(0);
		}
		else if ((ini->is_value("hardpoint") || ini->is_value("setpoint")) && set->pointCount == 64)
		{
			COMMON_WARNING("more than 64 points in a [FlashlightSet] in %s\n", ini->get_file_name());
		}
		else if (ini->is_value("hardpoint"))
		{
			malloc_strcpy(&set->hardpoints[set->pointCount], ini->get_value_string());
			set->pointCount++;
		}
		else if (ini->is_value("setpoint"))
		{
			malloc_strcpy(&set->setpoints[set->pointCount], ini->get_value_string());
			set->pointCount++;
		}
		else
		{
			warn(ini, false);
		}
	}
}

void RoomData::read_FlashLightLine_block(INI_Reader* ini)
{
	FlashLightSetInfo* set = flashlightSets.add();
	set->kind = FLASHLIGHT_LINE;
	while (ini->read_value())
	{
		if (ini->is_value("color"))
		{
			set->color = ini->get_vector();
		}
		else if (ini->is_value("icolor"))
		{
			set->color = ini->get_vector() / 255.0f;
		}
		else if (ini->is_value("scale"))
		{
			set->scale = ini->get_value_float(0);
		}
		else if (ini->is_value("gap"))
		{
			set->gap = ini->get_value_float(0);
		}
		else if (ini->is_value("blink"))
		{
			set->blink = ini->get_value_float(0);
		}
		else if (ini->is_value("endpause"))
		{
			set->endPause = ini->get_value_float(0);
		}
		else if ((ini->is_value("hardpoint") || ini->is_value("setpoint")) && set->pointCount == 64)
		{
			COMMON_WARNING("more than 64 points in a [FlashlightLine] in %s\n", ini->get_file_name());
		}
		else if (ini->is_value("hardpoint"))
		{
			malloc_strcpy(&set->hardpoints[set->pointCount], ini->get_value_string());
			set->pointCount++;
		}
		else if (ini->is_value("setpoint"))
		{
			malloc_strcpy(&set->setpoints[set->pointCount], ini->get_value_string());
			set->pointCount++;
		}
		else if (ini->is_value("numlights"))
		{
			set->lineLights = static_cast<int>(ini->get_value_float(0));
		}
		else
		{
			warn(ini, false);
		}
	}

	// The lights are interpolated between the first two points.
	if (set->pointCount < 2 || set->lineLights < 2)
	{
		COMMON_WARNING("a [FlashlightLine] in %s needs two points and numlights of 2 or more\n", ini->get_file_name());
		set->lineLights = 0;
	}
	else if (set->lineLights > 64)
	{
		COMMON_WARNING("more than 64 lights in a [FlashlightLine] in %s\n", ini->get_file_name());
		set->lineLights = 64;
	}
}

void RoomData::fixup_FlashLight_list(INSTANCE_INDEX instance, const HardpointSummary* summary)
{
	for (int i = 0; i < flashlightSets.count(); i++)
	{
		flashlightSets[i]->fixup(instance, summary, this);
	}
}

void RoomData::unfixup_FlashLight_list()
{
	for (int i = 0; i < flashlightSets.count(); i++)
	{
		flashlightSets[i]->unfixup();
	}
}

// An unknown block or value (nothing is reported).
void RoomData::warn(INI_Reader*, bool)
{
}

void RoomData::read_from_ini(const char* file)
{
	char path[MAX_PATH];
	GetFileSysPath(path, file, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return;
	}

	while (ini.read_header())
	{
		if (ini.is_header("Room") || ini.is_header("Room_Info"))
		{
			read_RoomInfo_block(&ini);
		}
		else if (ini.is_header("Cloud"))
		{
			COMMON_WARNING("[Cloud] is obsolete in %s", path);
		}
		else if (ini.is_header("Room_Sound") || ini.is_header("Sound"))
		{
			read_Sound_block(&ini);
		}
		else if (ini.is_header("Fog"))
		{
			COMMON_WARNING("[Fog] is obsolete in %s, fog settings should be in scripts", path);
		}
		else if (ini.is_header("Camera"))
		{
			read_Camera_block(&ini);
		}
		else if (ini.is_header("CharacterPlacement"))
		{
			read_CharacterPlacement_block(&ini);
		}
		else if (ini.is_header("GoodsCartPlacement"))
		{
			COMMON_WARNING("[GoodsCartPlacement] is obsolete in %s", path);
		}
		else if (ini.is_header("RepairRobotPlacement"))
		{
			COMMON_WARNING("[RepairRobotPlacement] is obsolete in %s", path);
		}
		else if (ini.is_header("GoodsPilePlacement"))
		{
			COMMON_WARNING("[GoodsPilePlacement] is obsolete in %s", path);
		}
		else if (ini.is_header("ShipPlacement"))
		{
			COMMON_WARNING("%s", "[ShipPlacement] is obsolete");
		}
		else if (ini.is_header("PlayerShipPlacement"))
		{
			read_PlayerShipPlacement_block(&ini);
		}
		else if (ini.is_header("ForSaleShipPlacement"))
		{
			read_ForSaleShipPlacement_block(&ini);
		}
		else if (ini.is_header("MonitorPlacement"))
		{
			COMMON_WARNING("%s", "[MonitorPlacement] is obsolete");
		}
		else if (ini.is_header("Effect"))
		{
			COMMON_WARNING("%s", "[Effect] is obsolete");
		}
		else if (ini.is_header("AvailableShip"))
		{
			COMMON_WARNING("%s", "[AvailableShip] is obsolete");
		}
		else if (ini.is_header("Hotspot"))
		{
			read_Hotspot_block(&ini);
		}
		else if (ini.is_header("FlashlightSet"))
		{
			read_FlashLightSet_block(&ini);
		}
		else if (ini.is_header("FlashlightLine"))
		{
			read_FlashLightLine_block(&ini);
		}
		else if (ini.is_header("Billboard"))
		{
			COMMON_WARNING("%s", "[Billboard] is obsolete");
		}
		else if (ini.is_header("Light"))
		{
			COMMON_WARNING("%s", "[Light] is obsolete");
		}
		else if (ini.is_header("Lighting"))
		{
			COMMON_WARNING("%s", "[Lighting] is obsolete");
		}
	}
	ini.close();
}

// Calls 'callback' for every [CharacterPlacement] block of the room's ini
// file, with its index.
void RoomData::enumerate_CharacterPlacement_ini(void (*callback)(int index, INI_Reader* ini, void* data), void* data) const
{
	char path[MAX_PATH];
	GetFileSysPath(path, iniFile, DALib::Data);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return;
	}

	int index = 0;
	while (ini.read_header())
	{
		if (ini.is_header("CharacterPlacement"))
		{
			callback(index, &ini, data);
			index++;
		}
	}
	ini.close();
}
