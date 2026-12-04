#pragma once

#ifndef INI_READER_H
#define INI_READER_H

#include <x86math/3dMath.h>

#include "BINI.h"
#include "Common.h"
#include "FileMap.h"
#include "TextFile32.h"

/*
 * INI_Reader.h
 *
 * Common.dll's reader of the game's ini files, text or binary ("BINI"):
 * open a file, then read_header() / read_value() step through its sections
 * and their "name = value, value ..." lines.
 *
 * The reader holds both files: the text file with its line buffers and the
 * binary file with its position; open() picks one by the file's signature.
 * The destructor does not close() (readers are left unclosed); the files'
 * own destructors release them.
 */

// The binary file of a reader: the map and the position in the blocks.
struct BINI_File : public FileMap
{
	BINI_File();

	// Takes a 'BINI' file over from 'file'; init checks its header.
	bool open(FileMap& file);
	bool init();
	void reset();
	bool read_header();
	void skip_values();
	bool read_value();
	int get_value_int(unsigned int index);
	float get_value_float(unsigned int index);
	const char* get_value_string(unsigned int index);
	const char* get_value_string();		// all parameters, comma separated, in buffer
	const char* get_line_ptr();			// "name = parameters"

	BINI_Header* header;
	const char* strings;				// the string table
	BINI_Block* block;					// the current block
	short value_index;					// in the current block
	BINI_Value* value;					// the current value
	const unsigned char* value_data;	// its parameters, 5 bytes each
	char buffer[0x100];					// get_value_string's text
};

// The text file of a reader: the file and the parts of the line read last.
struct TextINI_File : public TextFile32
{
	TextINI_File();

	// Back to the first line.
	void reset();
	bool read_header();
	bool read_value();

	char header[0x400];					// the [header]
	char name[0x400];					// name = value
	char value[0x400];					// the parameters, comma separated
	unsigned short wide_value[0x400];	// get_value_wstring's text
};

class COMMON_DEC INI_Reader
{
public:
	// A reading position to come back to (get_state / set_state).
	struct State
	{
		unsigned int pos;
		union
		{
			// The text file: the line and its parts.
			struct
			{
				int line_num;
				char header[0x400];
				char name[0x400];
				char parameters[0x400];
			} text;

			// The binary file: offsets into it.
			struct
			{
				unsigned int block;
				short value_index;
				unsigned int value;
				unsigned int value_parameters;
			} binary;
		};
	};

	INI_Reader();

	// With 'fatal', a file that cannot be opened is a fatal error.
	bool open(const char* path, bool fatal);
	bool open_memory(const char* text, unsigned int size);
	void close();
	void reset();
	const char* get_file_name() const;

	const char* get_name() const
	{
		return get_file_name();
	}

	bool read_header();
	bool is_header(const char* name);
	bool find_header(const char* name);
	const char* get_header_ptr();

	bool read_value();
	bool is_value(const char* name);
	bool is_end() const;
	const char* get_name_ptr();
	const char* get_line_ptr();
	int get_line_num() const;
	unsigned int get_num_parameters() const;
	bool is_value_empty(unsigned int index);
	bool is_number(const char* text) const;
	bool get_value_bool(unsigned int index);
	int get_value_int(unsigned int index);
	float get_value_float(unsigned int index);
	const char* get_value_string(unsigned int index);
	const char* get_value_string();
	const unsigned short* get_value_wstring();

	// The first three parameters as a vector.
	Vector get_vector()
	{
		Vector v;
		v.x = get_value_float(0);
		v.y = get_value_float(1);
		v.z = get_value_float(2);
		return v;
	}

	double value_num(unsigned int index)
	{
		return get_value_float(index);
	}

	const char* get_value_ptr()
	{
		return get_value_string();
	}

	const char* get_indexed_value(unsigned int index)
	{
		return get_value_string(index);
	}

	bool get_bool(unsigned int index)
	{
		return get_value_bool(index);
	}

	// Does nothing.
	void log_link(const char* message) const;

	void seek(unsigned int pos);
	unsigned int tell() const;
	void get_state(State& state) const;
	void set_state(const State& state);

	TextINI_File text;
	BINI_File bini;
	bool binary;						// the binary file is open
};

#endif // INI_READER_H
