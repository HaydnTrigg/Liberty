#include <math.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <wchar.h>

#include <list>
#include <map>
#include <vector>

#include <windows.h>

#include <Common/Common.h>
#include <Common/INI_Reader.h>
#include <Common/TString.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>

#include "Config.h"
#include "PixelFormat.h"
#include "Interface/Win3D.h"
#include "cmn/EngineCamera.h"
#include "cmn/Font.h"
#include "cmn/OpenGL.h"
#include "cmn/QuadCache.h"
#include "cmn/RenderMgr.h"
#include "cmn/RenderStates.h"
#include "cmn/RGBA.h"

/*
 * cmn/Font.cpp
 *
 * The game's text. A FontString renders its text with GDI into a bitmap of
 * 256 x 256 pixels and copies it, tile by tile, into 16-bit textures (1555,
 * the alpha bit set where the text is) taken from a pool; a
 * FontNumberString draws the characters "-.0123456789MK%/" from one such
 * string per font (its FontEntry). The quads go into the quad cache's "font"
 * group. The fonts (FontImp) are the [TrueType] sections of the font files:
 * a face and a height as a fraction of the screen height.
 *
 * Everything measured depends on the screen size: Font_Reset starts a new
 * font generation, and the fonts, strings and blocks remake themselves at
 * their next use.
 */

namespace
{
	// The characters a number string can show (the index of one is its
	// place in the font entry).
	const char NUMBER_CHARS[] = "-.0123456789MK%/";
	const int NUMBER_CHAR_COUNT = sizeof(NUMBER_CHARS);	// the terminator included

	// The size of the bitmap the strings are drawn into.
	const unsigned int BITMAP_SIZE = 256;

	// The colour of a string's shadow.
	const RGBA SHADOW_COLOR(8, 8, 8, 255);

	// The most lines a text block lays out.
	const unsigned int MAX_LAYOUT_LINES = 1024;

	// The fonts' generation (never 0).
	int generation = 1;

	// The colour of the text drawn next.
	RGBA textColor;

	QuadGroup fontGroup("font");

	// The colour of a quad of text: the colour with the alpha of the text
	// colour (A8R8G8B8).
	DWORD QuadColor(const RGBA& color)
	{
		return textColor.a << 24 | color.r << 16 | color.g << 8 | color.b;
	}

	// The next power of two (from 128 up when above 64).
	unsigned int NextPow2(unsigned int n)
	{
		if (!(n & (n - 1)))
		{
			return n;
		}

		unsigned int i = n > 64 ? 128 : 1;
		while (i < n)
		{
			i <<= 1;
		}

		return i;
	}

	uintptr_t TextureHandle(IRP_TEXTUREHANDLE handle)
	{
		return reinterpret_cast<uintptr_t>(handle);
	}

	// The bitmap the strings are drawn into by GDI (white text on black, a
	// transparent background).
	struct FontBitmap
	{
		void init()
		{
			width = BITMAP_SIZE;
			height = BITMAP_SIZE;
			bmi = static_cast<BITMAPINFO*>(malloc(sizeof(BITMAPINFOHEADER) + width * height * sizeof(U16)));
			bits = reinterpret_cast<char*>(bmi) + sizeof(BITMAPINFOHEADER);
			memset(bmi, 0, sizeof(BITMAPINFOHEADER));
			bmi->bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
			bmi->bmiHeader.biBitCount = 16;
			bmi->bmiHeader.biPlanes = 1;
			bmi->bmiHeader.biCompression = BI_RGB;
			bmi->bmiHeader.biSizeImage = width * height * sizeof(U16);
			bmi->bmiHeader.biWidth = width;
			bmi->bmiHeader.biHeight = -static_cast<int>(height);

			HDC dc = GetDC(nullptr);
			hdc = CreateCompatibleDC(dc);
			hbm = CreateCompatibleBitmap(dc, width, height);
			GetDIBits(hdc, hbm, 0, 1, nullptr, bmi, DIB_RGB_COLORS);
			ReleaseDC(nullptr, dc);

			old = SelectObject(hdc, hbm);
			SetTextAlign(hdc, TA_LEFT | TA_TOP);
			SetBkColor(hdc, RGB(0, 0, 0));
			SetBkMode(hdc, TRANSPARENT);
			SetTextColor(hdc, RGB(255, 255, 255));
		}

		void release()
		{
			free(bmi);
			bmi = nullptr;
			SelectObject(hdc, old);
			DeleteObject(hbm);
			DeleteDC(hdc);
		}

		HBITMAP hbm;
		HGDIOBJ old;					// the bitmap the DC had
		void* bits;						// behind the header in bmi's block
		BITMAPINFO* bmi;
		HDC hdc;
		unsigned int width;
		unsigned int height;
	};

	FontBitmap bitmap;

	// A texture of a FontString: one tile of its text. The tiles of a string
	// are a grid, linked in rows.
	struct FontTexture
	{
		// The width of the textures of a row / the height of the rows (first
		// tiles).
		unsigned int total_width() const
		{
			unsigned int total = 0;
			for (const FontTexture* t = this; t; t = t->next)
			{
				total += t->width;
			}

			return total;
		}

		unsigned int total_height() const
		{
			unsigned int total = 0;
			for (const FontTexture* t = this; t; t = t->below)
			{
				total += t->height;
			}

			return total;
		}

		IRP_TEXTUREHANDLE handle = nullptr;
		unsigned int width = 0;			// the texture (a power of two)
		unsigned int height = 0;
		unsigned int text_height = 0;	// the height of the text drawn into the grid (first tile)
		unsigned int x = 0;				// where the tile lies in the text
		unsigned int y = 0;
		unsigned int used_width = 0;	// the part of the texture the text uses
		unsigned int used_height = 0;
		FontTexture* next = nullptr;	// the next tile of the row
		FontTexture* below = nullptr;	// the first tile of the next row (first tiles only)
	};

