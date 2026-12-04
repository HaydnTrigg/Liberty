#include "CommReferrable.h"
#include "INI_Reader.h"

/*
 * CommReferrable.cpp
 *
 * The out of line members of CommReferrable: the voice message id prefix
 * of something that can be spoken about.
 */

bool CommReferrable::HasVoiceInfo() const
{
	return msgIdPrefix.len != 0;
}

const TString<64>& CommReferrable::GetMsgIdPrefix() const
{
	return msgIdPrefix;
}

// msg_id_prefix = prefix
bool CommReferrable::read_comm_ini_data(INI_Reader& ini)
{
	if (ini.is_value("msg_id_prefix"))
	{
		msgIdPrefix = ini.get_value_string();
		return true;
	}
	return false;
}
