#include "GCS/GcsInternal.h"

/*
 * TalkLines.cpp
 *
 * The fidget talk of NPC ships near a player (rumours, trade, the state of
 * the wing, the waypoints of a patrol) and what an NPC ship answers when a
 * player hails it.
 */

// ---- Fidget talk --------------------------------------------------------

GcsTradeRumor::GcsTradeRumor(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_FIDGET, "gcs_fidget_traderumor");
}

GcsTalkCargo::GcsTalkCargo(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int good) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_FIDGET))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 3);
	add_line(GetLineVariant("gcs_fidget_trade_ihear", "+", voice));
	add_line(GetGoodLine(good));
	add_line(GetLineVariant("gcs_fidget_talkcargo", "-", voice));
}

GcsTradeSimple::GcsTradeSimple(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_FIDGET, "gcs_fidget_trade_simple");
}

GcsAskStatus::GcsAskStatus(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_FIDGET))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 8);
	add_line(GetLineVariant("gcs_misc_attentionallwingmen", "+", voice));
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	add_line(GetLineVariant("gcs_fidget_whatstatus", "-", voice));
}

GcsSayStatus::GcsSayStatus(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_FIDGET))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 6);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	add_line(HealthLine(npc->get_id(), voice));
}

GcsPatrolRumor::GcsPatrolRumor(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_FIDGET, "gcs_fidget_patrolrumor");
}

GcsFidgetPatrol::GcsFidgetPatrol(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_FIDGET, "gcs_fidget_patrolsimple");
}

GcsWaypointQuery::GcsWaypointQuery(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_FIDGET))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 7);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	add_line(GetLineVariant("gcs_fidget_patrol_wpremainquery", "-", voice));
}

// As shipped the answer always says "we", alone or in a group, unless the
// patrol is finished.
GcsWaypointAnswer::GcsWaypointAnswer(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_FIDGET))
	{
		system = nullptr;
		return;
	}

	const int count = GetWaypointsLeft(npc);
	if (count == 0)
	{
		BeginLine(*this, 1);
		add_line(GetLineVariant(NumberLine("gcs_patrol_finished", InGroup(npc), ""), "-", voice));
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 3);
	lines.push_back(pub::GetNicknameId(count == 1 ? "gcs_patrol_wehaveonly+" : "gcs_patrol_wehave+"));
	add_line(NumberText(count, ""));
	lines.push_back(pub::GetNicknameId(count == 1 ? "gcs_patrol_morewptogo-" : "gcs_patrol_morewpstogo-"));
}

// ---- Answers to a player's hail -----------------------------------------

GcsHailBlowoff::GcsHailBlowoff(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_HAIL_HAILEE, "gcs_phail_blowoff");
}

GcsHailCombatBlowoff::GcsHailCombatBlowoff(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_HAIL_HAILEE, "gcs_phail_combatblowoff");
}

GcsThisIs::GcsThisIs(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
}
