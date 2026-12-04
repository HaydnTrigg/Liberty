#include "ContentInternal.h"

/*
 * ContentMessage.cpp
 *
 * How the content objects send each other their own messages
 * (CONTENT_MSG_*): through Server.dll's controller messages.
 */

int SendContentMessage(const unsigned int& controller, int msg, const void* data)
{
	return pub::Controller::_SendMessage(controller, msg, data);
}
