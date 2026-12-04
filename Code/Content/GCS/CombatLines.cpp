#include <Common/ObjectType.h>

#include "GCS/GcsInternal.h"

/*
 * CombatLines.cpp
 *
 * The lines of ships and stations in a fight: damage taken and inflicted,
 * kills, a wing leader's orders and announcements and the wingmen's answers,
 * the requests for help, the retreat, a station manning its turrets.
 */

namespace
{
	// A ship screams and complains about its damage with its combat voice; a
	// station (any other sender) with its combat_dock voice.
	bool UseCombatVoice(GcsLine& line)
	{
		unsigned int type = 0;
		pub::SpaceObj::GetVoiceID(line.sender, line.voice);
		const VoiceInfo* info = FindVoiceInfo(line.voice);
		pub::SpaceObj::GetType(line.sender, type);

		const unsigned int flags = (type & OBJ_SHIPS) ? VOICE_COMBAT_LEV_1 : VOICE_COMBAT_DOCK;
		if (info == nullptr || !info->has(flags))
		{
			line.system = nullptr;
			return false;
		}
		return true;
	}
}

// ---- Damage and kills ---------------------------------------------------

GcsCombatDeathSympathy::GcsCombatDeathSympathy(SystemInfo* sys, unsigned int from, unsigned int) : GcsLine(sys, from, 0)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_deathsympathy");
}

GcsCombatScream::GcsCombatScream(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseCombatVoice(*this))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant("gcs_combat_scream", "-", voice));
}

GcsCombatBrag::GcsCombatBrag(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_brag");
}

GcsCombatTakingDamage::GcsCombatTakingDamage(SystemInfo* sys, unsigned int from, unsigned int to, float health)
	: GcsLine(sys, from, to)
{
	if (!UseCombatVoice(*this))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant(health < 0.49 ? "gcs_combat_taking_damage_worst" : "gcs_combat_taking_damage", "-", voice));
}

GcsCombatInflictingDamage::GcsCombatInflictingDamage(SystemInfo* sys, unsigned int from, unsigned int to, float health)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_1))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant(health < 0.33 ? "gcs_combat_inflicting_damage_worst" : "gcs_combat_inflicting_damage", "-",
		voice));
}

GcsCombatInsights::GcsCombatInsights(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_insights");
}

GcsCombatHasInsights::GcsCombatHasInsights(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_hasinsights");
}

// ---- A wing's leader ----------------------------------------------------

GcsCombatTakingLead::GcsCombatTakingLead(SystemInfo* sys, unsigned int from, unsigned int) : GcsLine(sys, from, 0)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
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
	add_line(GetLineVariant("gcs_combat_takinglead", "-", voice));
}

GcsCombatEngage::GcsCombatEngage(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_order_engage");
}

GcsCombatNoEngage::GcsCombatNoEngage(SystemInfo* sys, unsigned int from, unsigned int to, int reason)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_combat_order_noengage", "-", voice));
	lines.push_back(pub::GetNicknameId(reason == 2 ? "gcs_combat_noengagereason_tootough_01-" :
		"gcs_combat_noengagereason_toofar_01-"));
}

GcsCombatEnemySighted::GcsCombatEnemySighted(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_announce_enemysighted");
}

GcsCombatAskEngage::GcsCombatAskEngage(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_2, "gcs_combat_askengage");
}

// 'to' is the target; the line goes to everyone. It is not sent when a part
// of the target's name has no voice line.
GcsCombatEngaging::GcsCombatEngaging(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, 0)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		return;
	}

	NpcDirectives* target = sys->find_ship(to);
	if (target == nullptr)
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	add_line(GetLineVariant("gcs_combat_engaging", "+", voice));
	add_line(GetFactionLine(target));
	if (lines.back() == 0)
	{
		system = nullptr;
		return;
	}

	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, target, nullptr));
	if (lines.back() == 0)
	{
		system = nullptr;
		return;
	}

	add_line(GetCallSignLine(CALLSIGN_WING, target, "-"));
	if (lines.back() == 0)
	{
		system = nullptr;
	}
}

