#include "GCS/GcsInternal.h"

/*
 * DockLines.cpp
 *
 * The lines around docking: a ship's dock request and the station's answers,
 * the jump gate and trade lane lines of a group's leader, the station's good
 * bye at a launch, a patrol's dock hail and the hailed ship's answers (its id,
 * where it comes from and goes to), and the route lines of traders and
 * patrols.
 */

// ---- Dock requests ------------------------------------------------------

GcsDockRequest::GcsDockRequest(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 10);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_to"));
	add_line(GetDestinationLine(receiver));
	add_line(GetLineVariant("gcs_dockrequest_request", "+", voice));
	add_line(DockTypeLine(dock_type, "-"));
}

GcsDockHostile::GcsDockHostile(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant("gcs_dockrequest_responsehostile", "-", voice));
}

// Docking at a planet, or at the docking ring / berth 'number' (0 based):
// numbers up to 20 have a voice line of their own, larger ones are said
// digit by digit (as shipped only the first two digits).
GcsDockGranted::GcsDockGranted(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type, int number)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		return;
	}

	if (dock_type == TERMINAL_RING)
	{
		BeginLine(*this, 6);
		add_line(GetLineVariant("gcs_misc_ack", "-", voice));
		lines.push_back(pub::GetNicknameId("gcs_dockrequest_yourrequest+"));
		lines.push_back(pub::GetNicknameId("gcs_dockrequest_toland"));
		add_line(GetLineVariant("gcs_dockrequest_granted", "-", voice));
		add_line(GetLineVariant("gcs_dockrequest_proceed", "+", voice));
		lines.push_back(pub::GetNicknameId("gcs_dockrequest_toland-"));
		return;
	}

	BeginLine(*this, number <= 20 ? 7 : 8);
	add_line(GetLineVariant("gcs_misc_ack", "-", voice));
	lines.push_back(pub::GetNicknameId("gcs_dockrequest_yourrequest+"));
	add_line(DockTypeLine(dock_type, ""));
	add_line(GetLineVariant("gcs_dockrequest_granted", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_proceed", "+", voice));
	add_line(DockTypeLine(dock_type, "_number"));

	if (number <= 20)
	{
		add_line(NumberText(number + 1, "-"));
	}
	else
	{
		std::vector<TString<64>> digits;
		GetNumberLines(number + 1, "-", digits);
		add_line(digits[0]);
		add_line(digits[1]);
	}
}

GcsDockStandby::GcsDockStandby(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);
	add_line(GetLineVariant("gcs_misc_ack", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_standby", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_delayedreason", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_willbecleared", "-", voice));
}

GcsDockDenied::GcsDockDenied(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 5);
	add_line(GetLineVariant("gcs_misc_ack", "-", voice));
	lines.push_back(pub::GetNicknameId("gcs_dockrequest_yourrequest+"));
	add_line(DockTypeLine(dock_type, ""));
	add_line(GetLineVariant("gcs_dockrequest_denied", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_nofit", "-", voice));
}

GcsDockCleared::GcsDockCleared(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(receiver);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 7);
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	add_line(GetLineVariant("gcs_dockrequest_nowcleared", "+", voice));
	add_line(DockTypeLine(dock_type, "-"));
}

// ---- Jump gates and trade lanes -----------------------------------------

GcsJumpGateOpen::GcsJumpGateOpen(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int destination)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 3);
	add_line(GetLineVariant("gcs_dockrequest_jumpgateopen", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_goingto", "+", voice));
	add_line(GetSystemLine(destination));
}

GcsJumpGateDelayed::GcsJumpGateDelayed(SystemInfo* sys, unsigned int from, unsigned int to, unsigned int destination)
	: GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_dockrequest_jumpgatedelayed", "-", voice));
	add_line(GetSystemLine(destination));
}

GcsJumpGateReady::GcsJumpGateReady(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant("gcs_dockrequest_jumpgateopenafterdelay", "-", voice));
}

GcsTradeLaneStart::GcsTradeLaneStart(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant("gcs_dockrequest_tradelanestart", "-", voice));
}

GcsTradeLaneStop::GcsTradeLaneStop(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCKER))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant("gcs_dockrequest_thisourstop", "-", voice));
	add_line(GetLineVariant("gcs_dockrequest_thankshelp", "-", voice));
}

// ---- Launch -------------------------------------------------------------

GcsDockLaunch::GcsDockLaunch(SystemInfo* sys, unsigned int from, unsigned int to, int dock_type) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(receiver);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_DOCKREQUEST_DOCK))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 9);
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetDestinationLine(sender));
	add_line(DockClearLine(dock_type, voice));
	add_line(GetLineVariant("gcs_misc_wellwish", "-", voice));
}

// ---- The dock hail ------------------------------------------------------

