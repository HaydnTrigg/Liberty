#include <io.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <vector>

#include <windows.h>

#include <Core/LegacyCrt.h>

#include "PlayerDB/PlayerFiles.h"

/*
 * PlayerFiles.cpp
 *
 * The names of the account folders and character files, the scrambling of
 * the account's name file, and the save game reader and writer.
 */

const char RESTART_NAME[] = "Restart";
const char AUTOSAVE_NAME[] = "AutoSave";
const char FILE_EXTENSION[] = "fl";

const wchar_t NAME_KEY[] = L"AKL!8167fGBA0712";

namespace
{
	// The accounts' folders below the user data path.
	const char ACCOUNTS_FOLDER[] = "Accts";
	const char ACCOUNTS_FOLDER_MP[] = "Accts\\MultiPlayer";

	char accountsPath[MAX_PATH];

	/*
	 * The checksum of the account and character names, after Ross Williams'
	 * table driven CRC model: 31 bits wide, polynomial 0x8005, reflected,
	 * initial value and final xor 0, the byte added into the table index. The
	 * result is the register with its four bytes reversed. The account folders
	 * and character files are named after it, so it must not change.
	 */
	const int CRC_WIDTH = 31;
	const unsigned int CRC_POLY = 0x8005;
	const unsigned int CRC_TOP_BIT = 1u << (CRC_WIDTH - 1);
	const unsigned int CRC_MASK = (CRC_TOP_BIT << 1) - 1;

	// The low 'count' bits of 'value' in reverse order (the bits above stay).
	constexpr unsigned int Reflect(unsigned int value, int count)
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

	struct CrcTable
	{
		unsigned int entry[256];
	};

	constexpr CrcTable MakeCrcTable()
	{
		CrcTable table = {};
		for (unsigned int index = 0; index < 256; index++)
		{
			unsigned int value = Reflect(index, 8) << (CRC_WIDTH - 8);
			for (int i = 0; i < 8; i++)
			{
				value = (value & CRC_TOP_BIT) != 0 ? (value << 1) ^ CRC_POLY : value << 1;
			}
			table.entry[index] = Reflect(value, CRC_WIDTH) & CRC_MASK;
		}
		return table;
	}

	constexpr CrcTable CRC_TABLE = MakeCrcTable();

	unsigned int NameChecksum(const void* data, size_t size)
	{
		const unsigned char* bytes = static_cast<const unsigned char*>(data);
		unsigned int crc = 0;
		for (size_t i = 0; i < size; i++)
		{
			crc = (crc >> 8) ^ CRC_TABLE.entry[(crc & 0xFF) ^ bytes[i]];
		}
		return _byteswap_ulong(crc & CRC_MASK);
	}

	// The mask a text is scrambled with: the low 16 bits of the key's checksum.
	wchar_t ScrambleMask(const wchar_t* key)
	{
		return static_cast<wchar_t>(NameChecksum(key, wcslen(key) * sizeof(wchar_t)));
	}

	// The key of the scrambled ("FLS1") save games of the shipped server: every
	// byte is xor'ed with its index plus one of the first four characters,
	// with the high bit set.
	const char SAVE_GAME_KEY[] = "Genesis - In the beginning Yahweh created the heavens and the earth.";
}

//-----------------------------------------------------------------------------
// The files of the accounts
//-----------------------------------------------------------------------------

void MakePath(char* path, const char* dir, const char* name, const char* ext)
{
	char folder[MAX_PATH];
	CopyTruncated(folder, sizeof(folder), dir != nullptr ? dir : "");
	_makepath(path, nullptr, folder, name, ext);
}

std::vector<std::string> ListFolder(const char* folder, const char* name, const char* ext, ListKind kind)
{
	std::vector<std::string> names;
	char search[MAX_PATH];
	MakePath(search, folder, name, ext);

	_finddata_t found;
	const intptr_t handle = _findfirst(search, &found);
	if (handle == -1)
	{
		return names;
	}
	do
	{
		const bool isFolder = (found.attrib & _A_SUBDIR) != 0;
		if (kind == LIST_ALL || (found.name[0] != '.' && isFolder == (kind == LIST_FOLDERS)))
		{
			names.push_back(found.name);
		}
	}
	while (_findnext(handle, &found) == 0);
	_findclose(handle);
	return names;
}

const char* GetAccountsPath()
{
	char userData[MAX_PATH];
	GetUserDataPath(userData);
	MakePath(accountsPath, userData, IsMPServer() ? ACCOUNTS_FOLDER_MP : ACCOUNTS_FOLDER, nullptr);
	return accountsPath;
}

void EncodeName(char* encoded, const wchar_t* name)
{
	// The name in lower case, its UTF-16 bytes.
	std::wstring lower(name);
	_wcslwr(lower.data());
	const unsigned int checksum = NameChecksum(lower.c_str(), lower.size() * sizeof(wchar_t));
	sprintf(encoded, "%02x-%08x", static_cast<unsigned int>(lower.size()), checksum);
}

