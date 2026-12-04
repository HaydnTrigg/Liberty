#include <stdlib.h>
#include <wchar.h>
#include <wctype.h>

#include <string>

#include <Windows.h>
#include <MsXml2.h>

#include <Core/Utf16.h>

#include "AttribStackNode.h"
#include "JustifyNode.h"
#include "ParagraphNode.h"
#include "PositionNode.h"
#include "RenderDisplayList.h"
#include "StyleNode.h"
#include "TextNode.h"
#include "TextRenderAttributes.h"
#include "TRANode.h"
#include "XMLReader.h"
#include "XMLWriter.h"

/*
 * XMLReader.cpp
 *
 * The XML form of a display list (RDLX), read with MSXML's SAX reader. The
 * elements become nodes of the list:
 *   RDL    the document
 *   TRA    attributes: mask / def / data numbers (the bits it sets, those
 *          of them taken from the defaults, the values), or color, font,
 *          bold, italic, underline values ("default": from the defaults)
 *   TEXT   its characters
 *   PARA   a paragraph
 *   POS    v / h, relV / relH
 *   STYLE  id
 *   JUST   loc (R right, C centre, else left)
 *   PUSH, POP  the default attributes
 *
 * The client initialises COM; MSXML 3's SAXXMLReader has to be registered.
 * Writing RDLX is not supported.
 */

namespace
{
	// The attributes' bits a TRA value sets.
	const unsigned int COLOR_BITS = 0xFFFFFF00;
	const unsigned int FACE_BITS = 0xF8;
	const unsigned int BOLD_BIT = 1;
	const unsigned int ITALIC_BIT = 2;
	const unsigned int UNDERLINE_BIT = 4;

	// The AttribStackNode operations of PUSH and POP.
	const AttribStackNode::Op PUSH_DEFAULTS = static_cast<AttribStackNode::Op>(0);
	const AttribStackNode::Op POP_DEFAULTS = static_cast<AttribStackNode::Op>(1);

	bool is(const wchar_t* name, int length, const wchar_t* literal)
	{
		return wcslen(literal) == static_cast<size_t>(length) && wcsncmp(name, literal, length) == 0;
	}

	// A hexadecimal digit's value (anything else 0).
	unsigned int hex_value(wchar_t c)
	{
		if (iswdigit(c))
		{
			return c - L'0';
		}
		if (c >= L'A' && c <= L'F')
		{
			return c - L'A' + 10;
		}
		if (c >= L'a' && c <= L'f')
		{
			return c - L'a' + 10;
		}
		return 0;
	}

	// A number: hexadecimal behind 0x, else decimal. (The shipped DLL read a
	// copy one character longer than the value; the port reads the value.)
	unsigned long get_int(const wchar_t* value, int length)
	{
		const std::wstring text(value, length);
		if (length > 2 && text[0] == L'0' && text[1] == L'x')
		{
			return wcstoul(text.c_str(), nullptr, 16);
		}
		return static_cast<unsigned long>(wcstol(text.c_str(), nullptr, 10));
	}

	// true / false; anything else is false, with a warning.
	bool get_bool(const wchar_t* value, int length)
	{
		if (is(value, length, L"true"))
		{
			return true;
		}
		if (!is(value, length, L"false"))
		{
			GENERAL_WARNING("Invalid boolean in RDLX file. Assuming false.\n");
		}
		return false;
	}

	// The six digits of a #rrggbb colour; anything else is white, with a
	// warning. As shipped, each pair is read low digit first.
	unsigned int get_hex_color(const wchar_t* digits, int length)
	{
		if (length != 6)
		{
			GENERAL_WARNING("Invalid color name in RDLX file. Assuming white.\n");
			return 0xFFFFFF;
		}
		const unsigned int r = (hex_value(digits[0]) + 16 * hex_value(digits[1])) & 0xFFFF;
		const unsigned int g = (hex_value(digits[2]) + 16 * hex_value(digits[3])) & 0xFFFF;
		const unsigned int b = (hex_value(digits[4]) + 16 * hex_value(digits[5])) & 0xFFFF;
		return r + (g << 8) + (b << 16);
	}

	// A colour by number (counted from 1) or one of eight names; anything else
	// is white, with a warning.
	unsigned int get_color(const wchar_t* value, int length)
	{
		struct NamedColor
		{
			const wchar_t* name;
			unsigned int color;
		};

		static const NamedColor COLORS[] =
		{
			{ L"gray", 0x808080 },
			{ L"blue", 0xE04848 },
			{ L"green", 0x1DBF3B },
			{ L"aqua", 0xE0C387 },
			{ L"red", 0x1D1DBF },
			{ L"fuchsia", 0xC20088 },
			{ L"yellow", 0x52EAF5 },
			{ L"white", 0xFFFFFF },
		};

		if (iswdigit(value[0]))
		{
			return get_int(value, length) - 1;
		}
		for (const NamedColor& named : COLORS)
		{
			if (is(value, length, named.name))
			{
				return named.color;
			}
		}
		GENERAL_WARNING("Invalid color name in RDLX file. Assuming white.\n");
		return 0xFFFFFF;
	}

