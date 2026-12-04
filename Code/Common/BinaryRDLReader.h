#pragma once

#ifndef BINARYRDLREADER_H
#define BINARYRDLREADER_H

#include "Common.h"
#include "RDLReader.h"

/*
 * BinaryRDLReader.h
 *
 * Reads a display list from the binary form BinaryRDLWriter writes (the
 * chat messages), or only its text. read_file is not implemented (false).
 */

class COMMON_DEC BinaryRDLReader : public RDLReader
{
public:
	virtual bool read_buffer(RenderDisplayList& list, const char* buffer, unsigned int size);
	virtual bool read_file(RenderDisplayList& list, const char* file_name);
	virtual bool extract_text_from_buffer(unsigned short* text, unsigned int max_length, unsigned int& length,
		const char* buffer, unsigned int size);

	BinaryRDLReader()
	{
	}
};

#endif // BINARYRDLREADER_H
