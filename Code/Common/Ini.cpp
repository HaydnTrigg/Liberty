#include <ctype.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include <windows.h>

#include <Core/Utf16.h>
#include <DALib/DALib.h>

#include "Common.h"
#include "CommonInternal.h"
#include "INI_Reader.h"
#include "LineParser32.h"
#include "TextFile32.h"

/*
 * Ini.cpp
 *
 * The game's ini files: the line reader (LineParser32, TextFile32) and
 * INI_Reader with its two parts, the text file (TextINI_File) and the binary
 * one (BINI_File: blocks and values of 5 byte parameters, the names in a
 * string table at the end).
 *
 * A text line is "name = parameters ; comment"; a line starting with ';' is
 * a comment, one starting with '[' a header ("[;header]" is a commented-out
 * header). A binary parameter is a type byte (0 a byte, 1 an int, 2 a float,
 * 3 a string table offset) and 4 bytes of value.
 */

namespace
{
	// The signature of a binary ini file: "BINI".
	const unsigned int BINI_SIGNATURE = 0x494E4942;

	// The bytes of a binary parameter: its type and its value.
	const unsigned int BINI_PARAMETER_SIZE = 5;

	enum BiniParameterType
	{
		BINI_BYTE = 0,
		BINI_INT = 1,
		BINI_FLOAT = 2,
		BINI_STRING = 3,
	};

	// get_value_wstring's result for a binary file, and the text of
	// get_line_ptr for a text file.
	unsigned short WideValue[256];
	char TextLine[256];

	// The 'BINI' header at the start of a file whose string table lies
	// inside it; null (and the file rewound) when it has none.
	BINI_Header* GetBiniHeader(FileMap& file)
	{
		file.seek(0);
		BINI_Header* header;
		if (file.read_ptr(header) && header->signature == BINI_SIGNATURE && header->strings < file.get_file_length())
		{
			return header;
		}
		file.seek(0);
		return nullptr;
	}

	bool IsLineEnd(char c)
	{
		return c == '\r' || c == '\n';
	}

	// The message box the binary reader shows for a parameter its value does
	// not have.
	void ReportMissingParameter(const BINI_File& file, unsigned int index)
	{
		char message[256];
		sprintf(message, "header [%s] value %s missing parameter %u", file.strings + file.block->name,
			file.strings + file.value->name, index);
		MessageBoxA(nullptr, message, "ERROR", MB_OK);
	}
}

//-----------------------------------------------------------------------------
// LineParser32, TextFile32
//-----------------------------------------------------------------------------

// The text from the read position up to 'end', without trailing white space
// (the position does not move).
unsigned int LineParser32::fetch_string(char* out, unsigned int end)
{
	int n = end - pos;
	while (n > 0 && whitespace(buf[pos + n - 1]))
	{
		n--;
	}
	memcpy(out, buf + pos, n);
	out[n] = 0;
	return n;
}

// The text up to 'terminator' (or the end of the line), without trailing
// white space; the read position moves onto the terminator.
unsigned int LineParser32::read_terminator(char* out, char terminator)
{
	unsigned int n = 0;
	while (n < len - pos && buf[pos + n] != terminator)
	{
		n++;
	}
	const char* start = buf + pos;
	pos += n;
	while (n > 0 && whitespace(start[n - 1]))
	{
		n--;
	}
	memcpy(out, start, n);
	out[n] = 0;
	return n;
}

// The same, up to either of two terminators.
unsigned int LineParser32::read_terminator2(char* out, char terminator1, char terminator2)
{
	const unsigned int left = len - pos;
	unsigned int n = 0;
	for (; n < left; n++)
	{
		const char c = buf[pos + n];
		if (c == terminator1 || c == terminator2)
		{
			break;
		}
		out[n] = c;
	}
	pos += n;
	while (n > 0 && whitespace(out[n - 1]))
	{
		n--;
	}
	out[n] = 0;
	return n;
}