	// The textures no string uses at the moment.
	struct FontTexturePool
	{
		// A texture of at least width x height: a free one, or a new one of
		// powers of two (16-bit 1555).
		FontTexture* get(unsigned int width, unsigned int height)
		{
			for (auto i = free.begin(); i != free.end(); ++i)
			{
				FontTexture* t = *i;
				if (t->width >= width && t->height >= height)
				{
					free.erase(i);
					return t;
				}
			}

			FontTexture* t = new FontTexture;
			PixelFormatID pf(16, 5, 5, 5, 1);
			t->width = NextPow2(width);
			t->height = NextPow2(height);
			if (DALib::Pipeline->create_texture(t->width, t->height, &pf.pf, 1, 0, &t->handle) != GR_OK)
			{
				(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "FontString - failed to create texture");
				delete t;
				return nullptr;
			}

			memory += t->width * t->height * sizeof(U16);
			return t;
		}

		// A grid of tiles back to the pool.
		void release(FontTexture* list)
		{
			FontTexture* row = list;
			while (row)
			{
				FontTexture* t = row;
				row = row->below;
				while (t)
				{
					FontTexture* p = t;
					t = t->next;
					p->below = nullptr;
					p->next = nullptr;
					free.push_back(p);
				}
			}
		}

		// The free textures destroyed.
		void clear()
		{
			for (FontTexture* t : free)
			{
				if (DALib::Pipeline)
				{
					DALib::Pipeline->destroy_texture(t->handle);
					memory -= t->width * t->height * sizeof(U16);
				}

				delete t;
			}

			free.clear();
		}

		std::vector<FontTexture*> free;
		int memory = 0;					// bytes of all textures made
	};

	FontTexturePool pool;

	// Selects a GDI object into a DC and puts the previous one back when it
	// goes out of scope.
	struct ScopedSelectObject
	{
		ScopedSelectObject(HDC hdc, HGDIOBJ object) : hdc(hdc)
		{
			old = SelectObject(hdc, object);
		}

		~ScopedSelectObject()
		{
			SelectObject(hdc, old);
		}

		ScopedSelectObject(const ScopedSelectObject&) = delete;
		ScopedSelectObject& operator=(const ScopedSelectObject&) = delete;

		HDC hdc;
		HGDIOBJ old;
	};

	// A string of one font, rendered into textures.
	struct FontString final : public Font::String
	{
		FontString()
		{
			set_shadow_color(SHADOW_COLOR);
		}

		~FontString()
		{
			release_textures();
			text.destroy();
		}

		int AddRef() override
		{
			return ++refs;
		}

		int Release() override
		{
			const int result = --refs;
			if (result <= 0)
			{
				delete this;
			}

			return result;
		}

		void set_font(IFont* f) override
		{
			if (font != f)
			{
				release_textures();
				stamp = 0;
				font = f;
			}
		}

		IFont* get_font() const override
		{
			return font;
		}

		const wchar_t* get_text() const override
		{
			return text.str;
		}

		void set_text(const wchar_t* s) override
		{
			if (text != s)
			{
				release_textures();
				text.assign(s);
				stamp = 0;
			}
		}

		// The size of the text (asked from the font when the fonts changed).
		TextSize get_size() override
		{
			if (stamp != generation)
			{
				stamp = generation;
				if (font)
				{
					const TextSize s = font->get_size(text.str, -1);
					if (s.width != size.width || s.height != size.height)
					{
						release_textures();
						size = s;
					}
				}
			}

			return size;
		}

		void set_shadow_color(const RGBA& color) override
		{
			shadow_color = color;
			set_shadow(true);
		}

		void set_shadow(bool on) override
		{
			shadow = on;
		}

		void draw(const float* pos, float left, float right) override;

		bool render(bool exact);

		void release_textures()
		{
			if (textures)
			{
				pool.release(textures);
				textures = nullptr;
			}
		}

		// The textures, rendered if they are not up to date.
		FontTexture* get_textures(bool exact)
		{
			if (stamp != generation)
			{
				release_textures();
			}

			if (!textures)
			{
				render(exact);
			}

			return textures;
		}

		// Whether the textures hold the text at 'height'; textures that are a
		// smaller grid than 'grid' are let go of.
		bool textures_hold(const TextSize& grid, unsigned int height)
		{
			if (!textures)
			{
				return false;
			}

			if (textures->total_width() < grid.width || textures->total_height() < grid.height)
			{
				release_textures();
			}
			else if (textures->text_height == height)
			{
				return true;
			}

			return false;
		}

		WString text;
		IFont* font = nullptr;
		int refs = 1;
		FontTexture* textures = nullptr;
		TextSize size;					// of the text (font->get_size)
		int stamp = 0;					// the font generation 'size' is for
		RGBA shadow_color;
		bool shadow = false;
	};

	// The characters of a font that the number strings draw: one FontString
	// of them and where each one lies in its texture.
	struct FontEntry
	{
		FontEntry(IFont* font) : font(font)
		{
		}

		~FontEntry()
		{
			reset();
		}

		int Release()
		{
			const int result = --refs;
			if (result <= 0)
			{
				delete this;
			}

			return result;
		}

		// The string of the font's characters (made on first use; null if it
		// cannot be rendered).
		FontString* get_string();

		// The string and its characters' places for the current font
		// generation.
		void update();

		int get_width(int c)
		{
			update();
			return widths[c];
		}

		const QuadRect& get_uv(int c)
		{
			update();
			return uv[c];
		}

		// The string let go of (made again when it is drawn).
		void reset()
		{
			if (string)
			{
				string->Release();
				string = nullptr;
			}

			stamp = 0;
		}

		FontString* string = nullptr;
		int stamp = 0;					// the font generation the widths are for
		// One more than the characters: update measures the string's whole
		// buffer, a character more than the text and its terminator. (As
		// shipped the last width overran into uv[0], which update then
		// overwrites.)
		int widths[NUMBER_CHAR_COUNT + 1];
		QuadRect uv[NUMBER_CHAR_COUNT];
		IFont* font;
		int refs = 1;
	};

	// A number string: draws its characters from the font's FontEntry.
	struct FontNumberString final : public Font::NumberString
	{
		FontNumberString()
		{
			set_shadow_color(SHADOW_COLOR);
		}

