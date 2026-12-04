#include <Common/CharacterDescriptions.h>
#include <Common/FmtStr.h>
#include <Server/pub.h>

#include "BaseScripts.h"
#include "ContentInternal.h"
#include "MissionBases.h"
#include "PlayerClasses.h"

/*
 * MissionScripts.cpp
 *
 * The lines of a character who offers the player a mission: whether the
 * player may take it (the mission's creator decides), how hard it is for
 * him, and the answers he can give.
 */

namespace
{
	// The lines of a mission the player may take; the offer's text is the
	// mission's.
	void AddMissionAcceptScripts(const Character& character, CharacterBehaviorDescription& desc,
		unsigned long posture, MPlayer* player, const MissionOffer* offer)
	{
		const RandomMissionInfo* info = static_cast<const RandomMissionInfo*>(offer->parms);

		if (!pub::SinglePlayer())
		{
			AddScript(desc, SEGMENT_F06aP, character, posture, 0);
		}
		else
		{
			AddScript(desc, SEGMENT_F04gP, character, posture, 0);

			// Too easy, right or too hard for the player.
			const int difficulty = CompareMissionDifficulty(player, info->difficulty);
			if (difficulty < 0)
			{
				AddScript(desc, SEGMENT_F05aG, character, posture, 0);
			}
			else if (difficulty == 0)
			{
				AddScript(desc, SEGMENT_F05bG, character, posture, 0);
			}
			else
			{
				AddScript(desc, SEGMENT_F05cG, character, posture, 0);
			}
		}

		AddScript(desc, SEGMENT_C01aR, character, posture, 1);
		AddScript(desc, SEGMENT_F07aP, character, posture, 2);
		AddScript(desc, SEGMENT_F10aR, character, posture, 2);
		AddScript(desc, SEGMENT_F07cP, character, posture, 3);
		AddScript(desc, pub::SinglePlayer() ? SEGMENT_F10bR : SEGMENT_F10bRm, character, posture, 3);
		AddScript(desc, SEGMENT_F04fG, character, posture, 6);
		desc.text1 = info->text;
	}
}

void AddMissionScripts(const Character& character, CharacterBehaviorDescription& desc, unsigned long posture,
	MPlayer* player)
{
	desc.offerType = 3;
	AddScript(desc, SEGMENT_F01jG, character, posture, 0);

	if (!IsNullID(player->get_mission()))
	{
		// The player has a mission already.
		AddScript(desc, SEGMENT_F04fG, character, posture, 0);
		return;
	}

	const MissionOffer* offer = character.offer.mission;
	FmtStr text;
	int reason;
	if (offer->mission->accept(offer->parms, text, reason))
	{
		AddMissionAcceptScripts(character, desc, posture, player, offer);
		return;
	}

	switch (reason)
	{
	case 1:
		AddScript(desc, SEGMENT_F04dG, character, posture, 0);
		break;
	case 2:
		AddScript(desc, SEGMENT_F04aG, character, posture, 0);
		break;
	}
}
