#include "GenericDebugMessage.h"

#include <new>
#include <string.h>

/*
 * GenericDebugMessage.cpp
 *
 * debuglib.dll - the DACOM "GenericDebugMessage" component.
 *
 * Ported from the shipped debuglib.dll.
 */

GENRESULT GenericDebugMessage::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

const C8* GenericDebugMessage::GetName(void)
{
	return CLSID_GenericDebugMessage;
}

GENRESULT GenericDebugMessage::GetSize(U32* _size)
{
	*_size = size;
	return GR_OK;
}

GENRESULT GenericDebugMessage::GetData(void* buffer, U32 bufferSize, U32* _size)
{
	if (bufferSize < size)
	{
		return GR_OUT_OF_SPACE;
	}

	memcpy(buffer, data.get(), size);
	*_size = size;
	return GR_OK;
}

GENRESULT GenericDebugMessage::SetData(const void* _data, U32 _size)
{
	data.reset(new (std::nothrow) C8[_size]);
	size = 0;

	if (data == nullptr)
	{
		return GR_OUT_OF_MEMORY;
	}

	size = _size;
	memcpy(data.get(), _data, _size);
	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_genericDebugMessageFactory = nullptr;

extern "C"
{
	/*
	 * Registers the GenericDebugMessage component factory with the component
	 * manager.
	 */
	void Register_GenericDebugMessage()
	{
		g_genericDebugMessageFactory = RegisterDebugLibComponent<GenericDebugMessage>(CLSID_GenericDebugMessage);
	}

	/*
	 * Unregisters the GenericDebugMessage component factory.
	 */
	void Shutdown_GenericDebugMessage()
	{
		if (g_genericDebugMessageFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_genericDebugMessageFactory, CLSID_GenericDebugMessage);
			g_genericDebugMessageFactory = nullptr;
		}
	}
}
