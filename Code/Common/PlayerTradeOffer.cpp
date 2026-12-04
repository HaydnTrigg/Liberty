#include <windows.h>

#include "CPlayerTradeOffer.h"
#include "Common.h"

/*
 * PlayerTradeOffer.cpp
 *
 * CPlayerTradeOffer, and the run permission the client and the server of
 * one process pass between them through two named events (manual reset,
 * signalled at first). The shipped game named the events
 * "MicrosoftFreelancerClientCanRunEvent" and
 * "MicrosoftFreelancerServerCanRunEvent".
 */

//-----------------------------------------------------------------------------
// CPlayerTradeOffer
//-----------------------------------------------------------------------------

CPlayerTradeOffer::CPlayerTradeOffer() : sourcePlayer(0), targetPlayer(0), targetOffer(nullptr), money(0), accepted(false)
{
}

CPlayerTradeOffer::~CPlayerTradeOffer()
{
}

EquipDescList& CPlayerTradeOffer::GetList()
{
	return equipment;
}

unsigned long CPlayerTradeOffer::GetMoneyOffered()
{
	return money;
}

unsigned int CPlayerTradeOffer::GetSourcePlayerID()
{
	return sourcePlayer;
}

CPlayerTradeOffer* CPlayerTradeOffer::GetTargetOffer()
{
	return targetOffer;
}

unsigned int CPlayerTradeOffer::GetTargetPlayerID()
{
	return targetPlayer;
}

void CPlayerTradeOffer::SetSourcePlayerID(unsigned int id)
{
	sourcePlayer = id;
}

void CPlayerTradeOffer::SetTargetPlayerID(unsigned int id)
{
	targetPlayer = id;
}

void CPlayerTradeOffer::SetMoneyOffered(unsigned long amount)
{
	money = amount;
}

void CPlayerTradeOffer::SetTargetOffer(CPlayerTradeOffer* offer)
{
	targetOffer = offer;
}

void CPlayerTradeOffer::SetAccepted(bool isAccepted)
{
	accepted = isAccepted;
}

//-----------------------------------------------------------------------------
// Run permission
//-----------------------------------------------------------------------------

namespace
{
	const HANDLE ClientCanRun = CreateEventA(nullptr, TRUE, TRUE, "LibertyClientCanRunEvent");
	const HANDLE ServerCanRun = CreateEventA(nullptr, TRUE, TRUE, "LibertyServerCanRunEvent");
}

// Takes the permission from the server and waits for the client's turn (at
// most 5 seconds, then the client runs anyway).
void WaitForClientRunPermission()
{
	ResetEvent(ServerCanRun);
	if (WaitForSingleObject(ClientCanRun, 5000) == WAIT_TIMEOUT)
	{
		SetEvent(ClientCanRun);
	}
}

// The same for the server (at most half a second).
void WaitForServerRunPermission()
{
	ResetEvent(ClientCanRun);
	if (WaitForSingleObject(ServerCanRun, 500) == WAIT_TIMEOUT)
	{
		SetEvent(ServerCanRun);
	}
}

void GiveClientRunPermission()
{
	SetEvent(ClientCanRun);
}

void GiveServerRunPermission()
{
	SetEvent(ServerCanRun);
}
