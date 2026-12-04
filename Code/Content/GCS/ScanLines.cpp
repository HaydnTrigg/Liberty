#include "GCS/GcsInternal.h"

/*
 * ScanLines.cpp
 *
 * The lines of a cargo scan: the scanner announces it, finds nothing or
 * orders the cargo dropped; the scanned ship refuses or complies; the
 * scanner is angry or happy, or reports the loot destroyed. Each sender
 * needs the scan role of its voice.
 */

GcsScanAnnounce::GcsScanAnnounce(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	NpcDirectives* npc = sys->find_ship(sender);
	NpcDirectives* target = sys->find_ship(receiver);
	if (npc == nullptr || target == nullptr || !UseSenderVoice(*this, VOICE_SCAN))
	{
		system = nullptr;
		return;
	}

	DrawSingleVariant();
	BeginLine(*this, 11);
	lines.push_back(pub::GetNicknameId("gcs_misc_thisis+"));
	add_line(GetFactionLine(npc));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, npc, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, npc, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_to"));
	add_line(GetFactionLine(target));
	add_line(GetCallSignLine(CALLSIGN_DESIGNATION, target, nullptr));
	add_line(GetCallSignLine(CALLSIGN_WING, target, nullptr));
	lines.push_back(pub::GetNicknameId("gcs_misc_dash"));
	add_line(GetCallSignLine(CALLSIGN_NUMBER, target, nullptr));
	add_line(GetLineVariant("gcs_scan_announce", "-", voice));
}

GcsScanNothingFound::GcsScanNothingFound(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_nothingfound");
}

GcsScanOrderDrop::GcsScanOrderDrop(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_orderdrop");
}

GcsScanRefuse::GcsScanRefuse(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_refuse");
}

GcsScanComply::GcsScanComply(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_comply");
}

GcsScanAngry::GcsScanAngry(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_angry");
}

GcsScanHappy::GcsScanHappy(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_happy");
}

GcsScanLootDestroyed::GcsScanLootDestroyed(SystemInfo* sys, unsigned int from, unsigned int to) : GcsLine(sys, from, to)
{
	AddSingleLine(*this, VOICE_SCAN, "gcs_scan_lootdestroyed");
}
