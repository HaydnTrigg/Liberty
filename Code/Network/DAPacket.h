#pragma once

#ifndef DAPACKET_H
#define DAPACKET_H

#include <stdint.h>
#include <string.h>

#include <new>
#include <string>
#include <type_traits>

#include <Core/Utf16.h>

/*
 * DAPacket.h
 *
 * The base of everything that travels between the client and the server
 * through the network transports (RPCLocal.dll, RemoteServer.dll,
 * RemoteClient.dll): a reference counted packet that writes itself into a
 * byte buffer (Serialize) and reads itself back from one (UnSerialize).
 *
 * The type of a packet is a 32 bit number: the high word is the direction,
 * the low word the message. On the wire the type is one 16 bit word in front
 * of the packet, (direction << 8) | message: Serialize writes it, and
 * UnSerialize starts behind it (the transport reads it to create the packet).
 * Values are stored as they are in memory: little endian, packed.
 *
 * The readers test every count they read against what is left of the data
 * before they allocate anything for it. That is the revision of the readers
 * RemoteClient.dll of the 1.1 patch shipped with; the older RPCLocal.dll and
 * RemoteServer.dll read the same wire format without the tests.
 *
 * CDAPacket, CDAPCharacterInfo and CDAPDamageSpaceObj are names of the
 * shipped code; the other names are ours. Members are called unknownXX (XX =
 * their offset in the shipped class) where nothing tells what they hold.
 *
 * Memory a packet owns (strings, blocks, arrays behind pointer members) comes
 * from new[] and is freed with delete[]; code that fills a packet allocates
 * it the same way.
 */

// The directions of a packet type.
constexpr unsigned int PACKET_COMMON = 1;		// either way
constexpr unsigned int PACKET_SERVER = 2;		// sent by the server
constexpr unsigned int PACKET_CLIENT = 3;		// sent by the client

constexpr unsigned int MakePacketType(unsigned int direction, unsigned int message)
{
	return (direction << 16) | message;
}

// The results of the packet functions.
enum
{
	PACKET_OK = 0,
	PACKET_E_INVALID_ARG = 4,
	PACKET_E_OUT_OF_MEMORY = 5,
	PACKET_E_WRITE = 22,				// the buffer is too small for the packet
	PACKET_E_READ = 23,					// the data ends before the packet does
	PACKET_E_UNKNOWN_TYPE = 25,
	PACKET_E_ALREADY_REGISTERED = 66,
	PACKET_E_TOO_LONG = 74,				// a string or list longer than the member it is read into
};

/*
 * The root of the reference counted objects (the packets and the packet
 * factory). An object starts with one reference and deletes itself when
 * the last one is released.
 */
class CDARefCount
{
public:
	CDARefCount() : refCount(1)
	{
	}

	virtual ~CDARefCount();

	CDARefCount(const CDARefCount&) = delete;
	CDARefCount& operator=(const CDARefCount&) = delete;

	// AddRef returns the count before the call, Release the count after it.
	unsigned int AddRef();
	unsigned int Release();

	unsigned int refCount;
};

// The transfer statistics of one packet type (IServer::DumpPacketStats
// writes them as a table, CDAPacketFactory::DumpStats).
struct PacketStats
{
	unsigned int outCount = 0;
	unsigned int inCount = 0;
	unsigned int outAvgSize = 0;
	unsigned int inAvgSize = 0;
	unsigned int outMaxSize = 0;
	unsigned int inMaxSize = 0;
	unsigned int outTotalBytes = 0;
	unsigned int inTotalBytes = 0;
	double execTimeTotal = 0.0;			// (nothing measures the time: always 0)
	double execTimeAvg = 0.0;
};

/*
 * Converts a floating point value to an integer as the shipped code does it
 * (the x87 conversion of Visual C++ 6: truncated towards zero to 64 bits, of
 * which the caller keeps as many as it needs; a value out of range gives the
 * "integer indefinite").
 */
inline long long PacketTruncate(double value)
{
	if (!(value > -9223372036854775808.0 && value < 9223372036854775808.0))
	{
		return INT64_MIN;
	}
	return static_cast<long long>(value);
}

// A value of -1 .. 1 (an orientation, a throttle, an attitude) as one
// signed byte, and back.
inline char PackUnit(float value)
{
	return static_cast<char>(PacketTruncate(value * 127.0));
}

inline float UnpackUnit(char value)
{
	return static_cast<float>(value * (1.0 / 127.0));
}

struct FmtStr;
struct PacketEquipItem;

class CDAPacket : public CDARefCount
{
public:
	CDAPacket() : type(0)
	{
	}

	virtual ~CDAPacket();

	// Writes the packet, the type word first, to *buffer: at most maxSize
	// bytes. *written is the number of bytes written. PACKET_E_WRITE when the
	// buffer is too small.
	virtual int Serialize(unsigned char** buffer, unsigned int maxSize, unsigned int* written);

	// Reads the packet from buffer, which starts behind the type word.
	// *read is the number of bytes read. PACKET_E_READ when the data ends
	// before the packet.
	virtual int UnSerialize(unsigned char* buffer, unsigned int maxSize, unsigned int* read);

	// The statistics of a packet type (created on first use).
	static PacketStats& GetPacketStats(unsigned int type);

	unsigned int type;				// MakePacketType(direction, message)

protected:
	void SetType(unsigned int packetType)
	{
		type = packetType;
	}