// The next line into 'line' (at most 1023 characters; a longer line is
// split). A line ends at CR, LF, CR LF or LF CR.
bool TextFile32::read_line(LineParser32& line)
{
	const unsigned int start = tell();
	line_num++;

	unsigned int length = sizeof(line.buf) - 1;
	const char* p = static_cast<const char*>(request_pointer(length));
	if (p == nullptr)
	{
		line.clear();
		return false;
	}

	unsigned int n = length;
	unsigned int next = length;
	for (unsigned int i = 0; i < length; i++)
	{
		const char c = p[i];
		if (IsLineEnd(c))
		{
			n = i++;
			// The other line end character of a pair.
			if (i < length && p[i] == static_cast<char>(c ^ ('\r' ^ '\n')))
			{
				i++;
			}
			next = i;
			break;
		}
	}
	line.set(p, n);
	seek(start + next);
	return true;
}

//-----------------------------------------------------------------------------
// TextINI_File
//-----------------------------------------------------------------------------

TextINI_File::TextINI_File()
{
	reset();
}

void TextINI_File::reset()
{
	line_num = 0;
	header[0] = 0;
	seek(0);
}

bool TextINI_File::read_header()
{
	LineParser32 line;
	while (read_line(line))
	{
		line.skip_white();
		const char c = line.get_char();
		if (c == 0 || c == ';' || !line.skip_char('['))
		{
			continue;
		}
		line.read_terminator(header, ']');
		if (header[0] != ';')
		{
			return true;
		}
	}
	header[0] = 0;
	return false;
}

// The next value of the block; a [header] line ends the values and is put
// back for read_header.
bool TextINI_File::read_value()
{
	for (;;)
	{
		const unsigned int startLine = line_num;
		const unsigned int start = tell();
		LineParser32 line;
		if (!read_line(line))
		{
			name[0] = 0;
			return false;
		}

		line.skip_white();
		const char c = line.get_char();
		if (c == 0 || c == ';')
		{
			continue;
		}
		if (c == '[')
		{
			line_num = startLine;
			seek(start);
			return false;
		}

		line.read_terminator2(name, '=', ';');
		if (line.skip_char('='))
		{
			line.skip_white();
			line.read_terminator(value, ';');
		}
		else
		{
			value[0] = 0;
		}
		return true;
	}
}

//-----------------------------------------------------------------------------
// BINI_File
//-----------------------------------------------------------------------------

BINI_File::BINI_File() : header(nullptr), strings(nullptr)
{
	reset();
}

// Takes a file with a 'BINI' header over from 'file'.
bool BINI_File::open(FileMap& file)
{
	if (GetBiniHeader(file) == nullptr)
	{
		return false;
	}
	file.handoff_to(*this);
	return init();
}

// The file must start with a 'BINI' header whose string table lies inside
// it.
bool BINI_File::init()
{
	header = GetBiniHeader(*this);
	if (header == nullptr)
	{
		return false;
	}
	strings = reinterpret_cast<const char*>(header) + header->strings;
	block = nullptr;
	value = nullptr;
	return true;
}

// Back to the first block.
void BINI_File::reset()
{
	block = nullptr;
	value = nullptr;
	seek(sizeof(BINI_Header));
}

// Skips the rest of the current block's values.
void BINI_File::skip_values()
{
	while (value_index < block->count)
	{
		if (read_ptr(value))
		{
			seek(tell() + value->count * BINI_PARAMETER_SIZE);
		}
		value_index++;
	}
}

// The next block; the blocks end at the string table.
bool BINI_File::read_header()
{
	if (block != nullptr)
	{
		skip_values();
	}
	block = nullptr;
	value = nullptr;
	if (tell() < header->strings && read_ptr(block))
	{
		value_index = 0;
		return true;
	}
	return false;
}

bool BINI_File::read_value()
{
	if (value_index < block->count && read_ptr(value))
	{
		unsigned int length = value->count * BINI_PARAMETER_SIZE;
		value_data = static_cast<const unsigned char*>(request_pointer(length));
		value_index++;
		return true;
	}
	return false;
}

int BINI_File::get_value_int(unsigned int index)
{
	if (value == nullptr)
	{
		return 0;
	}
	if (index >= value->count)
	{
		ReportMissingParameter(*this, index);
		return 0;
	}

	const unsigned char* parameter = value_data + index * BINI_PARAMETER_SIZE;
	switch (parameter[0])
	{
	case BINI_BYTE:
		return parameter[1];

	case BINI_INT:
		return *reinterpret_cast<const int*>(parameter + 1);

	case BINI_FLOAT:
		return LegacyFtol(*reinterpret_cast<const float*>(parameter + 1));

	case BINI_STRING:
		return LegacyAtoi(strings + *reinterpret_cast<const int*>(parameter + 1));
	}
	return 0;
}

