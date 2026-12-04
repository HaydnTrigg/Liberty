#include "DPMessage.h"

/*
 * DPMessage.cpp
 *
 * One DirectPlay event.
 */

CDPMessage::CDPMessage()
{
	m_hBuffer = 0;
	m_pData = nullptr;
	m_dwSize = 0;
	m_dpnidSender = 0;
	m_pContext = nullptr;
	m_dwType = DPMSG_RECEIVE;
}

CDPMessage::~CDPMessage()
{
}