void GetAccountPath(char* path, const wchar_t* account)
{
	char folder[MAX_PATH];
	if (IsMPServer())
	{
		EncodeName(folder, account);
	}
	else
	{
		// (Terminated also when the name is too long.)
		wcstombs(folder, account, MAX_PATH);
		folder[MAX_PATH - 1] = 0;
	}
	MakePath(path, GetAccountsPath(), folder, nullptr);
}

void GetCharacterFile(char* file, const wchar_t* character)
{
	char encoded[MAX_PATH];
	EncodeName(encoded, character);
	MakePath(file, file, encoded, FILE_EXTENSION);
}

int Scramble(wchar_t* scrambled, const wchar_t* text, const wchar_t* key)
{
	const wchar_t mask = ScrambleMask(key);
	int count = 0;
	for (; *text != 0; text++)
	{
		*scrambled++ = *text ^ mask;
		count++;
	}
	return count;
}

void Unscramble(wchar_t* text, const wchar_t* scrambled, size_t count, const wchar_t* key)
{
	const wchar_t mask = ScrambleMask(key);
	while (count-- != 0)
	{
		*text++ = *scrambled++ ^ mask;
	}
}

std::string TextToHex(const wchar_t* text)
{
	// Four digits per character and the terminator.
	std::string hex(wcslen(text) * 4 + 1, '\0');
	WideToHex(AsU16(text), hex.data());
	hex.resize(strlen(hex.c_str()));
	return hex;
}

std::wstring HexToText(const char* hex)
{
	// Common's HexToWide writes at most one character per digit (text that is
	// not hex is taken as it is) and the terminator.
	std::vector<unsigned short> buffer(strlen(hex) + 1);
	HexToWide(hex, buffer.data());
	return AsWide(buffer.data());
}

//-----------------------------------------------------------------------------
// SaveGameReader
//-----------------------------------------------------------------------------

namespace
{
	// The rest of the file from 'offset' on. (A text mode file reads fewer
	// bytes than it has: its line ends become single characters.)
	void ReadRest(FILE* file, long offset, std::string& data)
	{
		fseek(file, 0, SEEK_END);
		const long size = ftell(file) - offset;
		fseek(file, offset, SEEK_SET);
		data.resize(size > 0 ? size : 0);
		data.resize(data.empty() ? 0 : fread(data.data(), 1, data.size(), file));
	}
}

bool SaveGameReader::open(const char* path)
{
	data.clear();

	FILE* file = fopen(path, "rt");
	if (file == nullptr)
	{
		return false;
	}

	char magic[4] = {};
	fread(magic, 1, sizeof(magic), file);
	if (memcmp(magic, "FLS1", sizeof(magic)) == 0)
	{
		// Scrambled: read again as binary.
		fclose(file);
		file = fopen(path, "rb");
		if (file == nullptr)
		{
			return false;
		}
		ReadRest(file, sizeof(magic), data);
		for (size_t i = 0; i < data.size(); i++)
		{
			data[i] ^= static_cast<char>((i + SAVE_GAME_KEY[i & 3]) | 0x80);
		}
	}
	else if (memcmp(magic, "FLSG", sizeof(magic)) == 0)
	{
		fclose(file);
		return false;
	}
	else
	{
		ReadRest(file, 0, data);
	}

	fclose(file);
	return true;
}

//-----------------------------------------------------------------------------
// SaveGameWriter
//-----------------------------------------------------------------------------

SaveGameWriter::~SaveGameWriter()
{
	close();
}

bool SaveGameWriter::open(const char* path)
{
	close();
	stream = fopen(path, "w+t");
	return stream != nullptr;
}

void SaveGameWriter::close()
{
	if (stream != nullptr)
	{
		fclose(stream);
		stream = nullptr;
	}
}

bool SaveGameWriter::failed() const
{
	return stream != nullptr && ferror(stream) != 0;
}

void SaveGameWriter::write_text(const char* text)
{
	fputs(text, stream);
}

void SaveGameWriter::write_data(const void* data, size_t size)
{
	fwrite(data, 1, size, stream);
}

void* SaveGameWriter::get_handle()
{
	return stream;
}

void SaveGameWriter::write_header(const char* name)
{
	fprintf(stream, "\n[%s]\n", name);
}

void SaveGameWriter::write_float(const char* key, float value)
{
	// %g with the shipped server's three-digit exponent.
	char text[32];
	fprintf(stream, "%s = %s\n", key, LegacyFormatG(text, sizeof(text), value));
}

void SaveGameWriter::write_uint(const char* key, unsigned int value)
{
	fprintf(stream, "%s = %u\n", key, value);
}

void SaveGameWriter::write_int(const char* key, int value)
{
	fprintf(stream, "%s = %d\n", key, value);
}

void SaveGameWriter::write_string(const char* key, const char* value)
{
	fprintf(stream, "%s = %s\n", key, value);
}

void SaveGameWriter::write_line(const char* text)
{
	// (The text is written as it is; the shipped writer used it as a format.)
	if (text != nullptr)
	{
		fputs(text, stream);
	}
	fputs("\n", stream);
}