float BINI_File::get_value_float(unsigned int index)
{
	if (value == nullptr)
	{
		return 0.0f;
	}
	if (index >= value->count)
	{
		ReportMissingParameter(*this, index);
		return 0.0f;
	}

	const unsigned char* parameter = value_data + index * BINI_PARAMETER_SIZE;
	switch (parameter[0])
	{
	case BINI_BYTE:
		return static_cast<float>(parameter[1]);

	case BINI_INT:
		return static_cast<float>(*reinterpret_cast<const int*>(parameter + 1));

	case BINI_FLOAT:
		return *reinterpret_cast<const float*>(parameter + 1);

	case BINI_STRING:
		return static_cast<float>(atof(strings + *reinterpret_cast<const int*>(parameter + 1)));
	}
	return 0.0f;
}

// One parameter as text: a number printed into a buffer, a string the
// string table's own copy.
const char* BINI_File::get_value_string(unsigned int index)
{
	static char parameterText[256];

	if (value == nullptr)
	{
		return "";
	}
	if (index >= value->count)
	{
		ReportMissingParameter(*this, index);
		return "";
	}

	const unsigned char* parameter = value_data + index * BINI_PARAMETER_SIZE;
	switch (parameter[0])
	{
	case BINI_BYTE:
		sprintf(parameterText, "%d", parameter[1]);
		break;

	case BINI_INT:
		sprintf(parameterText, "%d", *reinterpret_cast<const int*>(parameter + 1));
		break;

	case BINI_FLOAT:
		sprintf(parameterText, "%g", *reinterpret_cast<const float*>(parameter + 1));
		LegacyExponent(parameterText);
		break;

	case BINI_STRING:
		return strings + *reinterpret_cast<const int*>(parameter + 1);
	}
	return parameterText;
}

// All parameters, comma separated.
const char* BINI_File::get_value_string()
{
	buffer[0] = 0;
	if (value != nullptr)
	{
		for (int i = 0; i < value->count; i++)
		{
			const char* parameter = get_value_string(i);
			if (i > 0)
			{
				strcat(buffer, ", ");
			}
			strcat(buffer, parameter);
		}
	}
	return buffer;
}

// "name = parameters".
const char* BINI_File::get_line_ptr()
{
	static char line[256];

	if (value == nullptr)
	{
		return "";
	}
	sprintf(line, "%s = ", strings + value->name);
	strcat(line, get_value_string());
	return line;
}

//-----------------------------------------------------------------------------
// INI_Reader
//-----------------------------------------------------------------------------

INI_Reader::INI_Reader() : binary(false)
{
}

// A text file, or a binary one when it starts with a valid 'BINI' header.
// With 'fatal', a file that cannot be opened is a fatal error (200).
bool INI_Reader::open(const char* path, bool fatal)
{
	RefreshLoadingProgress();

	FileMap file;
	const bool result = file.open(path);
	if (result)
	{
		if (bini.open(file))
		{
			binary = true;
		}
		else
		{
			binary = false;
			file.handoff_to(text);
			text.reset();
		}
	}
	else if (fatal)
	{
		(*FatalErrorFn)(200, path);
	}
	return result;
}

// A text file held in memory (a copy is read).
bool INI_Reader::open_memory(const char* memory, unsigned int size)
{
	FileMap file;
	const bool result = file.open_memory(memory, size);
	if (result)
	{
		binary = false;
		file.handoff_to(text);
		text.reset();
	}
	return result;
}

void INI_Reader::close()
{
	if (binary)
	{
		bini.close();
	}
	else
	{
		text.close();
	}
}

void INI_Reader::reset()
{
	if (binary)
	{
		bini.reset();
	}
	else
	{
		text.reset();
	}
}

void INI_Reader::seek(unsigned int pos)
{
	if (binary)
	{
		bini.seek(pos);
	}
	else
	{
		text.seek(pos);
	}
}

