#pragma once

#ifndef ROOMDATA_H
#define ROOMDATA_H

#include <vector>

#include <x86math/3dMath.h>

#include "AmbientScriptInfo.h"
#include "CharPlaceInfo.h"
#include "Common.h"
#include "FlashLightSetInfo.h"
#include "ID_String.h"
#include "RoomButtonInfo.h"
#include "RoomCameraInfo.h"
#include "RoomLightInfo.h"
#include "RoomPropInfo.h"
#include "SetpointInfo.h"
#include "ShipPlaceInfo.h"

/*
 * RoomData.h
 *
 * A room of a base: its ids, its nickname and ini file, its animation
 * scripts and shadow settings, and what its set script and ini file place in
 * it (cameras, lights, props, setpoints, character and ship placements,
 * hotspots, flashing lights, ambient scripts). init names the room, load
 * reads it, fixup binds it to the room's engine instance. It is not
 * copyable (the shipped DLL exported the implicit copy constructor and
 * operator=, which shared the owned elements; nothing called them).
 */

class HardpointSummary;
class INI_Reader;
struct ThornCameraProperties;
struct ThornEntity;
struct ThornLightProperties;

// A list of T* that owns its elements: the destructor and destroy delete
// them, clear forgets them. The copy constructor and operator= are the
// vector's (they share the elements); RoomData, its owner, is not copyable.
template <class T>
class OwnerVector
{
public:
	OwnerVector()
	{
		items.clear();
	}

	~OwnerVector();

	void destroy();

	// Empties the list without deleting the elements.
	void clear()
	{
		items.clear();
	}

	// A new default element, appended.
	T* add();

	int count() const
	{
		return static_cast<int>(items.size());
	}

	T* operator[](int i) const
	{
		return items[i];
	}

	std::vector<T*> items;
};

template <class T>
OwnerVector<T>::~OwnerVector()
{
	destroy();
}

template <class T>
void OwnerVector<T>::destroy()
{
	for (unsigned int i = 0; i < items.size(); i++)
	{
		delete items[i];
		items[i] = nullptr;
	}
	items.clear();
}

template <class T>
T* OwnerVector<T>::add()
{
	T* item = new T;
	items.push_back(item);
	return item;
}

class COMMON_DEC RoomData
{
public:
	RoomData();
	RoomData(const RoomData&) = delete;
	~RoomData();
	RoomData& operator=(const RoomData&) = delete;

	void clear();
	void destroy();

	// Calls 'callback' for every [CharacterPlacement] section of the room's
	// ini file.
	void enumerate_CharacterPlacement_ini(void (*callback)(int index, INI_Reader* ini, void* data), void* data) const;

	const RoomCameraInfo* find_camera(const char* name, const char* script) const;
	const RoomCameraInfo* find_camera_generic(const char* name, const char* script) const;
	const SetpointInfo* find_setpoint(const char* name, const char* script) const;
	const SetpointInfo* find_setpoint_generic(const char* name, const char* script) const;
	void fixup(INSTANCE_INDEX instance);

	const RoomCameraInfo* get_camera_info() const
	{
		return &camera;
	}

	void init(unsigned int base, unsigned int room, const char* name, const char* file);
	void load();
	void unfixup();
	void unload();

private:
	void add_set_script_Camera(unsigned long id, const Csys& csys, const char* name, const ThornCameraProperties* properties);
	void add_set_script_Prop(const char* templateName, const char* name, int category, const Csys& csys, bool flag2, bool flag4, bool fog, bool hardpoint, unsigned char lightGroup, signed char sortGroup, unsigned long renderType, const char* loadout, unsigned long priority, bool runningLights);
	void add_set_script_Setpoint(unsigned long id, const Csys& csys, const char* name, const ThornEntity* entity);
	void add_set_script_light(unsigned long id, const Csys& csys, const ThornLightProperties* properties, unsigned char lightGroup);
	const SetpointInfo* apply_setpoint(const char* name, char** setpointName, Csys* csys, const char* script);
	CharPlaceInfo* find_CharacterPlacement(const char* name);
	void fixup_FlashLight_list(INSTANCE_INDEX instance, const HardpointSummary* summary);
	static void make_setpoint_name_generic(const char* name, char* generic);
	void read_Camera_block(INI_Reader* ini);
	void read_CharacterPlacement_block(INI_Reader* ini);
	void read_FlashLightLine_block(INI_Reader* ini);
	void read_FlashLightSet_block(INI_Reader* ini);
	void read_ForSaleShipPlacement_block(INI_Reader* ini);
	void read_Hotspot_block(INI_Reader* ini);
	void read_PlayerShipPlacement_block(INI_Reader* ini);
	void read_RoomInfo_block(INI_Reader* ini);
	void read_Sound_block(INI_Reader* ini);
	void read_ambient_script(INI_Reader* ini);
	void read_from_ini(const char* file);
	void read_set_script(const char* file);
	void setup_Camera();
	void unfixup_FlashLight_list();
	void unsetup_Camera();
	void warn(INI_Reader* ini, bool header);

public:
	unsigned int baseID;
	unsigned int roomID;					// the location id (MakeLocationID of the base and nickname)
	bool loaded;
	char* nickname;
	char* iniFile;
	char* scripts[32];						// animation / animation_oneshot
	bool scriptLoops[32];					// true for animation
	int numScripts;
	char* goodscartScript;
	unsigned int goodscartID;
	bool hasCutoffShadowZ;
	float cutoffShadowZ;
	float extraShadowHeightOffset;
	ID_String music;						// [Sound] music
	ID_String ambientSound;					// [Sound] ambient
	bool musicLooped;						// not "oneshot" (true when cleared)
	bool ambientSoundLooped;				// true
	Vector ambientColor;					// the set script's scene (1, 1, 1)
	bool hasShadowSource;					// the set script's LtShadowSource light
	bool shadowSourceDirectional;			// true
	Vector shadowSourcePosition;			// (0, 0, 0)
	Vector shadowSourceDirection;			// (0, 1, 0)
	Vector shadowSourceColor;				// (0, 0, 0)
	bool hasGlareSource;					// the set script's LtGlareSource light
	bool glareSourceDirectional;			// true
	Vector glareSourcePosition;				// (0, 0, 0)
	Vector glareSourceDirection;			// (0, 1, 0)
	Vector glareSourceColor;				// (0, 0, 0)
	OwnerVector<RoomCameraInfo> cameras;
	OwnerVector<RoomLightInfo> lights;
	OwnerVector<RoomPropInfo> props;
	OwnerVector<SetpointInfo> setpoints;
	OwnerVector<CharPlaceInfo> placements;	// the character placements
	OwnerVector<ShipPlaceInfo> shipPlacements;
	OwnerVector<RoomButtonInfo> hotspots;
	OwnerVector<FlashLightSetInfo> flashlightSets;
	OwnerVector<AmbientScriptInfo> ambientScripts;
	char* cameraName;						// [Camera] name: the camera setup_Camera uses
	RoomCameraInfo camera;
};

#endif // ROOMDATA_H
