#include "HTMLGenericTag.h"

/*
 * HTMLGenericTag.cpp
 *
 * debuglib.dll - the DACOM "HTMLGenericTag" component.
 *
 * Ported from the shipped debuglib.dll.
 */

GENRESULT HTMLGenericTag::init(DACOMDESC* desc)
{
	unused(desc);

	return GR_OK;
}

/*
 * As shipped: the name is followed by a space also when there are no
 * attributes, and so is every attribute. Until a name or an attribute is
 * set there are no tags at all, and only the children are written.
 */
void HTMLGenericTag::buildTags(void)
{
	openTag = "<";
	openTag += name;
	openTag += " ";

	for (const auto& attribute : attributes)
	{
		openTag += attribute.first;
		openTag += "=\"";
		openTag += attribute.second;
		openTag += "\" ";
	}

	openTag += ">\n";

	closeTag = "</";
	closeTag += name;
	closeTag += ">\n";
}

GENRESULT HTMLGenericTag::Write(ICharStream* stream)
{
	U32 length = (U32)openTag.length();

	if ((U32)stream->Write(openTag.c_str(), length) != length)
	{
		return GR_GENERIC;
	}

	for (IHTMLNode* child : children)
	{
		GENRESULT result = child->Write(stream);

		if (result != GR_OK)
		{
			return result;
		}
	}

	length = (U32)closeTag.length();

	if ((U32)stream->Write(closeTag.c_str(), length) != length)
	{
		return GR_GENERIC;
	}

	return GR_OK;
}

GENRESULT HTMLGenericTag::GetLength(U32* length)
{
	U32 total = (U32)(openTag.length() + closeTag.length());

	for (IHTMLNode* child : children)
	{
		U32 childLength;
		GENRESULT result = child->GetLength(&childLength);

		if (result != GR_OK)
		{
			return result;
		}

		total += childLength;
	}

	*length = total;
	return GR_OK;
}

GENRESULT HTMLGenericTag::AddChild(IHTMLNode* child)
{
	children.push_back(child);

	return GR_OK;
}

GENRESULT HTMLGenericTag::RemoveChild(IHTMLNode* child)
{
	unused(child);

	return GR_NOT_IMPLEMENTED;
}

GENRESULT HTMLGenericTag::SetName(const C8* _name)
{
	name = _name;
	buildTags();

	return GR_OK;
}

GENRESULT HTMLGenericTag::SetAttribute(const C8* attribute, const C8* value)
{
	if (value == NULL)
	{
		return GR_NOT_IMPLEMENTED;
	}

	attributes[attribute] = value;
	buildTags();

	return GR_OK;
}

//--------------------------------------------------------------------------//
// Component registration
//--------------------------------------------------------------------------//
//
// DllMain (DllMain.cpp) calls these registration hooks.

// Factory registered with DACOM; retained so Shutdown can unregister it.
static IComponentFactory* g_htmlGenericTagFactory = nullptr;

extern "C"
{
	/*
	 * Registers the HTMLGenericTag component factory with the component
	 * manager.
	 */
	void Register_HTMLGenericTag()
	{
		g_htmlGenericTagFactory = RegisterDebugLibComponent<HTMLGenericTag>(CLSID_HTMLGenericTag);
	}

	/*
	 * Unregisters the HTMLGenericTag component factory.
	 */
	void Shutdown_HTMLGenericTag()
	{
		if (g_htmlGenericTagFactory != nullptr)
		{
			UnregisterComponentFactory(DACOM_LIBRARY_NAME, g_htmlGenericTagFactory, CLSID_HTMLGenericTag);
			g_htmlGenericTagFactory = nullptr;
		}
	}
}
