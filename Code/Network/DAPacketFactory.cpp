#include "DAPacketFactory.h"

#include <stdio.h>

/*
 * DAPacketFactory.cpp
 *
 * The packet factory: the table of the packet classes by type.
 *
 * The shipped GetPacketFactory keeps handing out the factory after the last
 * Release destroyed it; here the factory forgets itself when it is
 * destroyed, so that the next GetPacketFactory makes a new one.
 */

static CDAPacketFactory* factory = nullptr;

CDAPacketFactory* GetPacketFactory()
{
	if (factory == nullptr)
	{
		factory = new CDAPacketFactory;
	}
	return factory;
}

CDAPacketFactory::CDAPacketFactory()
{
}

CDAPacketFactory::~CDAPacketFactory()
{
	if (factory == this)
	{
		factory = nullptr;
	}
}

int CDAPacketFactory::Register(unsigned int type, const char* name, PACKET_CREATE_PROC create)
{
	if (classes.find(type) != classes.end())
	{
		return PACKET_E_ALREADY_REGISTERED;
	}
	classes[type] = PacketClass{create, name};
	return PACKET_OK;
}

int CDAPacketFactory::CreatePacket(unsigned int direction, unsigned int message, CDAPacket** packet)
{
	if (packet == nullptr)
	{
		return PACKET_E_INVALID_ARG;
	}

	// The direction and the message are 16 bit values.
	const auto it = classes.find(MakePacketType(direction & 0xFFFF, message & 0xFFFF));
	if (it == classes.end())
	{
		return PACKET_E_UNKNOWN_TYPE;
	}
	return it->second.create(packet);
}

void CDAPacketFactory::DumpStats(const char* filename)
{
	FILE* file = fopen(filename, "w");
	if (file == nullptr)
	{
		return;
	}

	fprintf(file, "Packet Name,In Count,In Max Size,In Avg Size,In Total Bytes,Exec Time Total,Exec Time Avg,Out Count,Out Max Size,Out Avg Size,Out Total Bytes\n\n");
	for (const auto& [type, packetClass] : classes)
	{
		const PacketStats& stats = CDAPacket::GetPacketStats(type);
		if (stats.outCount != 0 || stats.inCount != 0)
		{
			fprintf(file, "%s,", packetClass.name.c_str());
			fprintf(file, "%u,%u,%u,%u,%f,%f,", stats.inCount, stats.inMaxSize, stats.inAvgSize, stats.inTotalBytes, stats.execTimeTotal, stats.execTimeAvg);
			fprintf(file, "%u,%u,%u,%u", stats.outCount, stats.outMaxSize, stats.outAvgSize, stats.outTotalBytes);
			fprintf(file, "\n");
		}
	}
	fclose(file);
}
