#include <ctype.h>
#include <locale.h>
#include <stdio.h>
#include <string.h>

#include <map>
#include <string>

#include <RendComp/ICamera.h>

#include "cmn/RenderMgr.h"
#include "Interface/UIPage.h"
#include "Interface/Win3D.h"

/*
 * Interface/UIPage.cpp
 *
 * The pages of the menus: the loader of a page's description (a control per
 * line of a text file), the page (its windows by name) and MasterWin, the
 * window that makes the page of its description when it is set up, fitted to
 * the screen's height (the menus of Interface/CharCreate.cpp and
 * Interface/Intro.cpp derive from it).
 */

namespace UIPage
{
	namespace
	{
		// Added to the depth of the screen's plane for a master window's page.
		const float PAGE_DEPTH_OFFSET = -1e-8f;

		// The aspect the loader gives its pages.
		const float PAGE_ASPECT = 1.3333f;

		// The model names of a text button's line that stand for the default
		// model and for none.
		const char DEFAULT_MODEL[] = "<default>";
		const char NO_MODEL[] = "<none>";

		// The windows of a page by name.
		class Page : public IUIPage
		{
		public:
			~Page() override
			{
				clear();
			}

			int get_count() override
			{
				return static_cast<int>(windows.size());
			}

			const char* get_name(int index) override
			{
				auto it = at(index);
				return it != windows.end() ? it->first.c_str() : nullptr;
			}

			Win3D* get_window(int index) override
			{
				auto it = at(index);
				return it != windows.end() ? it->second : nullptr;
			}

			Win3D* find(const char* name) override
			{
				auto it = windows.find(name);
				return it != windows.end() ? it->second : nullptr;
			}

			// The windows of the description made under the parent.
			bool init(const PageDesc* desc, const Transform& transform, Win3D* parent)
			{
				clear();
				aspect = desc->aspect;
				return create(desc->controls, parent, transform);
			}

		private:
			std::map<std::string, Win3D*>::iterator at(int index)
			{
				auto it = windows.begin();
				while (it != windows.end() && index-- != 0)
					++it;
				return it;
			}

			void clear()
			{
				for (auto& entry : windows)
					delete entry.second;
				windows.clear();
			}

			// The windows of a list of controls made under a parent window (and
			// those of their children under them), each placed by the
			// transform and its position on the page; false: a window could not
			// be made - otherwise what the last control's children gave.
			bool create(ControlDesc** descs, Win3D* parent, const Transform& transform)
			{
				bool result = true;
				if (descs == nullptr)
					return result;

				for (ControlDesc** p = descs; *p != nullptr; p++)
				{
					ControlDesc* desc = *p;
					Win3D* window = Win3D_CreateWindow(desc->name, desc->type, parent,
						reinterpret_cast<MsgArg>(desc->params));
					if (window == nullptr)
						return false;

					Transform place;
					place.set_identity();
					place.set_position(desc->x, desc->y, 0.0f);
					window->place(transform * place);
					windows[desc->name] = window;
					result = create(desc->children, window, transform);
				}
				return result;
			}

			std::map<std::string, Win3D*> windows;
			float aspect = 1.0f;
		};

		// A page made of a description under a parent window (nullptr: a
		// window could not be made).
		IUIPage* CreatePage(const PageDesc* desc, const Transform& transform, Win3D* parent)
		{
			Page* page = new Page;
			if (!page->init(desc, transform, parent))
			{
				delete page;
				return nullptr;
			}
			return page;
		}

		// Storage for count objects of the type, kept with the loader's
		// allocations (the records are plain data).
		template <class T>
		T* Allocate(Allocations& allocations, size_t count = 1)
		{
			T* p = static_cast<T*>(::operator new(sizeof(T) * count));
			allocations.add(p);
			return p;
		}

		char* CopyString(Allocations& allocations, const char* str)
		{
			size_t length = strlen(str);
			char* copy = Allocate<char>(allocations, length + 1);
			memcpy(copy, str, length + 1);
			return copy;
		}

