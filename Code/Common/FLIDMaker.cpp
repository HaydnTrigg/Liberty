#include <ctype.h>

#include "CFLIDMaker.h"
#include "Common.h"
#include "CommonInternal.h"

/*
 * FLIDMaker.cpp
 *
 * The id maker. The id of a nickname (CreateID) is the CRC of its lower case
 * spelling: a 30 bit CRC, polynomial 0x8005, input and output reflected
 * (Ross Williams' parameterised CRC model), byte swapped into the top of 32
 * bits, shifted down by two and the top bit set. Server.dll's name checksum
 * is the same CRC.
 */

namespace
{
	constexpr int CRC_WIDTH = 30;
	constexpr unsigned int CRC_POLY = 0x8005;
	constexpr unsigned int CRC_MASK = (1u << CRC_WIDTH) - 1;

	// The bottom count bits of value in reverse order.
	unsigned int Reflect(unsigned int value, int count)
	{
		unsigned int bits = value;
		for (int i = 0; i < count; i++)
		{
			const unsigned int bit = 1u << (count - 1 - i);
			if ((bits & 1) != 0)
			{
				value |= bit;
			}
			else
			{
				value &= ~bit;
			}
			bits >>= 1;
		}
		return value;
	}
}

// The CRC of the nicknames, with its table.
class Crc
{
public:
	Crc()
	{
		for (unsigned int index = 0; index < 256; index++)
		{
			unsigned int value = Reflect(index, 8) << (CRC_WIDTH - 8);
			for (int i = 0; i < 8; i++)
			{
				value = (value & (1u << (CRC_WIDTH - 1))) != 0 ? (value << 1) ^ CRC_POLY : value << 1;
			}
			table[index] = Reflect(value, CRC_WIDTH) & CRC_MASK;
		}
	}

	// The CRC of the lower case spelling of a string: the reflected
	// register, byte swapped into 32 bits.
	unsigned int compute(const char* text) const
	{
		unsigned int reg = 0;
		for (; *text != '\0'; text++)
		{
			reg = (reg >> 8) ^ table[(reg & 0xFF) ^ tolower(static_cast<unsigned char>(*text))];
		}
		return _byteswap_ulong(reg & CRC_MASK);
	}

private:
	unsigned int table[256];
};

CFLIDMaker* CFLIDMaker::m_pTheMaker = nullptr;

CFLIDMaker* CFLIDMaker::GetInstance()
{
	if (m_pTheMaker == nullptr)
	{
		m_pTheMaker = new CFLIDMaker;
	}
	return m_pTheMaker;
}

CFLIDMaker::~CFLIDMaker()
{
	delete m_pCRC;
}

void CFLIDMaker::Shutdown()
{
	delete m_pTheMaker;
	m_pTheMaker = nullptr;
}

int CFLIDMaker::Initialize()
{
	if (m_pCRC != nullptr)
	{
		return 1;
	}

	m_pCRC = new Crc;
	return m_pCRC != nullptr;
}

unsigned int CFLIDMaker::CreateStaticID(const char* name)
{
	if (m_pCRC == nullptr)
	{
		Initialize();
	}

	if (name == nullptr)
	{
		return 0;
	}

	const unsigned int crc = m_pCRC->compute(name);
	return (crc >> (32 - CRC_WIDTH)) | 0x80000000;
}

unsigned int CreateID(const char* name)
{
	CFLIDMaker* maker = CFLIDMaker::GetInstance();
	if (maker == nullptr)
	{
		COMMON_ERROR("Failed to get pointer to global ID maker instance.\n");
		return 0;
	}
	return maker->CreateStaticID(name);
}
