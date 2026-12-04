#include "TimeRequestHandler.h"

#include <stdio.h>
#include <string.h>
#include <time.h>

/*
 * TimeRequestHandler.cpp
 *
 * debuglib.dll - the DACOM "TimeReqeustHandler" component.
 *
 * Ported from the shipped debuglib.dll.
 */

GENRESULT TimeRequestHandler::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

/*
 * The page is one heading. As shipped, the line feed asctime() ends the time
 * with stays in it.
 */
GENRESULT TimeRequestHandler::HandleRequest(ICharStream* stream, const C8* request)
{
	unused(request);

	C8 page[256];
	C8 header[255];
	C8 text[32];
	time_t now;

	// "Www Mmm dd hh:mm:ss yyyy\n". The C runtime of the shipped DLL writes
	// the day of the month in two digits; today's pads it with a space.
	time(&now);
	strcpy(text, asctime(localtime(&now)));
	if (text[8] == ' ')
	{
		text[8] = '0';
	}

	sprintf(page, "<H1>The current date and time are: %s</H1>", text);

	stream->WriteLine("HTTP/1.0 200 OK");
	sprintf(header, "Content-Length: %d", (int)strlen(page));
	stream->WriteLine(header);
	stream->WriteLine("Content-Type: text/html");
	stream->WriteLine("");
	stream->Write(page, (S32)strlen(page));

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_timeRequestHandlerFactory = nullptr;

extern "C"
{
	/*
	 * Registers the TimeRequestHandler component factory with the component
	 * manager.
	 */
	void Register_TimeRequestHandler()
	{
		g_timeRequestHandlerFactory = RegisterDebugLibComponent<TimeRequestHandler>(CLSID_TimeRequestHandler);
	}

	/*
	 * Unregisters the TimeRequestHandler component factory.
	 */
	void Shutdown_TimeRequestHandler()
	{
		if (g_timeRequestHandlerFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_timeRequestHandlerFactory, CLSID_TimeRequestHandler);
			g_timeRequestHandlerFactory = nullptr;
		}
	}
}
