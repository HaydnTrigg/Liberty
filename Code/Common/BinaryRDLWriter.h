#pragma once

#ifndef BINARYRDLWRITER_H
#define BINARYRDLWRITER_H

#include "Common.h"
#include "RDLWriter.h"

/*
 * BinaryRDLWriter.h
 *
 * Writes a display list in its binary form: the nodes as chunks. write_file
 * is not implemented (false).
 */

class COMMON_DEC BinaryRDLWriter : public RDLWriter
{
public:
	virtual bool write_buffer(const RenderDisplayList& list, char* buffer, unsigned int size,
		unsigned int& written);
	virtual bool write_file(const RenderDisplayList& list, const char* file_name);

	BinaryRDLWriter()
	{
	}
};

#endif // BINARYRDLWRITER_H
