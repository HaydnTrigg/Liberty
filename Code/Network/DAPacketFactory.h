#pragma once

#ifndef DAPACKETFACTORY_H
#define DAPACKETFACTORY_H

#include <map>
#include <string>

#include "DAPacket.h"

/*
 * DAPacketFactory.h
 *
 * Creates packets by type. Every packet class is registered with its type,
 * its name and its create function (RegisterCommonPackets,
 * RegisterServerPackets, RegisterClientPackets); the receiving side reads the
 * type word of an incoming packet and asks the factory for the object to
 * unserialize it into, the sending stubs ask it for the packet to fill.
 *
 * There is one factory per module (GetPacketFactory). It starts with the
 * reference GetPacketFactory gives out; the transport that releases it last
 * destroys it, and the next GetPacketFactory makes a new one.
 */

class CDAPacketFactory : public CDARefCount
{
public:
	CDAPacketFactory();
	virtual ~CDAPacketFactory();

	// PACKET_E_ALREADY_REGISTERED if the type has a class already.
	int Register(unsigned int type, const char* name, PACKET_CREATE_PROC create);

	// A new packet of the type MakePacketType(direction, message);
	// PACKET_E_UNKNOWN_TYPE if no class is registered for it.
	int CreatePacket(unsigned int direction, unsigned int message, CDAPacket** packet);

	// Writes the statistics of every type that was sent or received as a
	// table of comma separated values.
	void DumpStats(const char* filename);

private:
	struct PacketClass
	{
		PACKET_CREATE_PROC create;
		std::string name;
	};

	std::map<unsigned int, PacketClass> classes;
};

// The factory of this module (created on first use).
CDAPacketFactory* GetPacketFactory();

// A new packet of the class registered for 'type' (an FLPACKET_ value), for a
// stub to fill; null if the factory has no class for it.
template <class T>
T* NewPacket(CDAPacketFactory* factory, unsigned int type)
{
	CDAPacket* packet = nullptr;
	if (factory->CreatePacket(type >> 16, type & 0xFFFF, &packet) != PACKET_OK)
	{
		return nullptr;
	}
	return static_cast<T*>(packet);
}

// Register the packet classes of the three directions (FLPacketCommon.h,
// FLPacketServer.h, FLPacketClient.h). PACKET_E_INVALID_ARG without a
// factory; a type that is registered already is skipped.
int RegisterCommonPackets(CDAPacketFactory* factory);
int RegisterServerPackets(CDAPacketFactory* factory);
int RegisterClientPackets(CDAPacketFactory* factory);

#endif // DAPACKETFACTORY_H
