#include <stdio.h>
#include <wchar.h>

#include <algorithm>
#include <vector>

#include <Common/Archetype.h>
#include <Common/Common.h>
#include <Common/ObjectType.h>
#include <Common/RenderDisplayList.h>
#include <Common/Reputation.h>
#include <Common/StyleNode.h>
#include <Common/TString.h>
#include <DALib/DALib.h>
#include <RendComp/IRenderer.h>
#include <RP9/RenderPipeline.h>
#include <Server/IServer.h>

#include "Config.h"
#include "cmn/EngineCamera.h"
#include "cmn/OpenGL.h"
#include "cmn/ResourceString.h"
#include "cmn/Timing.h"
#include "Interface/ButtonControl.h"
#include "Interface/Colors.h"
#include "Interface/RichTextWin.h"
#include "Interface/StaticControl.h"
#include "Interface/TextControl.h"
#include "Interface/UIScroll.h"
#include "Interface/WinControl.h"
#include "Interface/WinFactory.h"
#include "Interface/WireControls.h"
#include "network/ServerConnect.h"
#include "nn/NN_Inventory.h"
#include "nn/NeuroNet.h"
#include "nn/Player.h"
#include "nn/PlayerStats.h"

/*
 * nn/NN_PlayerInfo.cpp
 *
 * The neural net's player information window: on the left the factions the
 * player has met (visited state bit 0, not the story factions), six at a time
 * under a scroll bar - their names in the reputation's colour (the player's
 * own affiliation blinking), a frame button each and two bars (the hostile
 * one dimmed from the right by the reputation below 0, the friendly one by
 * the reputation above 0); on the right the player's statistics (13 lines,
 * two hidden in multiplayer), or a faction's infocard when its frame is
 * pressed. The server's REQUEST_PLAYER_STATS answer (PlayerInfo_SetStats)
 * fills it; while the window is open it asks for them once a second.
 */

class NN_PlayerInfo;

namespace
{
	// The open window (nullptr: none).
	NN_PlayerInfo* playerInfo = nullptr;

	const int FACTION_ROWS = 6;
	const int STAT_LINES = 13;

	// The string resources.
	const unsigned int IDS_PLAYER_INFO_TITLE = 0x3A3;
	const unsigned int IDS_FACTIONS_TITLE = 0x632;
	const unsigned int IDS_STATS_TITLE = 0x640;
	const unsigned int IDS_CLOSE_INFOCARD_TOOLTIP = 0x32B;
	const unsigned int IDS_CLOSE_INFOCARD = 0x3A1;
	const unsigned int IDS_FRIENDLY = 0x634;		// a frame's tool tip by the reputation's level
	const unsigned int IDS_NEUTRAL = 0x635;
	const unsigned int IDS_HOSTILE = 0x636;
	const unsigned int IDS_UNLIMITED = 0x3E4;		// the third statistic's 0x7FFFFFFF
	const unsigned int IDS_NONE = 0x620;			// ... and its 0 or less

	// The statistics' headings, top down; GAP is half a line of space.
	const unsigned int GAP = 1;
	const unsigned int STAT_HEADINGS[] =
	{
		0x61D, 0x61E, 0x61F, GAP, 0x64B, 0x641, 0x646, 0x647, 0x648, 0x649, GAP, 0x64A, 0x64C, 0x64D, 0x64E
	};

	// The statistics' lines (values[]).
	enum
	{
		STAT_0,						// PlayerStats::rank
		STAT_1,						// worth (hidden in multiplayer)
		STAT_2,						// moneyToNextRank (hidden in multiplayer)
		STAT_3,						// missionsCompleted
		STAT_KILLS,					// the ships killed
		STAT_TIME,					// the time played
		STAT_6,						// systemsVisited
		STAT_7,						// basesVisited
		STAT_8,						// holesVisited
		STAT_KILLED_OTHERS,
		STAT_KILLED_FREIGHTERS,
		STAT_KILLED_TRANSPORTS,
		STAT_KILLED_CAPITALS
	};

	// A faction listed and the player's reputation with it.
	struct PlayerInfoFaction
	{
		unsigned int faction;
		float reputation;
	};

	// The player's affiliation (-1: none, or single player).
	unsigned int GetAffiliation()
	{
		unsigned int affiliation = ~0u;
		if (!SinglePlayer())
		{
			int rep = Player_GetReputation();
			Reputation::Vibe::GetAffiliation(rep, affiliation, false);
		}
		return affiliation;
	}

