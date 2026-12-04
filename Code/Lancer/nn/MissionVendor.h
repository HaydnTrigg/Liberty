#pragma once

#ifndef LANCER_NN_MISSIONVENDOR_H
#define LANCER_NN_MISSIONVENDOR_H

#include <string>
#include <vector>

#include <Common/FmtStr.h>
#include <x86math/3dMath.h>

#include "Interface/Event.h"
#include "Interface/WinControl.h"
#include "cmn/SwappedMaterial.h"

/*
 * nn/MissionVendor.h
 *
 * The mission vendor of a base (the job board): the base's missions in five
 * rows with a scroll bar, the mission chosen with its destination, title,
 * reward, text and a video of its type, and the accept button that asks the
 * server. The server's answer (GFMISSIONVENDORACCEPTANCE) comes through
 * MissionVendor_Acceptance; GFMISSIONVENDORWHYEMPTY's reason is shown when
 * the base offers no missions.
 */

class MissionVendorAcceptance;
class MissionVendorProperties;
class RichTextWin;
class UIScroll;
struct ButtonControl;
struct StaticControl;
struct TextControl;
struct WireButtonControl;

class NN_MissionVendor : public WinControl, public Event::Handler
{
public:
	NN_MissionVendor();
	~NN_MissionVendor() override;

	// The set-up: the background, the close button, the title; without
	// missions the reason only; else the video screen, the accept button, the
	// rows, the scroll bar, the mission's texts and icon; the list built.
	bool setup(Win3D* parent, MsgArg param) override;
	// Every frame: closed once the server accepted the mission.
	void update() override;
	// Every frame: the rows' highlights, the buttons' cursor.
	void draw() override;
	// The buttons (close; accept: the server asked; a row: its mission shown),
	// the mouse over a row, the scroll bar moved.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The key event 0x10 closes the window.
	bool handle(int event) override;

	// Closed: the navigation bar told, the window destroyed.
	void close();
	// The base's missions copied; the first one shown, the scroll bar's range.
	void build_list();
	// The rows from the scroll bar's position.
	void refresh();
	// The mission chosen shown (none: the server's answer as the text).
	void show_mission();
	// The mission's video (its type's icon texture on MV_vidmaterial) and icon.
	void show_video();
	// The rows and the mission chosen shown, its texts learnt by the knowledge
	// map.
	void select_mission();

	// No video: its name emptied, the material forgotten.
	void clear_video()
	{
		videoName.clear();
		video.reset();
	}

	// The video's material given its own texture back and forgotten, its name
	// emptied (the destructor).
	void release_video()
	{
		video.release();
		clear_video();
	}

	Vector position;						// the frame's place (setup)
	void (*callback)(void* user, int accepted);	// told when the window closes
	void* user;
	bool closing;							// the mission was accepted (MissionVendor_Acceptance)
	int materials;							// MissionVendor.txm's library (-1: none)
	std::string videoName;
	SwappedMaterial video;					// MV_vidmaterial
	int firstRow;							// the scroll bar's position
	int unknown374;
	int selected;							// the mission shown (-1: none)
	FmtStr text;							// the server's answer (shown without a mission)
	MissionVendorProperties* missions;		// the base's missions (new[]; the destructor frees them)
	int missionCount;
	std::vector<const char*> icons;			// each mission type's icon model
	WireButtonControl* acceptButton;
	ButtonControl* closeButton;
	TextControl* title;
	StaticControl* rowIcons[5];
	WireButtonControl* rowIconFrames[5];
	WireButtonControl* rowBoxes[5];
	TextControl* rowDests[5];
	TextControl* rowTitles[5];
	TextControl* rowRewards[5];
	UIScroll* scroll;
	TextControl* missionDest;
	TextControl* missionTitle;
	TextControl* missionReward;
	RichTextWin* missionText;
	unsigned int unknown43C;
	TextControl* reject;					// string resource 0x72F, the server's answer
	unsigned int unknown444;
	int hoverRow;							// -1: none
	int selectedRow;						// -1: none
	StaticControl* icon;					// the mission's
	StaticControl* background;
	bool noMissions;
};

// The server's answer to the mission chosen: accepted - the window closes;
// else its text is shown in the mission's place.
void MissionVendor_Acceptance(const MissionVendorAcceptance& acceptance);

// GFMISSIONVENDORWHYEMPTY's reason (the vendor's text when it has no
// missions).
extern unsigned int missionVendorWhyEmpty;

#endif // LANCER_NN_MISSIONVENDOR_H
