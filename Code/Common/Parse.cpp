#include <ctype.h>
#include <stdlib.h>
#include <string.h>

#include <Windows.h>

#include "AmbientScriptProperties.h"
#include "CharacterDescriptions.h"
#include "Common.h"
#include "CommonInternal.h"
#include "MissionVendorAcceptance.h"
#include "MissionVendorProperties.h"
#include "NewsBroadcastProperties.h"

/*
 * Parse.cpp
 *
 * The parsing helpers of ini text (StringIndex, ParseNumber, ValueNum,
 * ParseGUID) and the records the server describes for the client's bases:
 * mission offers, mission acceptances, news and ambient scripts. A record
 * is made from its description (init). The mission vendor's records' clear()
 * empties one, destroy() frees what it owns and clears it, and their
 * assignment destroys before it copies.
 */

namespace
{
	// The character classes of the 7 bit characters and the value of each hex
	// digit.
	enum CharClass : unsigned char
	{
		CHAR_LETTER = 0x01,
		CHAR_UPPER = 0x02,
		CHAR_LOWER = 0x04,
		CHAR_DIGIT = 0x08,
		CHAR_HEX = 0x10,
		CHAR_NAME = 0x20,			// letters, digits, '_' and '#'
		CHAR_SPACE = 0x40,
		CHAR_OPERATOR = 0x80,
	};

	const unsigned char SP = CHAR_SPACE;
	const unsigned char OP = CHAR_OPERATOR;
	const unsigned char NM = CHAR_NAME;
	const unsigned char DG = CHAR_DIGIT | CHAR_HEX | CHAR_NAME;
	const unsigned char UH = CHAR_LETTER | CHAR_UPPER | CHAR_HEX | CHAR_NAME;
	const unsigned char UL = CHAR_LETTER | CHAR_UPPER | CHAR_NAME;
	const unsigned char LH = CHAR_LETTER | CHAR_LOWER | CHAR_HEX | CHAR_NAME;
	const unsigned char LL = CHAR_LETTER | CHAR_LOWER | CHAR_NAME;

	const unsigned char char_class[0x80] =
	{
		0,  0,  0,  0,  0,  0,  0,  0,  0,  SP, SP, 0,  0,  SP, 0,  0,		// 00
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 10
		SP, OP, 0,  NM, 0,  0,  OP, 0,  0,  0,  OP, OP, 0,  OP, 0,  OP,		// 20  ! # & * + - /
		DG, DG, DG, DG, DG, DG, DG, DG, DG, DG, 0,  0,  OP, OP, OP, 0,		// 30  0 - 9 < = >
		0,  UH, UH, UH, UH, UH, UH, UL, UL, UL, UL, UL, UL, UL, UL, UL,		// 40
		UL, UL, UL, UL, UL, UL, UL, UL, UL, UL, UL, 0,  0,  0,  OP, NM,		// 50  ^ _
		0,  LH, LH, LH, LH, LH, LH, LL, LL, LL, LL, LL, LL, LL, LL, LL,		// 60
		LL, LL, LL, LL, LL, LL, LL, LL, LL, LL, LL, 0,  OP, 0,  OP, 0,		// 70  | ~
	};

	const unsigned char digit_value[0x80] =
	{
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 00
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 10
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 20
		0,  1,  2,  3,  4,  5,  6,  7,  8,  9,  0,  0,  0,  0,  0,  0,		// 30
		0,  10, 11, 12, 13, 14, 15, 0,  0,  0,  0,  0,  0,  0,  0,  0,		// 40
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 50
		0,  10, 11, 12, 13, 14, 15, 0,  0,  0,  0,  0,  0,  0,  0,  0,		// 60
		0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,  0,		// 70
	};

	// A character above 0x7F is classed as the 7 bit character of its low
	// bits.
	bool is_class(char c, unsigned char mask)
	{
		return (char_class[c & 0x7F] & mask) != 0;
	}