		~FontNumberString()
		{
			if (entry)
			{
				release_entry();
			}
		}

		int AddRef() override
		{
			return ++refs;
		}

		int Release() override
		{
			const int result = --refs;
			if (result <= 0)
			{
				delete this;
			}

			return result;
		}

		void set_font(IFont* f) override
		{
			if (font != f)
			{
				font = f;
				if (entry)
				{
					release_entry();
				}

				stamp = 0;
			}
		}

		IFont* get_font() const override
		{
			return font;
		}

		const wchar_t* get_text() const override
		{
			return L"";
		}

		void set_text(const wchar_t* text) override
		{
		}

		TextSize get_size() override;

		void set_shadow_color(const RGBA& color) override
		{
			shadow_color = color;
			set_shadow(true);
		}

		void set_shadow(bool on) override
		{
			shadow = on;
		}

		void draw(const float* pos, float left, float right) override;
		void print_float(float value, int decimals, char suffix) override;
		void print_int(int value, char suffix) override;
		void print(const char* format, ...) override;

		void release_entry();

		std::vector<unsigned char> chars;	// indices into the font's characters
		IFont* font = nullptr;
		int refs = 1;
		RGBA shadow_color;
		bool shadow = false;
		int stamp = 0;					// the font generation 'size' is for
		TextSize size;
		FontEntry* entry = nullptr;
	};

	// The text of the number strings' strings (the terminator included in
	// its size: FontEntry::update measures it too).
	WString numberText(L"-.0123456789MK%/");

	// The font entries by font.
	std::map<IFont*, FontEntry*> entries;

	// The font's entry, with a reference (made on first use).
	FontEntry* GetEntry(IFont* font)
	{
		if (!font)
		{
			return nullptr;
		}

		FontEntry*& entry = entries.insert({ font, nullptr }).first->second;
		if (!entry)
		{
			entry = new FontEntry(font);
		}
		else
		{
			entry->refs++;
		}

		return entry;
	}

	// The strings of the font entries let go of.
	void ResetEntries()
	{
		for (auto& e : entries)
		{
			if (e.second)
			{
				e.second->reset();
			}
		}
	}

	// What FontImp::init makes a font of (the font files' [TrueType]
	// sections give the face and the height; nothing sets the three flags).
	struct FontDesc
	{
		const char* face = nullptr;		// the GDI face name (font =)
		float height = 0.0f;			// fixed_height = (a fraction of the screen height)
		bool bold = false;
		bool italic = false;
		bool underline = false;
	};

	// A font of the font files. The GDI font is made for the fixed height on
	// the screen plus an offset per screen width: the offset brings the
	// width of a sample line on the screen to what the font has at 600
	// pixels on a screen 800 wide (measured once per width). As shipped the
	// GDI font and the DC are not deleted when the font is let go of.
	struct FontImp final : public IFont
	{
		~FontImp()
		{
			release();
		}

		const char* get_name() const override
		{
			return name;
		}

		const char* get_nickname() const override
		{
			return nickname;
		}

		float get_fixed_height() const override
		{
			return height;
		}

		HFONT get_hfont() override
		{
			validate();
			return hfont;
		}

		const LOGFONTA* get_logfont() override
		{
			validate();
			return &logfont;
		}

		float get_char_width(wchar_t c) override;

		// The height of the GDI font (without one: the height it was read
		// with).
		int get_height() override
		{
			validate();
			if (hfont)
			{
				return metrics.tmHeight;
			}

			return get_pixel_height();
		}

		int get_pixel_height() const override
		{
			return pixel_height;
		}

		TextSize get_size(const wchar_t* text, int length) override;
		int count_fit(unsigned int width, const wchar_t* text, int length) override;
		int get_widths(const wchar_t* text, int length, int* widths) override;

		bool init(const FontDesc& desc);
		bool make_font(int pixels);

		// The GDI font and the DC forgotten.
		void release()
		{
			hfont = nullptr;
			hdc = nullptr;
			stamp = 0;
		}

		void set_nickname(const char* s)
		{
			if (!name.len)
			{
				name = s;
			}

			nickname = s;
		}

		// The width of a character in the GDI font (selected into the DC);
		// FALSE: GDI failed.
		BOOL char_width(UINT c, int& width)
		{
			width = 0;
			return GetCharWidth32W(hdc, c, c, &width);
		}

		// The width of the sample line in the font made for 'pixels', a
		// fraction of a screen width.
		float get_ratio(int pixels, int width)
		{
			const wchar_t sample[] = L"In the beginning the Earth was without form and void.";
			make_font(pixels);
			const TextSize size = get_size(sample, -1);
			return static_cast<float>(size.width) / width;
		}

		int find_offset(float h, int width, int screen_height, float target);
		int get_offset();

		// The GDI font made for the screen (once per font generation).
		void validate()
		{
			if (stamp != generation)
			{
				stamp = generation;
				const float pixels = get_fixed_height() * screenHeight;
				const int offset = get_offset();
				make_font(static_cast<int>(floor(offset + pixels + 0.5)));
			}
		}

		TString<64> nickname;			// the font files' nickname
		TString<64> name;
		TString<64> face;				// the GDI face name
		float height = 0.0f;			// a fraction of the screen height
		int pixel_height = 0;			// the font's height in pixels when it was read
		HDC hdc = nullptr;				// a memory DC the font is selected into
		LOGFONTA logfont = {};
		HFONT hfont = nullptr;
		int font_height = 0;			// the lfHeight hfont was made for
		TEXTMETRICA metrics = {};		// of hfont
		int stamp = 0;					// the font generation hfont is for
		std::map<int, int> offsets;		// the pixel height's offset per screen width
	};

	std::list<FontImp> fonts;

