#pragma once

#ifndef TEXTFILE32_H
#define TEXTFILE32_H

#include "Common.h"
#include "FileMap.h"

/*
 * TextFile32.h
 *
 * A text file read line by line: a FileMap and the number of the line read
 * last. The constructor leaves the line number as it is; read_line counts
 * it.
 */

struct LineParser32;

struct COMMON_DEC TextFile32 : public FileMap
{
	TextFile32()
	{
	}

	unsigned int get_line_num() const
	{
		return line_num;
	}

	bool read_line(LineParser32& line);

	unsigned int line_num;
};

#endif // TEXTFILE32_H
