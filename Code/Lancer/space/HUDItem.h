#pragma once

#ifndef LANCER_SPACE_HUDITEM_H
#define LANCER_SPACE_HUDITEM_H

#include <Common/BaseWatcher.h>
#include <Common/IObjRW.h>
#include <Common/TString.h>

/*
 * space/HUDItem.h
 *
 * The items of the HUD and the factories that make them. Each item's unit
 * keeps a static HUDFACTORY<T> named after its section of HUD.ini; the
 * factory adds itself to space/HUD.cpp's list when it is constructed. HUD.cpp
 * reads HUD.ini (HUD_Load), makes an item through the factory whose name is
 * the section's header, keeps it when its keep() says so (else deletes it)
 * and passes the HUD's events on to every item it keeps: the target, the
 * pane, the key commands and events, and the frame (render).
 *
 * The bodies of HUDItem's virtual functions and of the factory's are
 * space/HUD.cpp's. Most items are windows too (WinControl / Win3D): the
 * names of HUDItem's slots differ from the windows' so that an item can
 * override both.
 */

class INI_Reader;
struct ICamera;
struct ShipKeyCommand;
struct ViewRect;

class HUDItem
{
public:
	HUDItem() : toolTipIds(0), next(nullptr)
	{
	}

	virtual ~HUDItem()
	{
	}

	virtual bool unknown04();							// false
	virtual void set_pane(const ViewRect* pane);		// the HUD's camera's pane (HUD_SetPane)
	virtual bool keep();								// true: HUD_Load keeps the item made, else deletes it
	virtual void unload();								// the HUD is let go (HUD_Unload), before the item is deleted
	virtual void set_target(IObjRW* object);			// the target watched (HUD_SetTarget)
	virtual void render(ICamera* camera, float dt);		// each frame the HUD is drawn (HUD_Render)
	virtual bool key_command(ShipKeyCommand* command);	// a command of the keys (HUD_KeyCommand; true: taken)
	virtual bool key_event(const int* event);			// a key event (HUD_KeyEvent; true: taken)
	virtual bool unknown24(unsigned int unknown);		// false
	virtual void unknown28();

	// The item's tool tip asked for, with its string resource (none for 0).
	void request_tool_tip();

	TString<32> name;
	Watcher<IObjRW> target;
	int toolTipIds;					// the tool tip's string resource (HUD_Button's tool_tip_id; 0: none)
	HUDItem* next;					// in HUD.cpp's list of the items
};

struct HUDItem_Factory;

// space/HUD.cpp: a factory added to the end of the list / taken out of it
// (HUDItem_Factory's constructor and destructor).
void HUD_AddFactory(HUDItem_Factory* factory);
void HUD_RemoveFactory(HUDItem_Factory* factory);

struct HUDItem_Factory
{
	HUDItem_Factory(const char* name) : next(nullptr)
	{
		this->name = name;
		HUD_AddFactory(this);
	}

	~HUDItem_Factory()
	{
		HUD_RemoveFactory(this);
	}

	virtual HUDItem* create(INI_Reader& ini);			// the item of the section the reader is at (nullptr: none)
	virtual int unknown04(unsigned int unknown);		// 0

	HUDItem_Factory* next;
	TString<32> name;				// the header of the item's section of HUD.ini
};

template <class T>
struct HUDFACTORY : public HUDItem_Factory
{
	HUDFACTORY(const char* name) : HUDItem_Factory(name)
	{
	}

	HUDItem* create(INI_Reader& ini) override
	{
		return new T(ini);
	}
};

#endif // LANCER_SPACE_HUDITEM_H