unsigned int INI_Reader::tell() const
{
	return binary ? bini.tell() : text.tell();
}

const char* INI_Reader::get_file_name() const
{
	return binary ? bini.get_file_name() : text.get_file_name();
}

// A binary file has no line numbers (0, with a warning).
int INI_Reader::get_line_num() const
{
	if (binary)
	{
		COMMON_WARNING("%s", "INI_Reader behavior here differs from traditional behavior.");
		return 0;
	}
	return text.get_line_num();
}

bool INI_Reader::read_header()
{
	return binary ? bini.read_header() : text.read_header();
}

bool INI_Reader::read_value()
{
	return binary ? bini.read_value() : text.read_value();
}

// From the start of the file, the first header of this name (in any case).
bool INI_Reader::find_header(const char* name)
{
	reset();
	while (read_header())
	{
		if (is_header(name))
		{
			return true;
		}
	}
	return false;
}

bool INI_Reader::is_header(const char* name)
{
	return _stricmp(get_header_ptr(), name) == 0;
}

bool INI_Reader::is_value(const char* name)
{
	return _stricmp(get_name_ptr(), name) == 0;
}

bool INI_Reader::is_end() const
{
	if (binary)
	{
		return bini.tell() >= bini.header->strings;
	}
	return text.tell() >= text.get_file_length();
}

const char* INI_Reader::get_header_ptr()
{
	if (binary)
	{
		return bini.strings + bini.block->name;
	}
	return text.header;
}

const char* INI_Reader::get_name_ptr()
{
	if (binary)
	{
		return bini.strings + bini.value->name;
	}
	return text.name;
}

const char* INI_Reader::get_line_ptr()
{
	if (binary)
	{
		return bini.get_line_ptr();
	}
	sprintf(TextLine, "%s = %s", get_name_ptr(), get_value_ptr());
	return TextLine;
}

unsigned int INI_Reader::get_num_parameters() const
{
	if (binary)
	{
		return bini.value->count;
	}

	unsigned int count = 0;
	if (text.value[0] != 0)
	{
		for (const char* p = text.value; p != nullptr; count++)
		{
			p = strchr(p, ',');
			if (p != nullptr)
			{
				p++;
			}
		}
	}
	return count;
}

bool INI_Reader::is_value_empty(unsigned int index)
{
	if (binary)
	{
		return bini.value == nullptr || index >= bini.value->count;
	}
	return *StringIndex(text.value, index) == 0;
}

// "true" / "1" or "false" / "0" (in any case); a binary parameter: its value
// (a string one as text, or as its number).
bool INI_Reader::get_value_bool(unsigned int index)
{
	if (!binary)
	{
		const char* string = StringIndex(text.value, index);
		if (_stricmp(string, "true") == 0 || _stricmp(string, "1") == 0)
		{
			return true;
		}
		if (_stricmp(string, "false") != 0 && _stricmp(string, "0") != 0)
		{
			COMMON_ERROR("Invalid bool value %s in .ini file %s\n", string, text.get_file_name());
		}
		return false;
	}

	if (bini.value == nullptr)
	{
		return false;
	}
	if (index >= bini.value->count)
	{
		ReportMissingParameter(bini, index);
		return false;
	}

	const unsigned char* parameter = bini.value_data + index * BINI_PARAMETER_SIZE;
	switch (parameter[0])
	{
	case BINI_BYTE:
		return parameter[1] != 0;

	case BINI_INT:
		return *reinterpret_cast<const int*>(parameter + 1) != 0;

	case BINI_FLOAT:
		return *reinterpret_cast<const float*>(parameter + 1) != 0.0;

	case BINI_STRING:
		{
			const char* string = bini.strings + *reinterpret_cast<const int*>(parameter + 1);
			if (_stricmp(string, "true") == 0)
			{
				return true;
			}
			if (_stricmp(string, "false") == 0)
			{
				return false;
			}
			return LegacyAtoi(string) != 0;
		}
	}
	return false;
}

int INI_Reader::get_value_int(unsigned int index)
{
	if (binary)
	{
		return bini.get_value_int(index);
	}
	return LegacyAtoi(StringIndex(text.value, index));
}

