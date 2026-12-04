#include "PacketQueue.h"

#include <Network/DAPacket.h>

/*
 * PacketQueue.cpp
 *
 * The packet queues of the local transport. Neither side runs while the
 * other one does (the game's run permissions, IServerImpl::Update), so the
 * queues are not locked.
 */

CPacketQueue::~CPacketQueue()
{
	for (CDAPacket* packet : toClient)
	{
		packet->Release();
	}

	for (CDAPacket* packet : toServer)
	{
		packet->Release();
	}
}

void CPacketQueue::PushToClient(CDAPacket* packet)
{
	toClient.push_back(packet);
}

void CPacketQueue::PushToServer(CDAPacket* packet)
{
	toServer.push_back(packet);
}

CDAPacket* CPacketQueue::PopForClient()
{
	return Pop(toClient);
}

CDAPacket* CPacketQueue::PopForServer()
{
	return Pop(toServer);
}

CDAPacket* CPacketQueue::Pop(std::deque<CDAPacket*>& queue)
{
	if (queue.empty())
	{
		return nullptr;
	}

	CDAPacket* const packet = queue.front();
	queue.pop_front();
	return packet;
}
