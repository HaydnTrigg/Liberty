#pragma once

#ifndef DPMSGHANDLER_H
#define DPMSGHANDLER_H

#include <windows.h>

#include "DALib.h"
#include "DirectPlay/dplay8.h"

/*
 * DPMsgHandler.h
 *
 * Receiver of the events of one DirectPlay connection. DispatchMsgs() of the
 * client / the server calls it on the thread of the game. The game derives
 * from CDPClient and CDPClientProxy and overrides what it wants to hear of.
 */

class DALIB_DEC IDPMsgHandler
{
public:
	IDPMsgHandler() = default;
	IDPMsgHandler(const IDPMsgHandler&) = default;
	IDPMsgHandler& operator=(const IDPMsgHandler&) = default;

	virtual void OnReceive(unsigned char* pData, unsigned long dwSize)
	{
	}

	// hResult: what the connect attempt came to.
	virtual void OnConnect(long hResult)
	{
	}

	virtual void OnDisconnect()
	{
	}

	// A server answered CDPClient::EnumerateHosts() / EnumerateHost(). The
	// response is only valid during the call.
	virtual void OnAddHost(DPNMSG_ENUM_HOSTS_RESPONSE* pResponse)
	{
	}
};

#endif // DPMSGHANDLER_H
