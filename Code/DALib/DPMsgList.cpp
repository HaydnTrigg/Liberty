#include "DPMsgList.h"
#include "DPMessage.h"

/*
 * DPMsgList.cpp
 *
 * Thread safe queue of DirectPlay messages.
 */

CDPMsgList::CDPMsgList()
{
	InitializeCriticalSection(&m_cs);
	m_hEvent = CreateEvent(nullptr, TRUE, FALSE, nullptr);
}

CDPMsgList::~CDPMsgList()
{
	DeleteCriticalSection(&m_cs);
	CloseHandle(m_hEvent);

	// As shipped: the messages that are still queued are not deleted.
	m_list.clear();
}

void CDPMsgList::Lock()
{
	EnterCriticalSection(&m_cs);
}

void CDPMsgList::Unlock()
{
	LeaveCriticalSection(&m_cs);
}

void CDPMsgList::Add(CDPMessage* pMsg)
{
	Lock();

	if (m_list.size() == 0)
	{
		SetEvent(m_hEvent);
	}

	m_list.push_back(pMsg);

	Unlock();
}

CDPMessage* CDPMsgList::GetNextMsg()
{
	CDPMessage* pMsg = nullptr;

	Lock();

	if (m_list.size() != 0)
	{
		pMsg = m_list.front();
		m_list.pop_front();

		if (m_list.size() == 0)
		{
			ResetEvent(m_hEvent);
		}
	}

	Unlock();

	return pMsg;
}

CDPMessage* CDPMsgList::PeekNextMsg()
{
	CDPMessage* pMsg = nullptr;

	Lock();

	if (m_list.size() != 0)
	{
		pMsg = m_list.front();
	}

	Unlock();

	return pMsg;
}

void CDPMsgList::ExtractMsgs(unsigned long dpnid, CDPMsgList& dest)
{
	dest.Lock();
	Lock();

	// As shipped: the event stays signalled when this takes the last message
	// out.
	std::list<CDPMessage*>::iterator it = m_list.begin();

	while (it != m_list.end())
	{
		if ((*it)->m_dpnidSender == dpnid)
		{
			dest.Add(*it);
			it = m_list.erase(it);
		}
		else
		{
			++it;
		}
	}

	Unlock();
	dest.Unlock();
}

void CDPMsgList::CopyList(CDPMsgList& src)
{
	src.Lock();
	Lock();

	for (std::list<CDPMessage*>::iterator it = src.m_list.begin(); it != src.m_list.end(); ++it)
	{
		Add(*it);
	}

	src.m_list.clear();
	ResetEvent(src.m_hEvent);

	Unlock();
	src.Unlock();
}

void CDPMsgList::WaitForMsg(unsigned long dwMilliseconds)
{
	WaitForSingleObject(m_hEvent, dwMilliseconds);
}

void CDPMsgList::SetEmptyEvent()
{
	SetEvent(m_hEvent);
}
