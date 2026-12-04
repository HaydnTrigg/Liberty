#pragma once

#ifndef XMLREADER_H
#define XMLREADER_H

#include "Common.h"
#include "RDLReader.h"

/*
 * XMLReader.h
 *
 * Reads a display list from XML (RDLX, with MSXML 3.0's SAX reader).
 * extract_text_from_buffer is not implemented (false).
 */

class COMMON_DEC XMLReader : public RDLReader
{
public:
	virtual bool read_buffer(RenderDisplayList& list, const char* buffer, unsigned int size);
	virtual bool read_file(RenderDisplayList& list, const char* file_name);
	virtual bool extract_text_from_buffer(unsigned short* text, unsigned int max_length, unsigned int& length,
		const char* buffer, unsigned int size);

	XMLReader()
	{
	}
};

#endif // XMLREADER_H
