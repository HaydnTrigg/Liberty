#pragma once

#ifndef COMMREFERRABLE_H
#define COMMREFERRABLE_H

#include "Common.h"
#include "TString.h"

/*
 * CommReferrable.h
 *
 * Something the comm (voice) system can talk about: goods, ships, systems.
 * It has the prefix of the voice message ids that name it (0x48 bytes). The
 * copy constructor and operator= are the implicit ones (operator= assigns
 * the prefix's text).
 */

class INI_Reader;

struct COMMON_DEC CommReferrable
{
	virtual bool HasVoiceInfo() const;
	virtual const TString<64>& GetMsgIdPrefix() const;
	virtual bool read_comm_ini_data(INI_Reader& ini);

	CommReferrable()
	{
	}

	TString<64> msgIdPrefix;			// the voice message id prefix (read_comm_ini_data)
};

#endif // COMMREFERRABLE_H
