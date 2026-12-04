#pragma once

#ifndef RDLREADER_H
#define RDLREADER_H

/*
 * RDLReader.h
 *
 * The interface of the display list readers (XMLReader, BinaryRDLReader):
 * a list from a buffer or a file, or only the text of a buffer. No virtual
 * destructor; nothing of it is exported.
 */

class RenderDisplayList;

class RDLReader
{
public:
	virtual bool read_buffer(RenderDisplayList& list, const char* buffer, unsigned int size) = 0;
	virtual bool read_file(RenderDisplayList& list, const char* file_name) = 0;

	// The texts of the buffer's text nodes one after the other, as much as
	// fits 'max_length' characters with the terminator. (BinaryRDLReader does
	// not write 'length'.)
	virtual bool extract_text_from_buffer(unsigned short* text, unsigned int max_length, unsigned int& length,
		const char* buffer, unsigned int size) = 0;
};

#endif // RDLREADER_H
