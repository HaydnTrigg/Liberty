#include "DAPacket.h"

#include <wchar.h>

#include <map>

#include <Common/FmtStr.h>

/*
 * DAPacket.cpp
 *
 * The reference counted root, the packet base class with the stream helpers
 * the packet classes are written with, and the transfer statistics.
 *
 * The type word is written without a test in the shipped code (the
 * transports' buffers are kilobytes); here it is a checked write like any
 * other.
 */

// The number of bytes the type word in front of a packet takes. UnSerialize
// does not see it, but the statistics count it.
static constexpr unsigned int PACKET_HEADER_SIZE = 2;

//--------------------------------------------------------------------------//
// CDARefCount
//--------------------------------------------------------------------------//

CDARefCount::~CDARefCount()
{
}

unsigned int CDARefCount::AddRef()
{
	return refCount++;
}

unsigned int CDARefCount::Release()
{
	if (refCount > 0)
	{
		refCount--;
		if (refCount == 0)
		{
			delete this;
			return 0;
		}
	}
	return refCount;
}

//--------------------------------------------------------------------------//
// CDAPacket
//--------------------------------------------------------------------------//

CDAPacket::~CDAPacket()
{
}

int CDAPacket::Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written)
{
	if (!BeginWrite(*buffer, maxSize))
	{
		return PACKET_E_WRITE;
	}
	return EndWrite(written);
}

int CDAPacket::UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read)
{
	BeginRead(buffer, maxSize);
	return EndRead(read);
}

PacketStats& CDAPacket::GetPacketStats(unsigned int type)
{
	static std::map<unsigned int, PacketStats> packetStats;
	return packetStats[type];
}

bool CDAPacket::Claim(unsigned int count, int code)
{
	if (stream.error != PACKET_OK)
	{
		return false;
	}
	if (static_cast<uint64_t>(stream.size) + count > stream.maxSize)
	{
		stream.error = code;
		return false;
	}
	stream.size += count;
	return true;
}

bool CDAPacket::BeginWrite(unsigned char* buffer, unsigned int maxSize)
{
	stream = Stream();
	stream.pos = buffer;
	stream.maxSize = maxSize;

	// The message in the low byte, the direction in the high one.
	const unsigned short message = static_cast<unsigned short>(type & 0xFFF);
	const unsigned short direction = static_cast<unsigned short>((type >> 16) & 0xFF);
	return Write<unsigned short>(static_cast<unsigned short>(message | (direction << 8)));
}

int CDAPacket::EndWrite(unsigned int* written)
{
	*written = stream.size;

	PacketStats& stats = GetPacketStats(type);
	stats.outCount++;
	stats.outTotalBytes += stream.size;
	if (stream.size > stats.outMaxSize)
	{
		stats.outMaxSize = stream.size;
	}
	stats.outAvgSize = stats.outTotalBytes / stats.outCount;
	return PACKET_OK;
}

bool CDAPacket::WriteBytes(const void* data, unsigned int count)
{
	if (!Claim(count, PACKET_E_WRITE))
	{
		return false;
	}
	if (count != 0)
	{
		memcpy(stream.pos, data, count);
		stream.pos += count;
	}
	return true;
}

bool CDAPacket::WriteString(const unsigned short* string)
{
	const unsigned short length = static_cast<unsigned short>(wcslen(AsWide(string)));
	return Write<unsigned short>(length) && WriteBytes(string, WideBytes(length));
}

void CDAPacket::BeginRead(unsigned char* buffer, unsigned int maxSize)
{
	stream = Stream();
	stream.pos = buffer;
	stream.maxSize = maxSize;
}

int CDAPacket::EndRead(unsigned int* read)
{
	*read = stream.size;

	// As shipped: a new maximum is taken only when it is larger than the old
	// one by more than the type word.
	PacketStats& stats = GetPacketStats(type);
	stats.inCount++;
	stats.inTotalBytes += stream.size + PACKET_HEADER_SIZE;
	if (stream.size > stats.inMaxSize + PACKET_HEADER_SIZE)
	{
		stats.inMaxSize = stream.size + PACKET_HEADER_SIZE;
	}
	stats.inAvgSize = stats.inTotalBytes / stats.inCount;
	return PACKET_OK;
}

bool CDAPacket::ReadBytes(void* data, unsigned int count)
{
	if (!Claim(count, PACKET_E_READ))
	{
		return false;
	}
	if (count != 0)
	{
		memcpy(data, stream.pos, count);
		stream.pos += count;
	}
	return true;
}

bool CDAPacket::Skip(unsigned int count, int code)
{
	if (!Claim(count, code))
	{
		return false;
	}
	stream.pos += count;
	return true;
}

bool CDAPacket::CanRead(uint64_t bytes)
{
	if (stream.error != PACKET_OK)
	{
		return false;
	}
	if (stream.size + bytes > stream.maxSize)
	{
		stream.error = PACKET_E_READ;
		return false;
	}
	return true;
}

bool CDAPacket::ReadString(unsigned short*& string)
{
	string = nullptr;

	unsigned short length;
	if (!Read<unsigned short>(length))
	{
		return false;
	}

	// As shipped: an empty string leaves the read position on its length
	// word (it is counted, but the position does not move), so that what
	// follows is read two bytes early.
	if (length == 0)
	{
		stream.pos -= sizeof(unsigned short);
		return true;
	}
	return ReadArray(string, length);
}

bool CDAPacket::SkipText(int depth)
{
	unsigned short count;
	if (!Skip(sizeof(unsigned int), PACKET_E_READ) ||
		!Read<unsigned short>(count))
	{
		return false;
	}
	for (int i = 0; i < count; i++)
	{
		unsigned short type;
		if (!Read<unsigned short>(type) ||
			!Skip(1, PACKET_E_READ))
		{
			return false;
		}
		if (type == '!')
		{
			if (depth == FmtStr::MAX_NESTING)
			{
				stream.error = PACKET_E_TOO_LONG;
				return false;
			}
			if (!SkipText(depth + 1))
			{
				return false;
			}
		}
		else if (!Skip(type == 'N' ? sizeof(FmtStr::NavMarker) : sizeof(unsigned int), PACKET_E_READ))
		{
			return false;
		}
	}
	return true;
}

bool CDAPacket::WriteFmtStr(const FmtStr& text)
{
	unsigned char* const at = stream.pos;
	const unsigned int bytes = text.get_flattened_size();
	if (!Skip(bytes, PACKET_E_WRITE))
	{
		return false;
	}
	text.flatten(at, bytes);
	return true;
}

bool CDAPacket::ReadFmtStr(FmtStr& text)
{
	unsigned char* const at = stream.pos;
	const unsigned int start = stream.size;
	if (!SkipText())
	{
		return false;
	}
	text.unflatten(at, stream.size - start);
	return true;
}