float INI_Reader::get_value_float(unsigned int index)
{
	if (binary)
	{
		return bini.get_value_float(index);
	}
	return static_cast<float>(ParseNumber(StringIndex(text.value, index)));
}

const char* INI_Reader::get_value_string(unsigned int index)
{
	if (binary)
	{
		return bini.get_value_string(index);
	}
	return StringIndex(text.value, index);
}

// The whole value.
const char* INI_Reader::get_value_string()
{
	if (binary)
	{
		return bini.get_value_string();
	}
	return text.value;
}

const unsigned short* INI_Reader::get_value_wstring()
{
	if (binary)
	{
		mbstowcs(AsWide(WideValue), bini.get_value_string(), 256);
		return WideValue;
	}
	mbstowcs(AsWide(text.wide_value), text.value, 0x400);
	return text.wide_value;
}

void INI_Reader::get_state(State& state) const
{
	if (binary)
	{
		const char* const data = static_cast<const char*>(bini.data);
		state.pos = bini.tell();
		// Offsets in the file, so the state works in any reader of it; the
		// header is at 0, so 0 is "none".
		state.binary.block = bini.block ? static_cast<unsigned int>(reinterpret_cast<const char*>(bini.block) - data) : 0;
		state.binary.value_index = bini.value_index;
		state.binary.value = bini.value ? static_cast<unsigned int>(reinterpret_cast<const char*>(bini.value) - data) : 0;
		state.binary.value_parameters = bini.value_data ? static_cast<unsigned int>(reinterpret_cast<const char*>(bini.value_data) - data) : 0;
	}
	else
	{
		state.pos = text.tell();
		state.text.line_num = text.line_num;
		memcpy(state.text.header, text.header, sizeof(text.header));
		memcpy(state.text.name, text.name, sizeof(text.name));
		memcpy(state.text.parameters, text.value, sizeof(text.value));
	}
}

void INI_Reader::set_state(const State& state)
{
	if (binary)
	{
		char* const data = static_cast<char*>(bini.data);
		bini.seek(state.pos);
		bini.block = state.binary.block ? reinterpret_cast<BINI_Block*>(data + state.binary.block) : nullptr;
		bini.value_index = state.binary.value_index;
		bini.value = state.binary.value ? reinterpret_cast<BINI_Value*>(data + state.binary.value) : nullptr;
		bini.value_data = state.binary.value_parameters ? reinterpret_cast<const unsigned char*>(data + state.binary.value_parameters) : nullptr;
	}
	else
	{
		text.seek(state.pos);
		text.line_num = state.text.line_num;
		memcpy(text.header, state.text.header, sizeof(text.header));
		memcpy(text.name, state.text.name, sizeof(text.name));
		memcpy(text.value, state.text.parameters, sizeof(text.value));
	}
}

void INI_Reader::log_link(const char*) const
{
}

// A decimal number (sign, point, exponent), a hexadecimal one (0x...) or a
// quoted letter ('a').
bool INI_Reader::is_number(const char* text) const
{
	bool exponent = false;
	bool point = false;
	bool sign = true;						// a sign is allowed again right after the exponent

	if (*text == '-' || *text == '+')
	{
		text++;
	}
	if (*text == '.')
	{
		text++;
		point = true;
	}
	if (*text == '\'')
	{
		text++;
		if (tolower(*text) >= 'a' && tolower(*text) <= 'z' && text[1] == '\'')
		{
			return true;
		}
	}
	if (*text == '0' && tolower(text[1]) == 'x')
	{
		for (text += 2; *text != 0; text++)
		{
			const char c = static_cast<char>(tolower(*text));
			if ((c < '0' || c > '9') && (c < 'a' || c > 'f'))
			{
				return false;
			}
		}
		return true;
	}
	if (*text < '0' || *text > '9')
	{
		return false;
	}
	for (text++; *text != 0; text++)
	{
		const char c = *text;
		if (c >= '0' && c <= '9')
		{
			continue;
		}
		if (!sign && (c == '+' || c == '-'))
		{
			sign = true;
		}
		else if (!point && c == '.')
		{
			point = true;
		}
		else if (!exponent && tolower(c) == 'e')
		{
			exponent = true;
			sign = false;
		}
		else
		{
			return false;
		}
	}
	return true;
}