	// The part of a bar between the edge and the end darkened: drawn over the
	// depth buffer, then the bar drawn where it was not.
	void DimBar(StaticControl* bar, float edge, float end)
	{
		const Vector& size = bar->size;
		DALib::Pipeline->set_render_state(D3DRS_ZENABLE, TRUE);
		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_ALWAYS);
		DALib::Pipeline->set_render_state(D3DRS_ZWRITEENABLE, TRUE);

		Transform world(bar->transform, bar->transform.translation + bar->offset);
		glWorldTransform(nullptr, world);
		glDisable(GL_TEXTURE_2D);
		glEnable(GL_BLEND);
		glBlendFunc(GL_ONE, D3DBLEND_INVSRCCOLOR);
		glColor4ub(0, 0, 0, 10);
		glBegin(GL_QUADS);
		glVertex3f(edge, size.y, 0.001f);
		glVertex3f(edge, -size.y, 0.001f);
		glVertex3f(end, -size.y, 0.001f);
		glVertex3f(end, size.y, 0.001f);
		glEnd();

		DALib::Pipeline->set_render_state(D3DRS_ZFUNC, D3DCMP_LESSEQUAL);
		DALib::Renderer->render_instance(&interfaceCamera, bar->object.get_instance(), 1.0f, 0, nullptr, nullptr);
	}
}

class NN_PlayerInfo : public WinControl
{
public:
	// The Liberty Police marked as met; the window kept as the open one.
	NN_PlayerInfo();
	~NN_PlayerInfo() override;

	// The model, the titles, the infocard (hidden), the factions' rows, the
	// scroll bar and the statistics' lines.
	bool setup(Win3D* parent, MsgArg param) override;
	// The factions' rows, the bars dimmed by the reputations; the stats asked
	// for once a second.
	void draw() override;
	// WIN_COMMAND_HIDE (the neural net closed): unlinked and destroyed.
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;
	// The scroll bar, the close buttons, a faction's frame.
	int handle_message(unsigned int message, MsgArg arg1, MsgArg arg2) override;

	// The factions by the reputation (the lowest first), the player's
	// affiliation last.
	void sort();
	// The stats shown, the factions met listed and sorted.
	void set_stats(const PlayerStats& stats);
	// A faction's infocard shown instead of the statistics (nothing if it has
	// none).
	void show_infocard(int index);

	ButtonControl* closeButton;
	TextControl* title;						// the statistics' or the faction's
	WireButtonControl* frames[FACTION_ROWS];
	TextControl* names[FACTION_ROWS];
	StaticControl* unfriendlyBars[FACTION_ROWS];
	StaticControl* friendlyBars[FACTION_ROWS];
	UIScroll* scrollBar;
	TextControl* values[STAT_LINES];		// the statistics
	TextControl* headings[STAT_LINES];
	RichTextWin* infocard;
	WireButtonControl* closeInfocardButton;
	TextControl* closeInfocardText;
	std::vector<PlayerInfoFaction> factions;
	int count;								// the factions'
	int first;								// the first shown (the scroll bar's)
	float timer;							// the stats are asked for when it passes 1 s
};

namespace
{
	WINFACTORY<NN_PlayerInfo> factory("NN_PlayerInfo");

	// A number as the text of a statistic.
	void SetNumber(TextControl* control, int value)
	{
		swprintf(NeuroNet_Text(), neuroNetBufferSize, L"%d", value);
		control->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);
	}
}

NN_PlayerInfo::NN_PlayerInfo()
{
	first = 0;
	unsigned int police = Reputation::get_id(TString<16>("li_p_grp"));
	Player_SetVisitedState(police, VISITED_SEEN | VISITED_FACTION, true);
	playerInfo = this;
}

NN_PlayerInfo::~NN_PlayerInfo()
{
	playerInfo = nullptr;
}