	// The SAX content handler that fills the list. It is no COM object of its
	// own: AddRef and Release do nothing.
	class RDLXParser : public ISAXContentHandler
	{
	public:
		explicit RDLXParser(RenderDisplayList& list) : list(list)
		{
		}

		virtual ~RDLXParser()
		{
			if (reader != nullptr)
			{
				reader->Release();
				reader = nullptr;
			}
		}

		RDLXParser(const RDLXParser&) = delete;
		RDLXParser& operator=(const RDLXParser&) = delete;

		// The reader made, this its content handler.
		bool create()
		{
			if (FAILED(CoCreateInstance(__uuidof(SAXXMLReader), nullptr, CLSCTX_ALL, __uuidof(ISAXXMLReader),
				reinterpret_cast<void**>(&reader))))
			{
				return false;
			}
			return reader->putContentHandler(this) == S_OK;
		}

		// The document in memory: its bytes as a BSTR.
		bool parse(const char* buffer, unsigned int size)
		{
			VARIANT input;
			VariantInit(&input);
			input.vt = VT_BSTR;
			input.bstrVal = SysAllocStringByteLen(buffer, size);
			const HRESULT result = reader->parse(input);
			VariantClear(&input);
			return result == S_OK;
		}

		bool parse_file(const char* file_name)
		{
			wchar_t url[1000];
			mbstowcs(url, file_name, 999);
			return reader->parseURL(url) == S_OK;
		}

		HRESULT STDMETHODCALLTYPE QueryInterface(REFIID iid, void** object) override
		{
			if (iid == __uuidof(IUnknown) || iid == __uuidof(ISAXContentHandler))
			{
				*object = static_cast<ISAXContentHandler*>(this);
				return S_OK;
			}
			*object = nullptr;
			return E_NOINTERFACE;
		}

		ULONG STDMETHODCALLTYPE AddRef() override
		{
			return 0;
		}

		ULONG STDMETHODCALLTYPE Release() override
		{
			return 0;
		}

		HRESULT STDMETHODCALLTYPE putDocumentLocator(ISAXLocator*) override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE startDocument() override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE endDocument() override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE startPrefixMapping(const wchar_t*, int, const wchar_t*, int) override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE endPrefixMapping(const wchar_t*, int) override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE startElement(const wchar_t*, int, const wchar_t* name, int length, const wchar_t*, int,
			ISAXAttributes* attributes) override
		{
			if (is(name, length, L"RDL"))
			{
			}
			else if (is(name, length, L"TRA"))
			{
				add_attributes(attributes);
			}
			else if (is(name, length, L"TEXT"))
			{
				if (!in_text)
				{
					list.nodes.push_back(RDLNodePtr(TextNode()));
					in_text = true;
				}
			}
			else if (is(name, length, L"PARA"))
			{
				list.nodes.push_back(RDLNodePtr(ParagraphNode()));
			}
			else if (is(name, length, L"POS"))
			{
				PositionNode node;
				for_each_attribute(attributes, [&node](const wchar_t* attribute, int attribute_length, const wchar_t* value,
					int value_length)
				{
					if (is(attribute, attribute_length, L"v"))
					{
						node.set_pos_v(static_cast<float>(wcstol(value, nullptr, 10)));
					}
					else if (is(attribute, attribute_length, L"h"))
					{
						node.set_pos_h(static_cast<float>(wcstol(value, nullptr, 10)));
					}
					else if (is(attribute, attribute_length, L"relV"))
					{
						node.set_rel_v(get_bool(value, value_length));
					}
					else if (is(attribute, attribute_length, L"relH"))
					{
						node.set_rel_h(get_bool(value, value_length));
					}
				});
				list.nodes.push_back(RDLNodePtr(node));
			}
			else if (is(name, length, L"STYLE"))
			{
				StyleNode node;
				for_each_attribute(attributes, [&node](const wchar_t* attribute, int attribute_length, const wchar_t* value,
					int value_length)
				{
					if (is(attribute, attribute_length, L"id"))
					{
						node.set_style_id(static_cast<unsigned short>(get_int(value, value_length)));
					}
				});
				list.nodes.push_back(RDLNodePtr(node));
			}
			else if (is(name, length, L"JUST"))
			{
				JustifyNode node;
				for_each_attribute(attributes, [&node](const wchar_t* attribute, int attribute_length, const wchar_t* value, int)
				{
					if (is(attribute, attribute_length, L"loc"))
					{
						switch (value[0])
						{
						case L'R':
						case L'r':
							node.set_justify(JUSTIFY_RIGHT);
							break;
						case L'C':
						case L'c':
							node.set_justify(JUSTIFY_CENTER);
							break;
						default:
							node.set_justify(JUSTIFY_LEFT);
							break;
						}
					}
				});
				list.nodes.push_back(RDLNodePtr(node));
			}
			else if (is(name, length, L"PUSH"))
			{
				list.nodes.push_back(RDLNodePtr(AttribStackNode(PUSH_DEFAULTS)));
			}
			else if (is(name, length, L"POP"))
			{
				list.nodes.push_back(RDLNodePtr(AttribStackNode(POP_DEFAULTS)));
			}
			return S_OK;
		}