		// Each char widened as it is, with its sign.
		wchar_t* CopyWideString(Allocations& allocations, const char* str)
		{
			size_t length = strlen(str);
			wchar_t* copy = Allocate<wchar_t>(allocations, length + 1);
			for (size_t i = 0; i <= length; i++)
				copy[i] = static_cast<wchar_t>(str[i]);
			return copy;
		}

		// A control's record with its parameters.
		template <class Params>
		Params* AddControl(Allocations& allocations, std::list<ControlDesc*>& controls, const char* type,
			const char* name, float x, float y, float width, float height)
		{
			ControlDesc* desc = Allocate<ControlDesc>(allocations);
			desc->height = height;
			desc->width = width;
			desc->x = x;
			desc->y = y;
			desc->children = nullptr;
			desc->type = CopyString(allocations, type);
			desc->name = CopyString(allocations, name);

			Params* params = Allocate<Params>(allocations);
			desc->params = params;
			params->width = width;
			params->height = height;
			controls.push_back(desc);
			return params;
		}
	}

	MasterWin::MasterWin(const PageDesc* desc) : desc(desc), page(nullptr)
	{
	}

	MasterWin::~MasterWin()
	{
		delete page;
		page = nullptr;
	}

	int MasterWin::get_count()
	{
		return page != nullptr ? page->get_count() : 0;
	}

	const char* MasterWin::get_name(int index)
	{
		return page != nullptr ? page->get_name(index) : nullptr;
	}

	Win3D* MasterWin::get_window(int index)
	{
		return page != nullptr ? page->get_window(index) : nullptr;
	}

	Win3D* MasterWin::find(const char* name)
	{
		return page != nullptr ? page->find(name) : nullptr;
	}

	// The page is as high as the screen, at the depth of the screen's plane.
	bool MasterWin::setup(Win3D* parent, MsgArg param)
	{
		Win3D::setup(parent, param);

		if (desc == nullptr)
			return false;

		ICamera* camera = Win3D_GetCamera();
		Vector topLeft;
		camera->screen_to_point(topLeft, 0.0f, 0.0f);
		Vector bottomRight;
		camera->screen_to_point(bottomRight, static_cast<float>(screenWidth), static_cast<float>(screenHeight));

		float height = topLeft.y - bottomRight.y;
		Transform transform(Vector(height, 0.0f, 0.0f), Vector(0.0f, height, 0.0f), Vector(0.0f, 0.0f, 1.0f));
		transform.set_position(0.0f, 0.0f, PAGE_DEPTH_OFFSET + topLeft.z);
		page = CreatePage(desc, transform, this);
		return page != nullptr;
	}

	void MasterWin::on_close()
	{
		delete page;
		page = nullptr;
		Win3D::on_close();
	}

	PageLoader::PageLoader()
	{
		memset(&page, 0, sizeof(page));
	}

	PageLoader::~PageLoader()
	{
		clear();
	}

