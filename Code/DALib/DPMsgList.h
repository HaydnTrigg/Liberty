#pragma once

#ifndef DPMSGLIST_H
#define DPMSGLIST_H

#include <windows.h>

#include <list>

#include "DALib.h"

/*
 * DPMsgList.h
 *
 * Thread safe queue of DirectPlay messages. DirectPlay's worker threads add
 * to it, the thread of the game takes the messages out.
 *
 * The queue does not own the messages: destroying it leaves whatever is
 * still queued alone.
 */

class CDPMessage;

class DALIB_DEC CDPMsgList
{
public:
	CDPMsgList();
	virtual ~CDPMsgList();

	// The lock is recursive; every method below takes it by itself.
	void Lock();
	void Unlock();

	void Add(CDPMessage* pMsg);
	CDPMessage* GetNextMsg();			// removes the first message; NULL when there is none
	CDPMessage* PeekNextMsg();

	// Moves the messages of one sender to the end of 'dest'.
	void ExtractMsgs(unsigned long dpnid, CDPMsgList& dest);

	// Moves everything of 'src' to the end of this list.
	void CopyList(CDPMsgList& src);

	// Waits until the list has messages, at most 'dwMilliseconds'.
	void WaitForMsg(unsigned long dwMilliseconds);

	// Lets a thread that sits in WaitForMsg() go although the list is empty.
	void SetEmptyEvent();

protected:
	std::list<CDPMessage*>	m_list;
	CRITICAL_SECTION		m_cs;
	HANDLE					m_hEvent;	// signalled while the list has messages
};

#endif // DPMSGLIST_H