	bool FontString::render(bool exact)
	{
		if (!font)
		{
			return false;
		}

		// The grid of textures: as big as the text, or powers of two that
		// must fit into the bitmap.
		TextSize tex = get_size();
		const TextSize size = tex;
		if (!exact)
		{
			tex.width = NextPow2(size.width);
			tex.height = NextPow2(size.height);
			if (tex.width > bitmap.width || tex.height > bitmap.height)
			{
				return false;
			}
		}

		if (textures_hold(tex, size.height))
		{
			return true;
		}

		if (!textures)
		{
			FontTexture* first = nullptr;
			FontTexture* row = nullptr;
			for (int h = tex.height; h > 0; h -= bitmap.height)
			{
				const unsigned int th = static_cast<unsigned int>(h) < bitmap.height ? h : bitmap.height;
				FontTexture* prev = nullptr;
				for (int w = tex.width; w > 0; w -= bitmap.width)
				{
					FontTexture* t = pool.get(static_cast<unsigned int>(w) < bitmap.width ? w : bitmap.width, th);
					if (!prev)
					{
						if (!first)
						{
							first = t;
						}
						else
						{
							row->below = t;
						}

						row = t;
					}
					else
					{
						prev->next = t;
					}

					prev = t;
					t->x = tex.width - w;
					t->y = tex.height - h;
				}
			}

			textures = first;
			if (!first)
			{
				return false;
			}
		}

		// The text drawn into the bitmap once per tile, moved so that the
		// tile's part lies at its origin, and copied into the tile.
		bool ok = true;
		FontTexture* row = textures;
		ScopedSelectObject select(bitmap.hdc, font->get_hfont());
		for (int h = size.height; h > 0; h -= bitmap.height)
		{
			const unsigned int th = static_cast<unsigned int>(h) < bitmap.height ? h : bitmap.height;
			FontTexture* t = row;
			for (int w = size.width; w > 0; t = t->next, w -= bitmap.width)
			{
				const unsigned int tw = static_cast<unsigned int>(w) < bitmap.width ? w : bitmap.width;
				t->used_width = tw;
				t->used_height = th;

				RECT rect = { 0, 0, static_cast<LONG>(tw), static_cast<LONG>(th) };
				if (!ExtTextOutW(bitmap.hdc, -static_cast<int>(t->x), -static_cast<int>(t->y), ETO_OPAQUE, &rect, text, text.length(), nullptr))
				{
					(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "FontString - ExtTextOutW failed.\n");
					ok = false;
				}
				else if (ok)
				{
					SelectObject(bitmap.hdc, bitmap.old);
					GetDIBits(bitmap.hdc, bitmap.hbm, 0, bitmap.height, bitmap.bits, bitmap.bmi, DIB_RGB_COLORS);
					SelectObject(bitmap.hdc, bitmap.hbm);

					const U16* src = static_cast<const U16*>(bitmap.bits);
					RPLOCKDATA lock;
					lock.pf = PF_UNKNOWN;
					if (DALib::Pipeline->lock_texture(t->handle, 0, &lock) == GR_OK)
					{
						U8* dst = static_cast<U8*>(lock.pixels);
						for (unsigned int y = 0; y < th; y++)
						{
							// The alpha bit where the text is.
							U16* pixels = reinterpret_cast<U16*>(dst);
							for (unsigned int x = 0; x < tw; x++)
							{
								pixels[x] = src[x] | ((src[x] != 0) << 15);
							}

							src += bitmap.width;
							dst += lock.pitch;
						}

						DALib::Pipeline->unlock_texture(t->handle, 0);
					}
					else
					{
						(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_WARNING), "%s(%d) : *** WARNING: %s", __FILE__, __LINE__, "FontString - Could not lock texture.");
						ok = false;
					}
				}
			}

			row = row->below;
		}

		if (ok)
		{
			textures->text_height = size.height;
		}