	// The value of a digit. As shipped, a character above 0x7F indexes in
	// front of the table (its char was signed) and reads the class table,
	// which lies there; the port reads the same entry.
	int digit_of(char c)
	{
		const unsigned char u = static_cast<unsigned char>(c);
		return u < 0x80 ? digit_value[u] : char_class[u & 0x7F];
	}

	bool is_hex_digit(char c)
	{
		return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
	}

	// The field of hex digits at 'p' (passing the separator after it) as a
	// number.
	unsigned long read_hex_field(const char*& p)
	{
		const char* const start = p;
		while (*p != '\0' && is_hex_digit(*p))
		{
			p++;
		}
		p++;
		return strtoul(start, nullptr, 16);
	}

	// Two hex digits at 'p'.
	unsigned char read_hex_byte(const char*& p)
	{
		char hex[3];
		hex[0] = *p++;
		hex[1] = *p++;
		hex[2] = '\0';
		return static_cast<unsigned char>(strtoul(hex, nullptr, 16));
	}

	// StringIndex's answer.
	char field_buffer[0x400];
}

//-----------------------------------------------------------------------------
// Parsing
//-----------------------------------------------------------------------------

// "{xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx}" (anything before the brace is
// skipped): 'guid', or null for the null GUID.
_GUID* ParseGUID(const char* text, _GUID* guid)
{
	static const char NULL_GUID[] = "{00000000-0000-0000-0000-000000000000}";

	const char* p = text;
	while (*p != '\0' && *p != '{')
	{
		p++;
	}
	// As shipped, the null GUID is recognised only at the start of the text.
	if (strncmp(text, NULL_GUID, sizeof(NULL_GUID) - 1) == 0)
	{
		memset(guid, 0, sizeof(_GUID));
		return nullptr;
	}
	p++;

	const unsigned long data1 = read_hex_field(p);
	const unsigned long data2 = read_hex_field(p);
	const unsigned long data3 = read_hex_field(p);
	unsigned char data4[8];
	data4[0] = read_hex_byte(p);
	data4[1] = read_hex_byte(p);
	p++;
	for (int i = 2; i < 8; i++)
	{
		data4[i] = read_hex_byte(p);
	}

	guid->Data1 = data1;
	guid->Data2 = static_cast<unsigned short>(data2);
	guid->Data3 = static_cast<unsigned short>(data3);
	memcpy(guid->Data4, data4, sizeof(data4));
	return IsEqualGUID(*guid, GUID_NULL) ? nullptr : guid;
}

// A number in C or assembler notation: an optional sign, then 0x... (hex,
// with an optional fraction), 'c' (the character's code - without the
// sign), digits with a d / b suffix (decimal / binary), a single digit with
// an h suffix (hex) or a plain decimal (atof, with fraction and exponent).
// Hex and binary digits after a point are fractions. An illegal digit is
// reported and ends the number.
double ParseNumber(const char* text)
{
	double value = 0.0;
	int sign = 1;
	int base = 10;
	const char* p = text;

	if (*p == '+')
	{
		p++;
	}
	if (*p == '-')
	{
		sign = -1;
		p++;
	}
	if (*p == '0')
	{
		while (*++p == '0')
		{
		}
		if (tolower(static_cast<unsigned char>(*p)) == 'x')
		{
			p++;
			base = 16;
		}
	}

	const char* end = p;
	if (base == 16)
	{
		while (is_class(*end, CHAR_HEX))
		{
			end++;
		}
		if (*end == '.')
		{
			end++;
		}
		while (is_class(*end, CHAR_HEX))
		{
			end++;
		}
	}
	else if (*p == '\'')
	{
		return p[1];
	}
	else if (*p != '\0')
	{
		while (is_class(*end, CHAR_HEX))
		{
			end++;
		}
		const int length = static_cast<int>(end - p);
		if (length > 0)
		{
			const int last = tolower(static_cast<unsigned char>(end[-1]));
			if (length > 1)
			{
				if (last == 'd')
				{
					end--;
					base = 10;
				}
				else if (last == 'b')
				{
					end--;
					base = 2;
				}
			}
			// As shipped, only a lower case 'h' is taken for the hex suffix.
			else if (*end == 'h')
			{
				base = 16;
			}
		}
		if (*end != '\0')
		{
			if (*end == '.')
			{
				end++;
				while (is_class(*end, CHAR_DIGIT))
				{
					end++;
				}
			}
			if (base == 10)
			{
				if (tolower(static_cast<unsigned char>(*end)) == 'e')
				{
					end++;
				}
				while (is_class(*end, CHAR_DIGIT))
				{
					end++;
				}
			}
		}
	}

	if (base == 10)
	{
		value = atof(p);
	}
	else
	{
		double scale = 0.0;		// the next fraction digit's divisor once the point is passed
		for (const char* q = p; q < end; q++)
		{
			if (*q == '.')
			{
				scale = base;
				continue;
			}
			const int digit = digit_of(*q);
			if (digit >= base)
			{
				COMMON_WARNING("ParseNumber: illegal BASE-N digit(s) in argument! '%s'", text);
				break;
			}
			if (scale > 0.0)
			{
				value += digit / scale;
				scale *= base;
			}
			else
			{
				value = value * base + digit;
			}
		}
	}
	return sign < 0 ? -value : value;
}

