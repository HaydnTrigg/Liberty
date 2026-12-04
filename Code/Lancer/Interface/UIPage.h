#pragma once

#ifndef LANCER_INTERFACE_UIPAGE_H
#define LANCER_INTERFACE_UIPAGE_H

#include <list>
#include <set>

#include "Interface/Event.h"
#include "Interface/Win3D.h"

/*
 * Interface/UIPage.h
 *
 * The pages of the menus: a page is a set of windows made from a
 * description, a text file of one control per line (PageLoader), kept as
 * ControlDesc records. A MasterWin is the window that owns such a page; the
 * menus of Interface/Intro.cpp and Interface/CharCreate.cpp derive from it
 * and keep their PageLoader as a member.
 *
 * The parameters of the control types (ControlDesc::params) are what the
 * type's window gets as the param of its setup() (Interface/UIWin.h,
 * Interface/UIScroll.h, Interface/UIFastTable.h read them; WinControl's
 * create_scroll and create_text_edit fill them too).
 */

namespace UIPage
{
	// A control of a page: what Win3D_CreateWindow gets (the type, the name,
	// the parent, the params).
	struct ControlDesc
	{
		char* type;				// the window type: the line's first word ("UIStaticText" ...)
		void* params;			// the type's parameters (below)
		char* name;				// the window's name: the line's second word
		float x;				// the position on the page
		float y;
		float width;
		float height;
		ControlDesc** children;	// the controls inside it (null-terminated; the loader makes none)
	};

	// A page.
	struct PageDesc
	{
		float aspect;			// (the loader's: 1.3333)
		ControlDesc** controls;	// null-terminated
	};

	// The parameters of the control types. All start with the control's size.

	// UIListBox, UIWinDeform, UIRichTextWin, UIShipViewControl
	struct SizeParams
	{
		float width;
		float height;
	};

	// UIStaticText, UITextEdit
	struct TextParams : SizeParams
	{
		const wchar_t* text;
	};

	// UITextMsgButton
	struct TextMsgButtonParams : TextParams
	{
		int message;			// what the button's parent is told with
		unsigned int ids;		// an infocard in place of the text (0: none)
		const char* model;		// a model behind the text (nullptr: none; "<default>": the default one;
								// "<none>": none)
	};

	// UIWinObject
	struct WinObjectParams : SizeParams
	{
		const char* file;		// the model
		float distance;			// the box's distance it is placed for
	};

	// UITable, UIFastTable
	struct TableParams : SizeParams
	{
		unsigned int rows;
		unsigned int columns;
	};

	// UIScroll, UICycle
	struct ScrollParams : SizeParams
	{
		float first;
		float last;
		float page;
		float step;
		bool horizontal;
	};

	// The blocks a loader allocated (plain storage: ControlDescs, params,
	// strings), freed with the set.
	class Allocations : public std::set<void*>
	{
	public:
		~Allocations()
		{
			free();
		}

		void add(const void* p)
		{
			insert(const_cast<void*>(p));
		}

		void free()
		{
			iterator it = begin();
			while (it != end())
			{
				::operator delete(*it);
				it = erase(it);
			}
		}
	};

	// A page's description read from a text file.
	class PageLoader
	{
	public:
		PageLoader();
		~PageLoader();

		// A control per line: its type, name, position and size, and what
		// the type takes; false: the file could not be opened, or a line is
		// not of a known form.
		bool load(const char* filename);
		const PageDesc* get_page();

		void clear()
		{
			allocations.free();
			controls.clear();
			page = PageDesc();
		}

		std::list<ControlDesc*> controls;
		PageDesc page;
		Allocations allocations;
	};

	// The windows of a page.
	class IUIPage
	{
	public:
		virtual ~IUIPage()
		{
		}

		virtual int get_count() = 0;
		virtual const char* get_name(int index) = 0;		// a window's name (nullptr: no such window)
		virtual Win3D* get_window(int index) = 0;
		virtual Win3D* find(const char* name) = 0;			// (nullptr: none)
	};

	// The window of a page: makes the page of its description when it is set
	// up, as high as the screen.
	struct MasterWin : public Win3D, public IUIPage, public Event::Handler
	{
		MasterWin(const PageDesc* desc);
		~MasterWin() override;

		// Win3D
		bool setup(Win3D* parent, MsgArg param) override;	// false: no description, or the page could not be made
		void on_close() override;

		// IUIPage: the page's (none before setup())
		int get_count() override;
		const char* get_name(int index) override;
		Win3D* get_window(int index) override;
		Win3D* find(const char* name) override;

		// Event::Handler: not handled
		bool handle(int event) override
		{
			return false;
		}

		const PageDesc* desc;
		IUIPage* page;			// (nullptr until setup())
	};

	// A window of the page as the menus keep them (find's result).
	template <class T>
	struct WinPtr
	{
		WinPtr() : window(nullptr)
		{
		}

		WinPtr& operator=(Win3D* win)
		{
			window = static_cast<T*>(win);
			return *this;
		}

		T* operator->() const
		{
			return window;
		}

		operator T*() const
		{
			return window;
		}

		T* window;
	};
}

#endif // LANCER_INTERFACE_UIPAGE_H