bool NN_PlayerInfo::setup(Win3D* parent, MsgArg param)
{
	char name[256];

	set_model("Interface\\NeuroNet\\Inventory\\CHAR_infowindow.cmp", nullptr);
	size.set(&object);
	closeButton = create_button_control("PlayerInfoCloseButton", "Interface\\NeuroNet\\Inventory\\x.3db", nullptr,
		"ui_select_item", nullptr, Vector(0.405f, 0.239f, 0.0f), nullptr, Vector(0.018f, 0.018f, 0.0f), false, false,
		false, false, IDS_CLOSE, 0, 0);
	create_text("PlayerInfoMainTitle", "PageHeader", Vector(-0.418f, 0.257f, 0.0f), nullptr, 0.839f, 0.03f, 1.65f,
		IDS_PLAYER_INFO_TITLE, TextBox::ALIGN_CENTER, 0, true);
	create_text("PlayerInfoTitle", "SubHeader", Vector(-0.405f, 0.21f, 0.0f), nullptr, 0.35f, 0.03f, 1.65f,
		IDS_FACTIONS_TITLE, TextBox::ALIGN_CENTER, 0, true);
	title = create_text("PlayerStatsTitle", "SubHeader", Vector(0.009f, 0.21f, 0.0f), nullptr, 0.355f, 0.03f, 1.65f,
		IDS_STATS_TITLE, TextBox::ALIGN_CENTER, 0, true);
	infocard = create_rich_text("FactionInfoCard", 0.384f, 0.34f, Vector(0.01f, 0.172f, 0.0f), true);
	infocard->visible = false;
	closeInfocardButton = create_button("NavMapCloseInfocardButton", "ui_select_item", Vector(0.2f, -0.21f, 0.0f),
		Vector(0.133f, 0.026f, 0.0f), false, false, IDS_CLOSE_INFOCARD_TOOLTIP, 0, 0);
	closeInfocardText = create_text("NavMapCloseInfocardText", "ButtonText", Vector(0.07f, -0.19f, 0.0f), nullptr,
		0.262f, 0.03f, 1.9f, IDS_CLOSE_INFOCARD, TextBox::ALIGN_CENTER, 0, true);
	closeInfocardButton->hide();
	closeInfocardText->hide();

	// The factions' rows, 0.068 apart; the bars in a third of the frame's
	// colour.
	RGBA barColor = colorLightBlueAlpha;
	barColor.a = barColor.a / 3;
	for (int i = 0; i < FACTION_ROWS; i++)
	{
		float row = -0.01f - i * 0.068f;
		sprintf(name, "PlayerInfoFactionFrame%d", i);
		frames[i] = create_button(name, "ui_item_select", Vector(-0.231f, 0.149f + row, 0.0f),
			Vector(0.173f, 0.034f, 0.0f), false, false, 0, 0, 0);
		sprintf(name, "PlayerInfoFactionName%d", i);
		names[i] = create_text(name, "ItemName", Vector(-0.22500001f, 0.16f + row, 0.0f), nullptr, 0.358f, 0.04f, 1.5f,
			0, TextBox::ALIGN_CENTER, 0, false);

		float barY = 0.134f + row;
		sprintf(name, "PlayerInfoUnfriendlyBar%d", i);
		unfriendlyBars[i] = create_static(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandienthate.3db",
			Vector(-0.292f, barY, 0.0f), nullptr, Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false, false,
			true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
		unfriendlyBars[i]->handle_message(STATIC_SET_COLORS, reinterpret_cast<MsgArg>(&barColor),
			reinterpret_cast<MsgArg>(&barColor));
		sprintf(name, "PlayerInfofriendlyBar%d", i);
		friendlyBars[i] = create_static(name, "Interface\\NeuroNet\\Inventory\\PSTAT_grandientlove.3db",
			Vector(-0.17040001f, barY, 0.0f), nullptr, Vector(0.061f, 0.014f, 0.0f), false, false, true, false, false,
			false, true, 0, 0, false, Vector(0.0f, 0.0f, 0.0f));
		friendlyBars[i]->handle_message(STATIC_SET_COLORS, reinterpret_cast<MsgArg>(&barColor),
			reinterpret_cast<MsgArg>(&barColor));
	}

	scrollBar = create_scroll("PlayerInfoScroll", Vector(-0.045f, 0.176f, 0.0f), 0.019f, 0.412f, 0, 5, 6, false);

	// The statistics' lines; the second and third (their space too) hidden
	// in multiplayer.
	int line = 0;
	float y = 0.0f;
	for (int j = 0; j < static_cast<int>(sizeof(STAT_HEADINGS) / sizeof(STAT_HEADINGS[0])); j++)
	{
		if (STAT_HEADINGS[j] == GAP)
		{
			y += 0.015f;
			continue;
		}

		float top = 0.19f - y - 0.03f;
		sprintf(name, "PlayerInfoHeading%d", line);
		TextControl* heading = create_text(name, "ItemName", Vector(0.19f, top, 0.0f), nullptr, 0.358f, 0.04f, 1.5f,
			STAT_HEADINGS[j], TextBox::ALIGN_NEAR, 0, false);
		headings[line] = heading;
		sprintf(name, "PlayerInfoStat%d", line);
		values[line] = create_text(name, "ItemName", Vector(0.38f, top, 0.0f), nullptr, 0.188f, 0.04f, 1.5f, 0,
			TextBox::ALIGN_NEAR, 0, false);
		if (!SinglePlayer() && (line == STAT_1 || line == STAT_2))
		{
			heading->hide();
			values[line]->hide();
		}
		else
			y += 0.03f;
		line++;
	}

	count = 0;
	scrollBar->handle_message(SCROLL_SET_RANGE, 0, static_cast<unsigned int>(-1));
	set_offset(Vector(0.0f, 0.0f, 0.0f));
	move_to(transform.translation);
	timer = 1.0f;
	return WinControl::setup(parent, param);
}

bool NN_PlayerInfo::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == WIN_COMMAND_HIDE)
	{
		Win3D_SetParent(this, nullptr);
		Win3D_Destroy(this);
		return true;
	}
	return WinControl::handle_command(command, arg1, arg2);
}