		return ok;
	}

	// The text at pos (whole pixels; 'left' / 'right' pixels of it cut off)
	// with its shadow.
	void FontString::draw(const float* pos, float left, float right)
	{
		if (!GetConfigOption(CONFIG_TEXT))
		{
			return;
		}

		if (!text.str || !*text.str)
		{
			return;
		}

		// The shadow lies one pixel off (two above 800 pixels).
		const float offset = static_cast<float>((screenWidth > 800) + 1);
		float p[2] = { floorf(pos[0]), floorf(pos[1]) };
		const TextSize text_size = get_size();
		int clip_left = 0;
		int clip_right = screenWidth - 1;
		const int cut_left = static_cast<int>(floor(left));
		const int cut_right = static_cast<int>(floor(right));
		if (cut_right > 0 || cut_left > 0)
		{
			clip_right = static_cast<int>(p[0] - cut_left + text_size.width - cut_right);
			if (clip_right < 0)
			{
				clip_right = 0;
			}

			if (clip_right > screenWidth - 1)
			{
				clip_right = screenWidth - 1;
			}

			if (cut_left > 0)
			{
				clip_left = static_cast<int>(p[0]);
				p[0] -= cut_left;
				if (clip_left < 0)
				{
					clip_left = 0;
				}
			}
		}

		QuadCache::SetGroup(fontGroup);
		for (FontTexture* row = get_textures(true); row; row = row->below)
		{
			for (FontTexture* t = row; t; t = t->next)
			{
				const float x0 = t->x + p[0] - 0.5f;
				const float y0 = t->y + p[1] - 0.5f;
				QuadRect uv = { 0.0f, 0.0f, static_cast<float>(t->used_width) / static_cast<float>(t->width), static_cast<float>(t->used_height) / static_cast<float>(t->height) };
				QuadImage image = {};
				image.texture = TextureHandle(t->handle);
				QuadCache::Batch* batch = QuadCache::GetBatch(image, 2, false);
				QuadRect r = { x0, y0, t->used_width + x0, t->used_height + y0 };
				QuadRect s = { r.x0 + offset, r.y0 + offset, r.x1 + offset, r.y1 + offset };
				if (!QuadCache::Clip(&r.x0, &r.x1, &uv.x0, &uv.x1, static_cast<float>(clip_left), static_cast<float>(clip_right), r.x1 - r.x0 + 1.0f))
				{
					continue;
				}

				// As shipped a tile off the screen vertically ends the
				// string.
				if (!QuadCache::Clip(&r.y0, &r.y1, &uv.y0, &uv.y1, 0.0f, static_cast<float>(screenHeight - 1), r.y1 - r.y0 + 1.0f))
				{
					return;
				}

				if (shadow)
				{
					QuadRect suv = { 0.0f, 0.0f, static_cast<float>(t->used_width) / static_cast<float>(t->width), static_cast<float>(t->used_height) / static_cast<float>(t->height) };
					if (QuadCache::Clip(&s.x0, &s.x1, &suv.x0, &suv.x1, static_cast<float>(clip_left), static_cast<float>(clip_right), s.x1 - s.x0 + 1.0f) &&
						QuadCache::Clip(&s.y0, &s.y1, &suv.y0, &suv.y1, 0.0f, static_cast<float>(screenHeight - 1), s.y1 - s.y0 + 1.0f))
					{
						batch->add_quad(s, suv, QuadColor(shadow_color));
					}
				}

				batch->add_quad(r, uv, QuadColor(textColor));
			}
		}
	}

	FontString* FontEntry::get_string()
	{
		if (!string)
		{
			string = static_cast<FontString*>(Font::CreateString());
			string->set_font(font);
			string->text.assign(numberText.str, numberText.size);
			if (!string->get_textures(false))
			{
				string->Release();
				string = nullptr;
			}
		}

		return string;
	}

	void FontEntry::update()
	{
		if (stamp == generation)
		{
			return;
		}

		FontString* s = get_string();
		if (!s)
		{
			return;
		}

		stamp = generation;
		FontTexture* t = s->get_textures(false);
		if (!t)
		{
			return;
		}

		// The characters lie side by side in the first texture.
		s->get_font()->get_widths(s->get_text(), s->text.size, widths);
		const float v = static_cast<float>(t->used_height) / static_cast<float>(t->height);
		float u = 0.0f;
		float x = 0.0f;
		for (int i = 0; i < NUMBER_CHAR_COUNT; i++)
		{
			x += widths[i];
			const float u1 = x / t->width;
			uv[i].x0 = u;
			uv[i].y0 = 0.0f;
			uv[i].x1 = u1;
			uv[i].y1 = v;
			u = u1;
		}
	}

	// The characters at pos (whole pixels) with their shadow; 'left' and
	// 'right' are not used.
	void FontNumberString::draw(const float* pos, float left, float right)
	{
		if (chars.empty())
		{
			return;
		}

		if (!entry)
		{
			entry = GetEntry(font);
		}

		FontEntry* e = entry;
		if (!e)
		{
			return;
		}

		FontString* s = e->get_string();
		if (!s)
		{
			return;
		}

		FontTexture* t = s->get_textures(false);
		if (!t)
		{
			return;
		}

		QuadCache::SetGroup(fontGroup);
		const float offset = static_cast<float>((screenWidth > 800) + 1);
		const float x = static_cast<float>(floor(pos[0]) - 0.5);
		const float y = static_cast<float>(floor(pos[1]) - 0.5);
		QuadImage image = {};
		image.texture = TextureHandle(t->handle);
		QuadCache::Batch* batch = QuadCache::GetBatch(image, 2, true);
		e->update();
		const TextSize text_size = get_size();

		QuadRect r = { x, y, text_size.width + x + offset, text_size.height + y + offset };
		QuadRect uv = { 0.0f, e->uv[0].y0, 1.0f, e->uv[0].y1 };
		if (!QuadCache::Clip(&r.y0, &r.y1, &uv.y0, &uv.y1, 0.0f, static_cast<float>(screenHeight - 1), r.y1 - r.y0 + 1.0f))
		{
			return;
		}

		if (!QuadCache::Clip(&r.x0, &r.x1, &uv.x0, &uv.x1, 0.0f, static_cast<float>(screenWidth - 1), r.x1 - r.x0 + 1.0f))
		{
			return;
		}

		// The characters left of the clipped rectangle are skipped, the first
		// one past its right end ends the string.
		float cx = x;
		for (unsigned char index : chars)
		{
			const float w = static_cast<float>(e->get_width(index));
			const QuadRect& cuv = e->get_uv(index);
			const float x0 = cx;
			cx += w;
			if (x0 < r.x0)
			{
				continue;
			}

			if (cx >= r.x1)
			{
				return;
			}

			if (shadow)
			{
				QuadRect sr = { x0 + offset, r.y0 + offset, cx + offset, r.y1 };
				QuadRect suv = { cuv.x0, uv.y0, cuv.x1, uv.y1 };
				if (QuadCache::Clip(&sr.x0, &sr.x1, &suv.x0, &suv.x1, 0.0f, static_cast<float>(screenWidth - 1), sr.x1 - sr.x0 + 1.0f))
				{
					batch->add_quad(sr, suv, QuadColor(shadow_color));
				}
			}

			const QuadRect cr = { x0, r.y0, cx, r.y1 - offset };
			const QuadRect cuv2 = { cuv.x0, uv.y0, cuv.x1, uv.y1 };
			if (cr.y1 >= r.y0)
			{
				batch->add_quad(cr, cuv2, QuadColor(textColor));
			}
		}
	}

	// The characters of a printf (the ones of NUMBER_CHARS; any other shows
	// as '-').
	void FontNumberString::print(const char* format, ...)
	{
		static bool numbersReady = false;
		static char numberIndex[256];

		char buffer[64];
		va_list args;
		va_start(args, format);
		int length = _vsnprintf(buffer, sizeof(buffer) - 1, format, args);
		va_end(args);
		if (length < 0)
		{
			length = sizeof(buffer) - 1;
		}

		buffer[length] = 0;
		chars.reserve(length);
		chars.resize(0);

		if (!numbersReady)
		{
			numbersReady = true;
			memset(numberIndex, 0, sizeof(numberIndex));
			for (int i = 0; i < NUMBER_CHAR_COUNT; i++)
			{
				numberIndex[static_cast<unsigned char>(NUMBER_CHARS[i])] = static_cast<char>(i);
			}
		}

		for (const char* p = buffer; *p; p++)
		{
			chars.push_back(numberIndex[static_cast<unsigned char>(*p)]);
		}

		stamp = 0;
	}

	void FontNumberString::print_float(float value, int decimals, char suffix)
	{
		char format[10];
		_snprintf(format, sizeof(format), "%%.%df%c", decimals, suffix);
		print(format, value);
	}

	void FontNumberString::print_int(int value, char suffix)
	{
		print("%d%c", value, suffix);
	}

	// Drops the reference to the font entry (the entry goes with the last
	// one).
	void FontNumberString::release_entry()
	{
		auto i = entries.find(entry->font);
		const int count = entry->Release();
		entry = nullptr;
		if (i != entries.end() && count <= 0)
		{
			entries.erase(i);
		}
	}

	// The size of the characters: the font's height, the sum of their
	// widths.
	TextSize FontNumberString::get_size()
	{
		if (stamp != generation)
		{
			stamp = generation;
			size.width = 0;
			size.height = 0;
			if (!entry)
			{
				entry = GetEntry(font);
			}

			FontEntry* e = entry;
			FontString* s = e ? e->get_string() : nullptr;
			if (s)
			{
				size.height = s->get_size().height;
				for (unsigned char c : chars)
				{
					size.width += e->get_width(c);
				}
			}
		}

		return size;
	}

	// The font made from a description: the name, the LOGFONT
	// (DEFAULT_CHARSET, TrueType precision, antialiased), a memory DC, the
	// height, the GDI font for the screen; the pixel height kept.
	bool FontImp::init(const FontDesc& desc)
	{
		release();

		face = desc.face;

		memset(&logfont, 0, sizeof(logfont));
		logfont.lfWeight = desc.bold ? FW_BOLD : FW_NORMAL;
		logfont.lfCharSet = DEFAULT_CHARSET;
		logfont.lfOutPrecision = OUT_TT_PRECIS;
		logfont.lfClipPrecision = CLIP_DEFAULT_PRECIS;
		logfont.lfQuality = ANTIALIASED_QUALITY;
		logfont.lfPitchAndFamily = DEFAULT_PITCH | FF_DONTCARE;
		strncpy(logfont.lfFaceName, face, LF_FACESIZE - 1);
		logfont.lfFaceName[LF_FACESIZE - 1] = 0;
		logfont.lfItalic = desc.italic ? TRUE : FALSE;
		logfont.lfUnderline = desc.underline ? TRUE : FALSE;
		logfont.lfStrikeOut = FALSE;

		if (!hdc)
		{
			hdc = CreateCompatibleDC(nullptr);
		}

		height = desc.height;
		validate();
		pixel_height = metrics.tmHeight;
		name.format("%s,%d", desc.face, pixel_height);
		return true;
	}

	// The GDI font made for a height in pixels, selected into the DC and its
	// metrics read (false: it could not be made).
	bool FontImp::make_font(int pixels)
	{
		if (hfont)
		{
			if (font_height == pixels || pixels == metrics.tmHeight)
			{
				return true;
			}

			DeleteObject(hfont);
			hfont = nullptr;
		}

		logfont.lfHeight = pixels;
		hfont = CreateFontIndirectA(&logfont);
		if (!hfont)
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: failed to create font %s height=%d\n", __FILE__, __LINE__, static_cast<const char*>(nickname), pixels);
			return false;
		}

		font_height = pixels;
		SelectObject(hdc, hfont);
		GetTextMetricsA(hdc, &metrics);
		stamp = generation;
		return true;
	}

	// The offset of the pixel height (from the height on a screen of
	// 'screen_height') that brings the ratio of the sample line to the
	// target: stepped from the first height up or down until the ratio
	// passes it (stepping down, not below 5 pixels).
	int FontImp::find_offset(float h, int width, int screen_height, float target)
	{
		int offset = 0;
		const int pixels = static_cast<int>(floor(screen_height * h + 0.5));
		float ratio = get_ratio(pixels, width);
		const int step = ratio > target ? -1 : 1;
		while (fabs(ratio - target) > 0.001 && static_cast<unsigned int>(get_height()) <= static_cast<unsigned int>(pixels + offset))
		{
			ratio = get_ratio(pixels + step + offset, width);
			if (step > 0)
			{
				if (ratio > target)
				{
					break;
				}

				offset += step;
				continue;
			}

			offset += step;
			if (ratio <= target)
			{
				break;
			}

			if (pixels + offset <= 4)
			{
				break;
			}
		}

		return offset;
	}

	// The offset of the pixel height for the screen width (found once per
	// width; the font in use is made again after the search).
	int FontImp::get_offset()
	{
		if (height == 0.0f)
		{
			return 0;
		}

		auto it = offsets.find(screenWidth);
		if (it != offsets.end())
		{
			return it->second;
		}

		const bool had = hfont != nullptr;
		const int old = font_height;
		const int pixels = static_cast<int>(floor(height * 600.0f + 0.5));
		const float target = get_ratio(pixels, 800);
		const int offset = find_offset(height, screenWidth, screenHeight, target);
		offsets[screenWidth] = offset;
		if (had)
		{
			make_font(old);
		}

		return offset;
	}

	// The size of a text (length -1: up to the terminator; 0 x 0: none, or
	// the measure failed). (The shipped code added the characters' widths
	// instead on Windows versions before NT 5.)
	TextSize FontImp::get_size(const wchar_t* text, int length)
	{
		validate();
		if (!text || !length)
		{
			return TextSize(0, 0);
		}

		HDC dc = hdc;
		const HGDIOBJ old = SelectObject(dc, hfont);
		if (length == -1)
		{
			length = static_cast<int>(wcslen(text));
		}

		SIZE size;
		TextSize result(0, 0);
		if (GetTextExtentPoint32W(hdc, text, length, &size))
		{
			result = TextSize(size.cx, size.cy);
		}

		SelectObject(dc, old);
		return result;
	}

	float FontImp::get_char_width(wchar_t c)
	{
		validate();
		HDC dc = hdc;
		const HGDIOBJ old = SelectObject(dc, hfont);
		int width;
		char_width(c, width);
		SelectObject(dc, old);
		return static_cast<float>(width);
	}

	// The widths of the characters of a text (length -1: up to the
	// terminator); their sum.
	int FontImp::get_widths(const wchar_t* text, int length, int* widths)
	{
		validate();
		int total = 0;
		HDC dc = hdc;
		const HGDIOBJ old = SelectObject(dc, hfont);
		if (length == -1)
		{
			length = static_cast<int>(wcslen(text));
		}

		for (int i = 0; i < length; i++)
		{
			int width;
			char_width(text[i], width);
			total += width;
			widths[i] = width;
		}

		SelectObject(dc, old);
		return total;
	}

	// The characters of a text (length -1: up to the terminator) that fit
	// into a width.
	int FontImp::count_fit(unsigned int width, const wchar_t* text, int length)
	{
		validate();
		int count = 0;
		unsigned int used = 0;
		const unsigned int chars = length == -1 ? static_cast<unsigned int>(wcslen(text)) : length;
		HDC dc = hdc;
		const HGDIOBJ old = SelectObject(dc, hfont);
		for (unsigned int i = 0; i < chars && used < width; i++)
		{
			int w;
			char_width(text[i], w);
			if (used + w > width)
			{
				break;
			}

			count++;
			used += w;
		}

		SelectObject(dc, old);
		return count;
	}

	// The text cut into lines that fit into 'width' pixels, at spaces / tabs
	// and at line feeds (CR / LF are left out of the lines); a word wider
	// than a whole line is cut where it overflows. At most 'max' lines are
	// kept; 'count' gets their number.
	void WrapText(IFont* font, const wchar_t* text, float width, WString* lines, int* count, int max)
	{
		// What ends a word.
		enum
		{
			WORD_SPACE,					// a space or tab
			WORD_LINE_FEED,
			WORD_TEXT_END,
			WORD_TOO_WIDE				// the line's width
		};

		wchar_t line[4096];
		const wchar_t* p = text;
		int left = static_cast<int>(wcslen(text));
		int n = 0;
		while (left > 0)
		{
			bool full = false;
			bool first = true;
			float room = width;
			wchar_t* out = line;
			do
			{
				// The next word: its characters, its width and what ends it
				// (the space or line feed belongs to it).
				int chars = 0;
				float wordWidth = 0.0f;
				bool end = false;
				int kind = -1;
				do
				{
					const wchar_t c = p[chars];
					const float w = font->get_char_width(c);
					if (c == 0)
					{
						kind = WORD_TEXT_END;
						break;
					}

					if (c == '\r' || c == '\n')
					{
						kind = WORD_LINE_FEED;
						end = true;
					}
					else if (c == ' ' || c == '\t')
					{
						kind = WORD_SPACE;
						end = true;
					}
					else if (!(wordWidth + w <= room) && !(first && chars == 0))
					{
						// (A line's first word takes at least one character,
						// even one wider than the line.)
						kind = WORD_TOO_WIDE;
						break;
					}

					wordWidth += w;
					chars++;
				}
				while (!end);

				// A word that does not fit goes to the next line, unless it
				// is the line's first: then it is cut.
				if (first || kind != WORD_TOO_WIDE)
				{
					for (int i = 0; i < chars; i++, p++)
					{
						if (*p != '\r' && *p != '\n')
						{
							*out++ = *p;
						}
					}

					*out = 0;
					room -= wordWidth;
					left -= chars;
				}

				if (kind != WORD_SPACE)
				{
					full = true;
				}

				first = false;
			}
			while (!full);

			if (n < max)
			{
				lines[n].assign(line);
				n++;
			}
		}

		*count = n;
	}
}