		// The end of a TEXT element ends its text.
		HRESULT STDMETHODCALLTYPE endElement(const wchar_t*, int, const wchar_t* name, int length, const wchar_t*, int) override
		{
			if (!is(name, length, L"RDL") && !is(name, length, L"TRA") && is(name, length, L"TEXT"))
			{
				in_text = false;
			}
			return S_OK;
		}

		// Inside a TEXT element the characters go to the list's last node, if
		// that is a TextNode.
		HRESULT STDMETHODCALLTYPE characters(const wchar_t* chars, int length) override
		{
			if (!list.nodes.empty() && in_text)
			{
				if (TextNode* node = *list.nodes.back().node)
				{
					node->append_text(AsU16(chars), length);
				}
			}
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE ignorableWhitespace(const wchar_t*, int) override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE processingInstruction(const wchar_t*, int, const wchar_t*, int) override
		{
			return S_OK;
		}

		HRESULT STDMETHODCALLTYPE skippedEntity(const wchar_t*, int) override
		{
			return S_OK;
		}

	private:
		template <class Function>
		static void for_each_attribute(ISAXAttributes* attributes, Function function)
		{
			int count;
			attributes->getLength(&count);
			for (int i = 0; i < count; i++)
			{
				const wchar_t* attribute;
				int attribute_length;
				const wchar_t* value;
				int value_length;
				attributes->getLocalName(i, &attribute, &attribute_length);
				attributes->getValue(i, &value, &value_length);
				function(attribute, attribute_length, value, value_length);
			}
		}

		// TRA: the bits it sets (mask), those of them that come from the
		// defaults (def) and the values (data).
		void add_attributes(ISAXAttributes* attributes)
		{
			TextRenderAttributes data;
			data.value = 0;
			unsigned int mask = 0;
			unsigned int def = 0;

			for_each_attribute(attributes, [&](const wchar_t* attribute, int attribute_length, const wchar_t* value,
				int value_length)
			{
				if (is(attribute, attribute_length, L"mask"))
				{
					mask = get_int(value, value_length);
					return;
				}
				if (is(attribute, attribute_length, L"def"))
				{
					def = get_int(value, value_length);
					return;
				}
				if (is(attribute, attribute_length, L"data"))
				{
					data.value = get_int(value, value_length);
					return;
				}

				const bool is_default = is(value, value_length, L"default");
				unsigned int bits = 0;
				if (is(attribute, attribute_length, L"color"))
				{
					bits = COLOR_BITS;
					if (value[0] == L'#')
					{
						data.color = get_hex_color(value + 1, value_length - 1);
						mask |= bits;
						return;
					}
					if (!is_default)
					{
						data.color = get_color(value, value_length);
					}
				}
				else if (is(attribute, attribute_length, L"font"))
				{
					bits = FACE_BITS;
					if (!is_default)
					{
						data.face = static_cast<unsigned char>(get_int(value, value_length) - 1);
					}
				}
				else if (is(attribute, attribute_length, L"bold"))
				{
					bits = BOLD_BIT;
					if (!is_default)
					{
						data.bold = get_bool(value, value_length);
					}
				}
				else if (is(attribute, attribute_length, L"italic"))
				{
					bits = ITALIC_BIT;
					if (!is_default)
					{
						data.italic = get_bool(value, value_length);
					}
				}
				else if (is(attribute, attribute_length, L"underline"))
				{
					bits = UNDERLINE_BIT;
					if (!is_default)
					{
						data.underline = get_bool(value, value_length);
					}
				}
				mask |= bits;
				if (is_default)
				{
					def |= bits;
				}
			});

			TRANode node;
			node.set_attributes(data, mask);
			node.set_default_mask(def);
			list.nodes.push_back(RDLNodePtr(node));
		}

		ISAXXMLReader* reader = nullptr;
		RenderDisplayList& list;
		bool in_text = false;
	};
}

bool XMLReader::read_buffer(RenderDisplayList& list, const char* buffer, unsigned int size)
{
	RDLXParser parser(list);
	return parser.create() && parser.parse(buffer, size);
}

bool XMLReader::read_file(RenderDisplayList& list, const char* file_name)
{
	RDLXParser parser(list);
	return parser.create() && parser.parse_file(file_name);
}

// Not supported.
bool XMLReader::extract_text_from_buffer(unsigned short*, unsigned int, unsigned int&, const char*, unsigned int)
{
	return false;
}

bool XMLWriter::write_buffer(const RenderDisplayList&, char*, unsigned int, unsigned int&)
{
	return false;
}

bool XMLWriter::write_file(const RenderDisplayList&, const char*)
{
	return false;
}