GcsCombatNoEngaging::GcsCombatNoEngaging(SystemInfo* sys, unsigned int from, unsigned int to, int reason)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_combat_noengaging", "+", voice));
	lines.push_back(pub::GetNicknameId(reason == 2 ? "gcs_combat_noengagereason_tootough_01-" :
		"gcs_combat_noengagereason_toofar_01-"));
}

GcsCombatRejoiningForm::GcsCombatRejoiningForm(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_rejoiningform");
}

GcsCombatDisengage::GcsCombatDisengage(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_1))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_combat_order_disengage", "-", voice));
	add_line(GetLineVariant("gcs_combat_announce_allclear", "-", voice));
}

GcsCombatAllClear::GcsCombatAllClear(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_announce_allclear");
}

GcsCombatResumeTrade::GcsCombatResumeTrade(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_3))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 3);
	add_line(GetLineVariant("gcs_combat_resume_trade", "+", voice));
	lines.push_back(pub::GetNicknameId("gcs_misc_to"));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(home));
}

GcsCombatResumePatrol::GcsCombatResumePatrol(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_2, "gcs_combat_resume_patrol");
}

GcsCombatRetreat::GcsCombatRetreat(SystemInfo* sys, unsigned int from, unsigned int to, int reason) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_3))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	add_line(GetLineVariant("gcs_misc_attentionallwingmen", "+", voice));
	add_line(GetLineVariant("gcs_combat_order_retreattowards", "+", voice));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(home));
	add_line(FleeReasonLine(reason, voice));
}

GcsCombatFlee::GcsCombatFlee(SystemInfo* sys, unsigned int from, unsigned int to, int reason) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_combat_announce_flee", "-", voice));
	add_line(FleeReasonLine(reason, voice));
}

GcsCombatFriendlyFire::GcsCombatFriendlyFire(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_announce_ff");
}

GcsCombatDrift::GcsCombatDrift(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_COMBAT_LEV_1, "gcs_combat_announce_combatdrift");
}

GcsAcknowledge::GcsAcknowledge(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_MISC_CHATTER, "gcs_misc_ack");
}

// ---- Help ---------------------------------------------------------------

GcsCombatAskForHelp::GcsCombatAskForHelp(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(receiver);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
	add_line(GetLineVariant("gcs_combat_askforhelp", "-", voice));
}

GcsCombatComingIn::GcsCombatComingIn(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_misc_ack", "-", voice));
	add_line(GetLineVariant(NumberLine("gcs_combat_comingin", InGroup(npc), ""), "-", voice));
}

GcsCombatOfferHelp::GcsCombatOfferHelp(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	NpcDirectives* other = sys->find_ship(receiver);
	if (npc == nullptr || other == nullptr || !UseSenderVoice(*this, VOICE_COMBAT_LEV_2))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 9);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_to"));
	add_line(GetFactionLine(other));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, other, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, other, "-"));
	add_line(GetLineVariant("gcs_combat_offerhelp", "-", voice));
}

// ---- Stations -----------------------------------------------------------

GcsStationAllClear::GcsStationAllClear(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_DOCK))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	add_line(GetLineVariant("gcs_combat_attentionallunits", "-", voice));
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetDestinationLine(sender));
	add_line(GetLineVariant("gcs_combat_announce_allclear", "-", voice));
}

// A station that is no base says nothing (the line has no voice lines and is
// not sent).
GcsStationEngage::GcsStationEngage(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_COMBAT_DOCK))
	{
		return;
	}

	const TString<64> base = GetDestinationLine(sender);
	if (base.len == 0)
	{
		return;
	}

	switch (RandomIndex(2))
	{
	case 0:
		BeginLine(*this, 1);
		add_line(GetLineVariant("gcs_combat_manturrets", "-", voice));
		break;

	case 1:
		BeginLine(*this, 4);
		add_line(GetLineVariant("gcs_combat_attentionallunits", "-", voice));
		lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
		add_line(base);
		add_line(GetLineVariant("gcs_combat_announce_engage", "-", voice));
		break;
	}
}
