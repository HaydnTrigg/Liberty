#pragma once

#ifndef OPTION_SPEC_H
#define OPTION_SPEC_H

#include "Common.h"

/*
 * option_spec.h
 *
 * A name and the value it selects, for select_option_from_string.
 */

struct COMMON_DEC option_spec
{
	const char* name;
	unsigned long value;
};

// The value of the option named by the first token of 'text' (cut off at
// ",;/ ", compared without case); -1 when none matches. 'name' is not
// used for the answer.
COMMON_DEC unsigned long select_option_from_string(char* text, const option_spec* const specs, int count,
	const char* name);

#endif // OPTION_SPEC_H