	// The lines: "#" or a blank first column is a comment; then the type, the
	// name, x, y, width and height, and what the type takes (texts in quotes).
	bool PageLoader::load(const char* filename)
	{
		std::string locale = setlocale(LC_NUMERIC, nullptr);
		setlocale(LC_NUMERIC, "C");
		bool result = false;

		clear();

		FILE* file = fopen(filename, "rt");
		if (file != nullptr)
		{
			char line[256];
			char type[256];
			char name[256];
			char text[256];
			char model[256];
			float x, y, width, height;

			result = true;
			while (fgets(line, sizeof(line), file) != nullptr)
			{
				if (line[0] == '#' || isspace(static_cast<unsigned char>(line[0])))
					continue;
				if (sscanf(line, "%s", type) != 1)
					continue;

				text[0] = 0;

				if (strcmp(type, "UIStaticText") == 0 || strcmp(type, "UITextEdit") == 0)
				{
					int count = sscanf(line, "%s %s %f %f %f %f \"%[^\"]", type, name, &x, &y, &width, &height, text);
					if (count != 6 && count != 7)
					{
						result = false;
						break;
					}

					TextParams* params = AddControl<TextParams>(allocations, controls, type, name, x, y, width,
						height);
					params->text = CopyWideString(allocations, text);
				}
				else if (strcmp(type, "UITextMsgButton") == 0)
				{
					float message;
					model[0] = 0;
					int ids = 0;
					int count = sscanf(line, "%s %s %f %f %f %f \"%[^\"]\" %f \"%[^\"]\" %d", type, name, &x, &y,
						&width, &height, text, &message, model, &ids);
					if (count < 7 || count > 10)
					{
						result = false;
						break;
					}

					TextMsgButtonParams* params = AddControl<TextMsgButtonParams>(allocations, controls, type, name,
						x, y, width, height);
					params->text = CopyWideString(allocations, text);
					params->message = static_cast<int>(message);
					params->ids = ids;
					if (strcmp(model, NO_MODEL) == 0)
						params->model = nullptr;
					else if (model[0] != 0 && strcmp(model, DEFAULT_MODEL) != 0)
						params->model = CopyString(allocations, model);
					else
						params->model = DEFAULT_MODEL;
				}
				else if (strcmp(type, "UIListBox") == 0 || strcmp(type, "UIWinDeform") == 0 ||
					strcmp(type, "UIRichTextWin") == 0 || strcmp(type, "UIShipViewControl") == 0)
				{
					if (sscanf(line, "%s %s %f %f %f %f", type, name, &x, &y, &width, &height) != 6)
					{
						result = false;
						break;
					}

					AddControl<SizeParams>(allocations, controls, type, name, x, y, width, height);
				}
				else if (strcmp(type, "UIWinObject") == 0)
				{
					float distance;
					if (sscanf(line, "%s %s %f %f %f %f %f %s", type, name, &x, &y, &width, &height, &distance,
						text) != 8)
					{
						result = false;
						break;
					}

					WinObjectParams* params = AddControl<WinObjectParams>(allocations, controls, type, name, x, y,
						width, height);
					params->file = CopyString(allocations, text);
					params->distance = distance;
				}
				else if (strcmp(type, "UITable") == 0 || strcmp(type, "UIFastTable") == 0)
				{
					float rows, columns;
					if (sscanf(line, "%s %s %f %f %f %f %f %f", type, name, &x, &y, &width, &height, &rows,
						&columns) != 8)
					{
						result = false;
						break;
					}

					TableParams* params = AddControl<TableParams>(allocations, controls, type, name, x, y, width,
						height);
					params->columns = static_cast<unsigned int>(columns);
					params->rows = static_cast<unsigned int>(rows);
				}
				else if (strcmp(type, "UIScroll") == 0 || strcmp(type, "UICycle") == 0)
				{
					float first, last, pageSize, step;
					int horizontal = 0;
					int count = sscanf(line, "%s %s %f %f %f %f %f %f %f %f %d", type, name, &x, &y, &width,
						&height, &first, &last, &pageSize, &step, &horizontal);
					if (count != 10 && count != 11)
					{
						result = false;
						break;
					}

					ScrollParams* params = AddControl<ScrollParams>(allocations, controls, type, name, x, y, width,
						height);
					params->first = first;
					params->last = last;
					params->page = pageSize;
					params->step = step;
					params->horizontal = horizontal != 0;
				}
				else
				{
					result = false;
					break;
				}
			}

			fclose(file);

			if (result)
			{
				page.aspect = PAGE_ASPECT;
				page.controls = Allocate<ControlDesc*>(allocations, controls.size() + 1);

				ControlDesc** control = page.controls;
				for (ControlDesc* desc : controls)
					*control++ = desc;
				*control = nullptr;
			}
		}

		setlocale(LC_NUMERIC, locale.c_str());
		return result;
	}

	const PageDesc* PageLoader::get_page()
	{
		return &page;
	}
}