void TextBox::draw(Font::String* str, float left, float right)
{
	const TextSize size = str->get_size();
	float pos[2];
	switch (halign)
	{
	case ALIGN_CENTER:
		pos[0] = (w - size.width) * 0.5f + x;
		break;

	case ALIGN_FAR:
		pos[0] = w + x - size.width;
		break;

	default:
		pos[0] = x;
		break;
	}

	switch (valign)
	{
	case ALIGN_CENTER:
		pos[1] = (h - size.height) * 0.5f + y;
		break;

	case ALIGN_FAR:
		pos[1] = h + y - size.height;
		break;

	default:
		pos[1] = y;
		break;
	}

	str->draw(pos, left, right);
}

void TextBox::draw(TextBlock* text, float left, float right)
{
	if (!text)
	{
		return;
	}

	// Each line in a box of the line's height below the one before. As
	// shipped the box keeps the last line's position afterwards.
	const float x0 = x;
	const float y0 = y;
	text->set_max_width(static_cast<unsigned int>(w));
	if (text->stamp != generation)
	{
		text->layout();
	}

	const unsigned int count = static_cast<unsigned int>(text->lines.size());
	for (unsigned int i = 0; i < count; i++)
	{
		Font::String* str = text->lines[i].str;
		if (str)
		{
			const TextSize size = str->get_size();
			x = x0;
			y = i * size.height + y0;
			draw(str, left, right);
		}
	}
}

