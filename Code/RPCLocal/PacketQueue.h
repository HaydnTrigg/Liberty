#pragma once

#ifndef PACKETQUEUE_H
#define PACKETQUEUE_H

#include <deque>

/*
 * PacketQueue.h
 *
 * The two queues between the client and the server of a single player game.
 * Both live in this process, so a packet is never written into a buffer: the
 * side that sends it puts the object into the queue of the other side, and
 * the other side takes it out and executes it when it runs (IServerImpl::
 * Update for the client, the client's DispatchMsgs for the server).
 *
 * A queue owns the packets in it; the side that takes one out owns it from
 * then on. Packets nobody took out are released with the queue.
 */

class CDAPacket;

class CPacketQueue
{
public:
	CPacketQueue() = default;
	~CPacketQueue();

	CPacketQueue(const CPacketQueue&) = delete;
	CPacketQueue& operator=(const CPacketQueue&) = delete;

	void PushToClient(CDAPacket* packet);
	void PushToServer(CDAPacket* packet);

	// The oldest packet of the queue; null when it is empty.
	CDAPacket* PopForClient();
	CDAPacket* PopForServer();

private:
	static CDAPacket* Pop(std::deque<CDAPacket*>& queue);

	std::deque<CDAPacket*> toServer;
	std::deque<CDAPacket*> toClient;
};

#endif // PACKETQUEUE_H
