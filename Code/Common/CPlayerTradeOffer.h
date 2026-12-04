#pragma once

#ifndef CPLAYERTRADEOFFER_H
#define CPLAYERTRADEOFFER_H

#include "Common.h"
#include "EquipDescList.h"

/*
 * CPlayerTradeOffer.h
 *
 * One side of a trade between two players: what the player offers (items
 * and money), whether the player accepted, and the other side's offer. The
 * copy constructor and operator= are the implicit ones.
 */

class COMMON_DEC CPlayerTradeOffer
{
public:
	virtual ~CPlayerTradeOffer();
	CPlayerTradeOffer();

	bool GetAccepted()
	{
		return accepted;
	}

	EquipDescList& GetList();
	unsigned long GetMoneyOffered();
	unsigned int GetSourcePlayerID();
	CPlayerTradeOffer* GetTargetOffer();
	unsigned int GetTargetPlayerID();
	void SetAccepted(bool accepted);
	void SetMoneyOffered(unsigned long money);
	void SetSourcePlayerID(unsigned int id);
	void SetTargetOffer(CPlayerTradeOffer* offer);
	void SetTargetPlayerID(unsigned int id);

	unsigned int sourcePlayer;
	unsigned int targetPlayer;
	CPlayerTradeOffer* targetOffer;			// the other side's offer
	EquipDescList equipment;
	unsigned long money;
	bool accepted;
};

#endif // CPLAYERTRADEOFFER_H
