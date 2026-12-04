#pragma once

#ifndef RDLWRITER_H
#define RDLWRITER_H

/*
 * RDLWriter.h
 *
 * The interface of the display list writers (XMLWriter, BinaryRDLWriter):
 * a list into a buffer ('written' the bytes written) or a file. No virtual
 * destructor; nothing of it is exported.
 */

class RenderDisplayList;

class RDLWriter
{
public:
	virtual bool write_buffer(const RenderDisplayList& list, char* buffer, unsigned int size,
		unsigned int& written) = 0;
	virtual bool write_file(const RenderDisplayList& list, const char* file_name) = 0;
};

#endif // RDLWRITER_H