TextBlock::TextBlock() : max_lines(0x7FFF), font(nullptr), stamp(0), max_width(0x7FFF), wrap(false)
{
}

void TextBlock::clear()
{
	text.destroy();
	lines.clear();
	stamp = 0;
}

TextSize TextBlock::get_size()
{
	if (stamp != generation)
	{
		layout();
	}

	return size;
}

int TextBlock::get_line_count()
{
	if (stamp != generation)
	{
		layout();
	}

	return static_cast<int>(lines.size());
}

void TextBlock::set_size(float size, float distance)
{
	float d = fabsf(distance);
	if (d < 0.001f)
	{
		d = 1.0f;
	}

	const float width = interfaceCamera.hpc / interfaceCamera.znear * (interfaceCamera.znear / d) * size;
	set_max_width(static_cast<unsigned int>(floor(width + 0.5)));
}

Font::String* TextBlock::get_line(unsigned int index, bool number)
{
	Font::String* str = nullptr;
	if (index < lines.size())
	{
		if (lines[index].number == number)
		{
			str = lines[index].str;
		}
		else
		{
			lines[index].str->Release();
			lines[index].str = nullptr;
		}
	}

	if (!str)
	{
		if (number)
		{
			str = new FontNumberString;
		}
		else
		{
			str = new FontString;
		}

		str->set_font(font);
	}

	if (index < lines.size())
	{
		lines[index].str = str;
		lines[index].number = number;
	}
	else
	{
		lines.push_back(Line(str, number));
		str->Release();
	}

	return str;
}