// The index-th comma separated field of the text, without the white space
// around it, in a static buffer.
const char* StringIndex(const char* text, unsigned int index)
{
	const char* end;
	for (;;)
	{
		while (is_class(*text, CHAR_SPACE))
		{
			text++;
		}
		end = strchr(text, ',');
		if (index == 0)
		{
			break;
		}
		if (end == nullptr)
		{
			field_buffer[0] = '\0';
			return field_buffer;
		}
		text = end + 1;
		index--;
	}
	if (end == nullptr)
	{
		end = text + strlen(text);
	}
	while (end > text && is_class(end[-1], CHAR_SPACE))
	{
		end--;
	}
	memcpy(field_buffer, text, end - text);
	field_buffer[end - text] = '\0';
	return field_buffer;
}

double ValueNum(const char* text, unsigned int index)
{
	return atof(StringIndex(text, index));
}

//-----------------------------------------------------------------------------
// MissionVendorProperties
//-----------------------------------------------------------------------------

void MissionVendorProperties::init(const MissionVendorOfferDescription& description)
{
	id = static_cast<unsigned long>(-1);
	base = description.base;
	offerID = description.offerID;
	responseType = description.responseType;
	type = description.type;
	text0 = description.text0;
	text1 = description.text1;
	text2 = description.text2;
	reward = description.reward;
}

// The icon of the mission type (null for an unknown type).
const char* MissionVendorProperties::get_icon_texture() const
{
	switch (type)
	{
	case 1:
		return "MIS_destroy";
	case 2:
		return "MIS_destroyinstallation";
	case 3:
		return "MIS_assassinate";
	case 4:
		return "MIS_destroycontraband";
	case 5:
		return "MIS_bountyoffer";
	case 6:
		return "MIS_retrievemissingitem";
	default:
		return nullptr;
	}
}

//-----------------------------------------------------------------------------
// NewsBroadcastProperties
//-----------------------------------------------------------------------------

void NewsBroadcastProperties::init(const NewsBroadcastDescription& description)
{
	id = static_cast<unsigned long>(-1);
	base = description.base;
	breaking = description.breaking;
	autoselect = description.autoselect;
	icon = description.icon;
	category = description.category;
	headline = description.headline;
	text = description.text;
	logo = description.logo != nullptr ? description.logo : "";
	audio = CreateID(description.audio);
}

const char* NewsBroadcastProperties::get_logo_texture() const
{
	return !logo.empty() ? logo.c_str() : "genericnews";
}

//-----------------------------------------------------------------------------
// AmbientScriptProperties
//-----------------------------------------------------------------------------

// As shipped, the key is 0 here (-1 by default).
void AmbientScriptProperties::init(const AmbientScriptDescription& description)
{
	id = 0;
	room = description.room;
	type = description.type;
	loop = description.loop;
	name = description.name != nullptr ? description.name : "";
}
