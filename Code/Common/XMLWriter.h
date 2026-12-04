#pragma once

#ifndef XMLWRITER_H
#define XMLWRITER_H

#include "Common.h"
#include "RDLWriter.h"

/*
 * XMLWriter.h
 *
 * Writes a display list as XML: not implemented (both members return
 * false).
 */

class COMMON_DEC XMLWriter : public RDLWriter
{
public:
	virtual bool write_buffer(const RenderDisplayList& list, char* buffer, unsigned int size,
		unsigned int& written);
	virtual bool write_file(const RenderDisplayList& list, const char* file_name);

	XMLWriter()
	{
	}
};

#endif // XMLWRITER_H