	// The Serialize / UnSerialize functions of the packet classes are made
	// of these. Each transfer returns false when the buffer (the data) has
	// no room for it; the first error sticks, so that every transfer after
	// it fails as well.

	// Starts writing to buffer with the type word.
	bool BeginWrite(unsigned char* buffer, unsigned int maxSize);
	// Counts the packet in the statistics; *written = the bytes written.
	int EndWrite(unsigned int* written);

	template <class T>
	bool Write(const T& value)
	{
		static_assert(std::is_trivially_copyable_v<T>);
		return WriteBytes(&value, sizeof(T));
	}

	bool WriteBytes(const void* data, unsigned int count);

	// A string as its length in characters (16 bits) and the characters,
	// without a terminator.
	bool WriteString(const unsigned short* string);

	void BeginRead(unsigned char* buffer, unsigned int maxSize);
	// Counts the packet in the statistics; *read = the bytes read.
	int EndRead(unsigned int* read);

	// Reads a T and converts it to the type of 'value'. A bool is one byte
	// on the wire; any value but 0 reads as true.
	template <class T, class V>
	bool Read(V& value)
	{
		if constexpr (std::is_same_v<T, bool>)
		{
			unsigned char raw;
			if (!ReadBytes(&raw, 1))
			{
				return false;
			}
			value = static_cast<V>(raw != 0);
		}
		else
		{
			static_assert(std::is_trivially_copyable_v<T>);
			T raw;
			if (!ReadBytes(&raw, sizeof(T)))
			{
				return false;
			}
			value = static_cast<V>(raw);
		}
		return true;
	}

	bool ReadBytes(void* data, unsigned int count);

	// Moves over count bytes without reading them; code is the error if the
	// data ends before.
	bool Skip(unsigned int count, int code);

	// Whether the data still holds 'bytes' bytes: the test in front of every
	// allocation for a count that was read. Sets PACKET_E_READ if not.
	bool CanRead(uint64_t bytes);

	// Reads 'count' elements into a new array that has one more, zeroed
	// element behind them, so that text is always terminated. The count is
	// tested against the data before anything is allocated.
	template <class T>
	bool ReadArray(T*& array, unsigned int count)
	{
		array = nullptr;
		if (!CanRead(static_cast<uint64_t>(count) * sizeof(T)))
		{
			return false;
		}
		T* const fresh = new (std::nothrow) T[count + 1]();
		if (fresh == nullptr)
		{
			stream.error = PACKET_E_OUT_OF_MEMORY;
			return false;
		}
		if (!ReadBytes(fresh, count * sizeof(T)))
		{
			delete[] fresh;
			return false;
		}
		array = fresh;
		return true;
	}

	bool ReadString(unsigned short*& string);

	// ReadText refuses a string this long or longer.
	static constexpr unsigned int MAX_TEXT_LENGTH = 0x4000;

	// A string of a record as its length (32 bits) and the characters,
	// without a terminator.
	template <class T>
	bool WriteText(const std::basic_string<T>& text)
	{
		const unsigned int length = static_cast<unsigned int>(text.size());
		return Write<unsigned int>(length) && WriteBytes(text.data(), length * sizeof(T));
	}

	template <class T>
	bool ReadText(std::basic_string<T>& text)
	{
		unsigned int length;
		if (!Read<unsigned int>(length))
		{
			return false;
		}
		if (length >= MAX_TEXT_LENGTH)
		{
			stream.error = PACKET_E_TOO_LONG;
			return false;
		}
		if (!CanRead(length * sizeof(T)))
		{
			return false;
		}
		text.resize(length);
		return ReadBytes(text.data(), length * sizeof(T));
	}

	// Moves over a flattened FmtStr (nested 'depth' levels deep); false when
	// the data ends inside it or it nests deeper than FmtStr::MAX_NESTING
	// (PACKET_E_TOO_LONG).
	bool SkipText(int depth = 0);

	// A flattened FmtStr: written into the room claimed for it, read only
	// after SkipText walked it within the data.
	bool WriteFmtStr(const FmtStr& text);
	bool ReadFmtStr(FmtStr& text);

	// An item of an equipment list as the lists of whole items carry it
	// (EquipListPacket.cpp): count, status, archetype, id, the two flags
	// and the hardpoint as a 16 bit length and the characters.
	bool WriteItem(const PacketEquipItem& item);
	bool ReadItem(PacketEquipItem& item);

	// The bytes of a string of 16 bit characters.
	static unsigned int WideBytes(unsigned int length)
	{
		return length * sizeof(unsigned short);
	}

	// Where the packet is in the buffer it is written to or read from.
	struct Stream
	{
		unsigned int size = 0;			// bytes written / read so far
		unsigned int maxSize = 0;		// size of the buffer
		unsigned char* pos = nullptr;	// where the next byte goes / comes from
		int error = PACKET_OK;			// the first error
	};

	Stream stream;

private:
	// Counts 'count' bytes at the position; code is the error if the buffer
	// has no room for them.
	bool Claim(unsigned int count, int code);
};

typedef int (*PACKET_CREATE_PROC)(CDAPacket** packet);

// The create function of a packet class (registered with the factory).
template <class T>
int CreatePacketOf(CDAPacket** packet)
{
	*packet = new (std::nothrow) T;
	return *packet != nullptr ? PACKET_OK : PACKET_E_OUT_OF_MEMORY;
}

#endif // DAPACKET_H
