#include "HTMLText.h"

/*
 * HTMLText.cpp
 *
 * debuglib.dll - the DACOM "HTMLText" component.
 *
 * Ported from the shipped debuglib.dll.
 */

GENRESULT HTMLText::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

GENRESULT HTMLText::Write(ICharStream* stream)
{
	U32 length = (U32)text.length();

	if ((U32)stream->Write(text.c_str(), length) != length)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT HTMLText::GetLength(U32* length)
{
	*length = (U32)text.length();
	return GR_OK;
}

GENRESULT HTMLText::SetText(const C8* _text)
{
	text = _text;

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_htmlTextFactory = nullptr;

extern "C"
{
	/*
	 * Registers the HTMLText component factory with the component manager.
	 */
	void Register_HTMLText()
	{
		g_htmlTextFactory = RegisterDebugLibComponent<HTMLText>(CLSID_HTMLText);
	}

	/*
	 * Unregisters the HTMLText component factory.
	 */
	void Shutdown_HTMLText()
	{
		if (g_htmlTextFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_htmlTextFactory, CLSID_HTMLText);
			g_htmlTextFactory = nullptr;
		}
	}
}
