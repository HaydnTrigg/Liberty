#pragma once

#ifndef BASESCRIPTS_H
#define BASESCRIPTS_H

#include <list>

#include <Common/CharacterDescriptions.h>

#include "MissionBases.h"

/*
 * BaseScripts.h
 *
 * The scripts of the characters standing in the bases' bars: what a
 * character says when a player walks up to him (greeting, rumors, the offer
 * of his bribe, knowledge or mission, the bartender's news), built as a
 * pub::GF character behaviour of the generic script segments of
 * scripts\gcs\genericScripts.ini. GenericScripts.cpp reads the segments and
 * picks the scripts, CharacterScripts.cpp and MissionScripts.cpp build the
 * behaviours.
 */

class MPlayer;

// The script segments (the index of GenericScripts.cpp's segment table; the
// names are its "set_segment" names).
enum ScriptSegmentId
{
	SEGMENT_FIDGET = 0,
	SEGMENT_A01aG, SEGMENT_A02aG, SEGMENT_A02cG, SEGMENT_A02dG, SEGMENT_A02eB, SEGMENT_A03aG, SEGMENT_A04aG,
	SEGMENT_C01aR, SEGMENT_D01aN, SEGMENT_D01bG, SEGMENT_D01cG, SEGMENT_D01dG, SEGMENT_D01fG, SEGMENT_D01fGm,
	SEGMENT_D01hG, SEGMENT_D01kG, SEGMENT_D01kGm, SEGMENT_D02aP, SEGMENT_D02aPm, SEGMENT_D02bP, SEGMENT_D02dP,
	SEGMENT_D02eP, SEGMENT_D03aN, SEGMENT_D04aG, SEGMENT_D04bB, SEGMENT_D05aP, SEGMENT_D05bP, SEGMENT_D06aG,
	SEGMENT_D07aG, SEGMENT_D07bG, SEGMENT_F01aB, SEGMENT_F01bB, SEGMENT_F01dG, SEGMENT_F01eG, SEGMENT_F01fG,
	SEGMENT_F01jG, SEGMENT_F02aP, SEGMENT_F03aR, SEGMENT_F03bR, SEGMENT_F03cR, SEGMENT_F03dR, SEGMENT_F04aG,
	SEGMENT_F04dG, SEGMENT_F04fG, SEGMENT_F04gP, SEGMENT_F05aG, SEGMENT_F05bG, SEGMENT_F05cG, SEGMENT_F06aP,
	SEGMENT_F07aP, SEGMENT_F07bP, SEGMENT_F07cP, SEGMENT_F08dR, SEGMENT_F08bR, SEGMENT_F08cR, SEGMENT_F09bP,
	SEGMENT_F10aR, SEGMENT_F10bR, SEGMENT_F10bRm, SEGMENT_W01cG, SEGMENT_W01bB, SEGMENT_W02aF, SEGMENT_W03bB,
	SEGMENT_W04bP, SEGMENT_W04cP,

	// The number of segments; an unknown segment name gives it.
	SCRIPT_SEGMENT_COUNT
};

// A random script of a segment for a character (gender 1 male, as
// pub::GF::GetCostumeSkeletonGender gives it; posture 0 standing, as
// pub::GF::GetCharacterPlacementPosture gives it) that the voice may say;
// null when there is none.
const char* GetGenericScript(int segment, int gender, unsigned long posture, unsigned int voice);

// The fidget script (segment 0) of a character.
const char* GetPosture(int gender, unsigned long posture);

// Adds a script line to a behaviour; a missing or empty script adds nothing.
inline void AddScriptString(CharacterBehaviorDescription& desc, const char* script, int type)
{
	if (script != nullptr && *script != 0)
	{
		desc.add_string(script, type);
	}
}

// A random script of a segment for the character, added when there is one.
void AddScript(CharacterBehaviorDescription& desc, int segment, const Character& character, unsigned long posture,
	int type);

// The lines of a mission offer.
void AddMissionScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture,
	MPlayer* player);

// Gives a character standing at a placement its script behaviour.
void StartCharacterScript(std::list<Character>::iterator character);

#endif // BASESCRIPTS_H