int NN_PlayerInfo::handle_message(unsigned int message, MsgArg arg1, MsgArg arg2)
{
	switch (message)
	{
	case SCROLL_CHANGED:
		if (arg1 == reinterpret_cast<MsgArg>(scrollBar))
		{
			first = static_cast<int>(arg2);
			return 1;
		}
		break;

	case WIN_CLICKED:
		if (arg1 == reinterpret_cast<MsgArg>(closeButton))
		{
			NeuroNet_CloseWindow();
			return 1;
		}
		if (arg1 == reinterpret_cast<MsgArg>(closeInfocardButton))
		{
			// The statistics again.
			infocard->visible = false;
			closeInfocardButton->hide();
			closeInfocardText->hide();
			for (int i = 0; i < STAT_LINES; i++)
			{
				if (SinglePlayer() || (i != STAT_1 && i != STAT_2))
				{
					values[i]->show();
					headings[i]->show();
				}
			}
			title->set_text_resource(IDS_STATS_TITLE);
			return 1;
		}
		for (int i = 0; i < FACTION_ROWS; i++)
		{
			if (arg1 == reinterpret_cast<MsgArg>(frames[i]))
			{
				show_infocard(first + i);
				return 1;
			}
		}
		break;
	}
	return 0;
}

void NN_PlayerInfo::draw()
{
	if (!GetConfigOption(CONFIG_HUD))
		return;

	unsigned int affiliation = GetAffiliation();
	for (int i = 0; i < FACTION_ROWS; i++)
	{
		if (first + i >= count)
		{
			names[i]->hide();
			frames[i]->hide();
			unfriendlyBars[i]->hide();
			friendlyBars[i]->hide();
			continue;
		}

		names[i]->show();
		frames[i]->show();
		unfriendlyBars[i]->show();
		friendlyBars[i]->show();
		const PlayerInfoFaction& faction = factions[first + i];
		names[i]->set_text_resource(Reputation::get_name(faction.faction));
		RGBA color = NeuroNet_GetReputationColor(faction.reputation);
		if (affiliation == faction.faction)
			color = BlinkColor(color);
		names[i]->handle_message(WIN_SET_COLOR, reinterpret_cast<MsgArg>(&color), 1);

		int level = NeuroNet_GetReputationLevel(faction.reputation);
		unsigned int ids = IDS_NEUTRAL;
		if (level == 4)
			ids = IDS_FRIENDLY;
		else if (level == 0)
			ids = IDS_HOSTILE;
		frames[i]->handle_message(WIN_SET_TOOLTIP, ids, 0);
	}

	WireControls_ShareSides(frames, FACTION_ROWS);
	WinControl::draw();

	// A hostile reputation dims the hostile bar from its right end, a
	// friendly one the friendly bar from its left end.
	for (int i = 0; i < FACTION_ROWS && first + i < count; i++)
	{
		const PlayerInfoFaction& faction = factions[first + i];
		if (faction.reputation < 0.0f)
		{
			StaticControl* bar = unfriendlyBars[i];
			float x = bar->size.x - (bar->size.x + bar->size.x) * -faction.reputation;
			DimBar(bar, x, -bar->size.x);
		}
		else
		{
			StaticControl* bar = friendlyBars[i];
			float x = bar->size.x - (bar->size.x + bar->size.x) * faction.reputation;
			DimBar(bar, -x, bar->size.x);
		}
	}

	timer += static_cast<float>(Timing_GetDelta());
	if (timer > 1.0f)
	{
		timer -= 1.0f;
		g_pServer->RequestPlayerStats(clientID);
	}
}