void TextBlock::measure()
{
	size.width = 0;
	size.height = 0;
	for (Line& line : lines)
	{
		const TextSize s = line.str->get_size();
		if (s.width > size.width)
		{
			size.width = s.width;
		}

		size.height += s.height;
	}
}

void TextBlock::layout()
{
	stamp = generation;
	if (!text.str || !*text.str || !font)
	{
		return;
	}

	int count = 0;
	if (wrap)
	{
		// The lines without their trailing spaces (the first character
		// stays).
		std::vector<WString> split(MAX_LAYOUT_LINES);
		const int max = max_lines < MAX_LAYOUT_LINES ? max_lines : MAX_LAYOUT_LINES;
		WrapText(font, text.str, static_cast<float>(max_width), split.data(), &count, max);
		for (int i = 0; i < count; i++)
		{
			Font::String* str = get_line(i, false);
			wchar_t* s = split[i].str;
			for (int n = static_cast<int>(wcslen(s)); n > 1; )
			{
				if (s[--n] != ' ')
				{
					break;
				}

				s[n] = 0;
			}

			str->set_text(split[i]);
		}
	}
	else
	{
		// One line, if any character fits.
		if (font->count_fit(max_width, text.str, -1) > 0)
		{
			count = 1;
			get_line(0, false)->set_text(text.str);
		}
	}

	lines.resize(count);
	measure();
}

void TextBlock::set_text(const wchar_t* s)
{
	if (text != s)
	{
		if (!text.empty())
		{
			clear();
		}

		text.assign(s);
		stamp = 0;
	}
}

void TextBlock::set_number(const char* s)
{
	if (!text.empty())
	{
		clear();
	}

	static_cast<Font::NumberString*>(get_line(0, true))->print(s);
	measure();
}

Font::String* Font::CreateString()
{
	return new FontString;
}

ScreenPoint Font::SizeToScreen(float w, float h, float distance)
{
	float d = fabsf(distance);
	if (d < 0.001f)
	{
		d = 1.0f;
	}

	const float scale = interfaceCamera.znear / d;
	ScreenPoint size;
	size.x = interfaceCamera.hpc / interfaceCamera.znear * scale * w;
	size.y = -(interfaceCamera.vpc / interfaceCamera.znear * scale * h);
	return size;
}

ScreenPoint Font::ToScreen(const Vector& point)
{
	ScreenPoint screen;
	float z;
	if (!interfaceCamera.point_to_screen(screen.x, screen.y, z, point))
	{
		screen.x = 0;
		screen.y = 0;
	}

	return screen;
}

void Font::SetColor(const RGBA& color)
{
	textColor = color;
}

QuadGroup Font::SetGroup(QuadGroup group)
{
	const QuadGroup previous = fontGroup;
	fontGroup = group;
	return previous;
}

IFont* Font::FindFont(const char* nickname)
{
	for (FontImp& font : fonts)
	{
		if (!_stricmp(font.get_nickname(), nickname))
		{
			return &font;
		}
	}

	return nullptr;
}

int Font_ReadFile(const char* file, IFileSystem* fs)
{
	int count = 0;
	char path[MAX_PATH];
	GetFileSysPath(path, file, fs);

	INI_Reader ini;
	if (!ini.open(path, false))
	{
		return count;
	}

	while (ini.read_header())
	{
		if (!ini.is_header("TrueType"))
		{
			continue;
		}

		TString<128> nickname;
		TString<128> font;
		float fixedHeight = 0.0f;
		while (ini.read_value())
		{
			if (ini.is_value("nickname"))
			{
				// As shipped: every value of the line, comma separated.
				nickname = ini.get_value_string();
			}
			else if (ini.is_value("font"))
			{
				font = ini.get_value_string(0);
			}
			else if (ini.is_value("fixed_height"))
			{
				fixedHeight = ini.get_value_float(0);
			}
		}

		FontImp& f = fonts.emplace_back();
		f.set_nickname(nickname);

		FontDesc desc;
		desc.face = font;
		desc.height = fixedHeight;
		if (f.init(desc))
		{
			count++;
		}
		else
		{
			(*FDUMP)(ErrorCode(ERR_GENERAL, SEV_ERROR), "%s(%d) : *** ERROR: failed to create FONT font %s", __FILE__, __LINE__, static_cast<const char*>(nickname));
		}
	}

	return count;
}

void Font_Shutdown()
{
	bitmap.release();
	fonts.clear();
	pool.clear();
	ResetEntries();
	QuadCache::Clear();
}

void Font_Flush()
{
	glMatrixMode(GL_PROJECTION);
	glPushProjection();
	glOrthoScreen();

	U32 magFilter, minFilter;
	DALib::Pipeline->get_texture_stage_state(0, D3DTSS_MAGFILTER, &magFilter);
	DALib::Pipeline->get_texture_stage_state(0, D3DTSS_MINFILTER, &minFilter);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MAGFILTER, D3DTEXF_POINT);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MINFILTER, D3DTEXF_POINT);

	ScopedRenderState zfunc(DALib::Pipeline, D3DRS_ZFUNC, D3DCMP_ALWAYS);
	ScopedRenderState zwrite(DALib::Pipeline, D3DRS_ZWRITEENABLE, FALSE);
	QuadCache::Flush(DALib::Pipeline, fontGroup);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MAGFILTER, magFilter);
	DALib::Pipeline->set_texture_stage_state(0, D3DTSS_MINFILTER, minFilter);
	glPopProjection();
}

void Font_Reset(int width, int height)
{
	if (++generation == 0)
	{
		generation = 1;
	}

	ResetEntries();
	bitmap.release();
	bitmap.init();
}