GcsDockHail::GcsDockHail(SystemInfo* sys, unsigned int from, unsigned int to, float attitude) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(receiver);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_HAIL_DOCK))
	{
		system = nullptr;
		return;
	}

	if (attitude > REP_HOSTILE)
	{
		switch (RandomIndex(2))
		{
		case 0:
			BeginLine(*this, 6);
			lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
			add_line(GetDestinationLine(sender));
			lines.push_back(pub::GetNicknameId("gcs_misc_to"));
			add_line(GetShipLine(npc));
			add_line(GetCallSignLine(CALLSIGN_KIND, npc, nullptr));
			add_line(GetLineVariant("gcs_dockhail_dock_idreq", "-", voice));
			break;

		case 1:
			BeginLine(*this, 7);
			lines.push_back(pub::GetNicknameId("gcs_dockhail_dock_incoming+"));
			add_line(GetShipLine(npc));
			add_line(GetCallSignLine(CALLSIGN_KIND, npc, nullptr));
			lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
			add_line(GetDestinationLine(sender));
			add_line(GetLineVariant("gcs_dockhail_dock_hailmethod", "-", voice));
			add_line(GetLineVariant("gcs_dockhail_dock_idreq", "-", voice));
			break;
		}
	}
	else
	{
		BeginLine(*this, 4);
		lines.push_back(pub::GetNicknameId("gcs_dockhail_dock_incoming+"));
		add_line(GetShipLine(npc));
		add_line(GetCallSignLine(CALLSIGN_KIND, npc, nullptr));
		add_line(GetLineVariant("gcs_dhail_nopermission", "-", voice));
	}
}

GcsDockHailReceived::GcsDockHailReceived(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(receiver);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_HAIL_DOCK))
	{
		system = nullptr;
		return;
	}

	BeginLine(*this, 5);
	add_line(GetLineVariant("gcs_dockhail_dock_transreceived", "+", voice));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
	add_line(GetLineVariant("gcs_dockhail_dock_whereheaded", "+", voice));
}

GcsDockHailAnswer::GcsDockHailAnswer(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	if (npc == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 5);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, "-"));
	add_line(GetLineVariant("gcs_dockhail_hailee_datasubmit", "-", voice));
}

GcsDockHailAngry::GcsDockHailAngry(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	if (!UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 1);
	add_line(GetLineVariant("gcs_dhail_angry_response", "-", voice));
}

// ---- Routes -------------------------------------------------------------

GcsGoingTo::GcsGoingTo(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant(NumberLine("gcs_misc_goingto", InGroup(npc), ""), "+", voice));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(destination));
}

GcsPatrolHome::GcsPatrolHome(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant(NumberLine("gcs_patrol_idhome", InGroup(npc), ""), "+", voice));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(home));
}

GcsPatrolWaypoints::GcsPatrolWaypoints(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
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

	BeginLine(*this, 3);
	if (InGroup(npc))
	{
		lines.push_back(pub::GetNicknameId(count == 1 ? "gcs_patrol_wehaveonly+" : "gcs_patrol_wehave+"));
	}
	else
	{
		lines.push_back(pub::GetNicknameId(count == 1 ? "gcs_patrol_ihaveonly+" : "gcs_patrol_ihave+"));
	}
	add_line(NumberText(count, ""));
	lines.push_back(pub::GetNicknameId(count == 1 ? "gcs_patrol_morewptogo-" : "gcs_patrol_morewpstogo-"));
}

// A trader tells the good it carries, or else the good it wants (without
// either the line is not sent), and its destination.
GcsTradeCargo::GcsTradeCargo(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 4);

	TradeBehavior* trade = static_cast<TradeBehavior*>(npc->get_behavior());
	const unsigned int good = trade->get_good();
	if (good != 0)
	{
		add_line(GetLineVariant(NumberLine("gcs_trade_carrying", InGroup(npc), ""), "+", voice));
		add_line(GetGoodLine(good));
	}
	else
	{
		const unsigned int wanted = trade->get_wanted_good();
		if (wanted == 0)
		{
			system = nullptr;
			return;
		}
		add_line(GetLineVariant(NumberLine("gcs_trade_wanttoget", InGroup(npc), ""), "+", voice));
		add_line(GetGoodLine(wanted));
	}
	lines.push_back(pub::GetNicknameId(good != 0 ? "gcs_misc_to" : "gcs_misc_from"));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(destination));
}

GcsTradeHome::GcsTradeHome(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcShip* npc = sys->find_npc_ship(sender);
	if (npc == nullptr || npc->get_behavior() == nullptr || !UseSenderVoice(*this, VOICE_HAIL_HAILEE))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 2);
	add_line(GetLineVariant(NumberLine("gcs_trade_idhome", InGroup(npc), ""), "+", voice));

	unsigned int home, destination;
	GetRoute(npc, home, destination);
	add_line(GetDestinationLine(home));
}