void NN_PlayerInfo::sort()
{
	unsigned int affiliation = GetAffiliation();
	auto key = [affiliation](const PlayerInfoFaction& faction)
	{
		return faction.faction == affiliation ? faction.reputation + 10.0f : faction.reputation;
	};
	std::stable_sort(factions.begin(), factions.end(),
		[&key](const PlayerInfoFaction& a, const PlayerInfoFaction& b) { return key(a) < key(b); });
}

void NN_PlayerInfo::set_stats(const PlayerStats& stats)
{
	SetNumber(values[STAT_6], stats.systemsVisited);
	SetNumber(values[STAT_7], stats.basesVisited);
	SetNumber(values[STAT_8], stats.holesVisited);
	int time = static_cast<int>(stats.timePlayed);
	swprintf(NeuroNet_Text(), neuroNetBufferSize, L"%.02d:%.02d:%.02d", time / 60 / 60, time / 60 % 60, time % 60);
	values[STAT_TIME]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);

	// The ships killed by their kind.
	int others = 0;
	int freighters = 0;
	int transports = 0;
	int capitals = 0;
	for (const ShipTypeKills& kill : stats.kills)
	{
		const Archetype::Ship* ship = Archetype::GetShip(kill.type);
		if (ship == nullptr)
			continue;
		if (ship->type & OBJ_FREIGHTER)
			freighters += kill.count;
		else if (ship->type & OBJ_TRANSPORT)
			transports += kill.count;
		else if (ship->type & (OBJ_CRUISER | OBJ_CAPITAL))
			capitals += kill.count;
		else
			others += kill.count;
	}
	SetNumber(values[STAT_KILLED_OTHERS], others);
	SetNumber(values[STAT_KILLED_FREIGHTERS], freighters);
	SetNumber(values[STAT_KILLED_TRANSPORTS], transports);
	SetNumber(values[STAT_KILLED_CAPITALS], capitals);
	SetNumber(values[STAT_KILLS], capitals + transports + freighters + others);
	SetNumber(values[STAT_3], stats.missionsCompleted);
	SetNumber(values[STAT_0], stats.rank);
	values[STAT_1]->handle_message(TEXT_SET_TEXT,
		reinterpret_cast<MsgArg>(FormatNumber(NeuroNet_Text(), stats.worth, -1)), 0);
	if (stats.moneyToNextRank == 0x7FFFFFFF)
		LoadResourceString(resourceModule, IDS_UNLIMITED, NeuroNet_Text(), neuroNetBufferSize);
	else if (stats.moneyToNextRank > 0)
		FormatNumber(NeuroNet_Text(), stats.moneyToNextRank, -1);
	else
		LoadResourceString(resourceModule, IDS_NONE, NeuroNet_Text(), neuroNetBufferSize);
	values[STAT_2]->handle_message(TEXT_SET_TEXT, reinterpret_cast<MsgArg>(NeuroNet_Text()), 0);

	// The factions met, not the story factions.
	factions.clear();
	count = 0;
	for (const FLPACKET_REPRELATION& feeling : stats.feelings)
	{
		unsigned char state;
		if (Player_GetVisitedState(feeling.group, state) && (state & VISITED_SEEN) &&
			!Reputation::IsStoryFaction(feeling.group))
		{
			factions.push_back({ feeling.group, feeling.feeling });
			count++;
		}
	}
	sort();
	scrollBar->handle_message(SCROLL_SET_RANGE, 0, count - 1);
}

void NN_PlayerInfo::show_infocard(int index)
{
	if (factions.empty())
		return;
	const PlayerInfoFaction& faction = factions[index];
	unsigned int ids = Reputation::get_info_card(faction.faction);
	if (ids == 0)
		return;

	title->set_text_resource(Reputation::get_name(faction.faction));
	for (int i = 0; i < STAT_LINES; i++)
	{
		values[i]->hide();
		headings[i]->hide();
	}
	infocard->visible = true;
	closeInfocardButton->show();
	closeInfocardText->show();

	RenderDisplayList list;
	list.nodes.push_back(StyleNode(RICHTEXT_TEXT_STYLE));
	RichText_ReadInfocard(ids, list);
	infocard->clear();
	infocard->append(list);
	infocard->set_scroll(0, 0);
}

void PlayerInfo_SetStats(const PlayerStats& stats)
{
	if (playerInfo != nullptr)
		playerInfo->set_stats(stats);
	else
		NN_Inventory_SetDealerReputation(stats.feelings);
}
