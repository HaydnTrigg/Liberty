#pragma once

#ifndef LANCER_INTERFACE_UIFASTTABLE_H
#define LANCER_INTERFACE_UIFASTTABLE_H

#include <vector>

#include <Common/RenderDisplayList.h>
#include <x86math/3dMath.h>

#include "Interface/RegKeyStack.h"
#include "Interface/RichTextWin.h"
#include "nn/ToolTip.h"

/*
 * Interface/UIFastTable.h
 *
 * The tables (Interface/UIFastTable.cpp; the class names are the shipped
 * ones): a grid of rich text cells whose rows can be selected and whose rows'
 * and columns' edges can be dragged, and the same with a scroll bar
 * (UIScrollTable). The intro's server and character lists and the chat use
 * them. The rows' and columns' places can be kept in the registry
 * (UITableState).
 */

class UIScroll;
struct WinEvent;

// The commands a table sends its parent (handle_command, arg1 the table; the
// clicks have ListBox's values).
enum
{
	TABLE_CLICKED			= 0xF001,	// arg2: the cell under the mouse (the row << 16 | the column)
	TABLE_DOUBLECLICKED		= 0xF002,	// arg2: the row
	TABLE_SELECTED			= 0x300D	// arg2: the row (another one than before)
};

// Where a table's rows and columns are, as the game keeps them in the
// registry: the values "Rows" and "Columns" of the key on top, the floats as
// binary data.
struct UITableState
{
	bool save(RegKeyStack& key);
	bool load(RegKeyStack& key);

	std::vector<float> rows;
	std::vector<float> columns;
};

class UIFastTable : public BaseRichTextWin
{
public:
	// What a row's data derives from (ChatControl::RowData, the intro's
	// character and server rows): counted from 1, deleted when the last
	// reference is given up.
	class RefCounter
	{
	public:
		RefCounter()
		{
			count = 1;
		}

		virtual ~RefCounter()
		{
		}

		void add_ref()
		{
			count++;
		}

		// The count left.
		unsigned int release()
		{
			if (count > 0)
				count--;
			if (count == 0)
			{
				count = 1;
				delete this;
				return 0;
			}
			return count;
		}

		unsigned int count;
	};

	// A reference to a row's data.
	struct RefPtr
	{
		RefPtr()
		{
			ptr = nullptr;
		}

		~RefPtr()
		{
			clear();
		}

		void clear()
		{
			if (ptr)
			{
				ptr->release();
				ptr = nullptr;
			}
		}

		RefPtr& operator=(const RefPtr& other)
		{
			clear();
			if ((ptr = other.ptr) != nullptr)
				ptr->add_ref();
			return *this;
		}

		// A row given new data takes a reference of its own: the caller
		// releases the one it made (`row->data = data; data->release();`).
		RefCounter* operator=(RefCounter* p)
		{
			if (ptr != p)
			{
				clear();
				if ((ptr = p) != nullptr)
					ptr->add_ref();
			}
			return ptr;
		}

		RefCounter* ptr;
	};

	// A row. The copy does not take the group, the assignment does.
	struct Row
	{
		Row()
		{
			highlight = selectable = true;
			line = true;
			group = 0;
		}

		Row(const Row& other)
		{
			highlight = other.highlight;
			selectable = other.selectable;
			line = other.line;
			group = 0;
			data = other.data;
		}

		Row& operator=(const Row& other) = default;

		bool highlight;					// the row under the mouse is marked
		bool selectable;				// (with highlight) a click selects the row
		bool line;						// the line above the row is drawn
		int group;						// the rows next to each other of one group (not 0) are marked together
		RefPtr data;
	};

	// A cell: its text, and the text as layout_lines laid it out for the
	// cell's rectangle.
	struct Cell
	{
		Cell()
		{
			span = false;
		}

		RenderDisplayList text;
		RenderDisplayList layout;
		bool span;						// the cell reaches to the table's right edge
	};

	// What setup's param points to (Interface/UIPage.cpp reads it
	// from a page's description).
	struct Create
	{
		float width;
		float height;
		unsigned int rows;
		unsigned int columns;
	};

	// What the tool tips are for (set_tip_mode).
	enum
	{
		TIP_TABLE,						// the window's own (BaseRichTextWin's)
		TIP_COLUMN,
		TIP_ROW,						// get_row_tip
		TIP_CELL						// get_cell_tip
	};

	// An empty table: the lines and the frame drawn, the rows and columns
	// draggable, the selection as bars, the tool tip the window's own, two
	// pixels of margin in the cells.
	UIFastTable();

	~UIFastTable() override
	{
	}

	// The point (seen from the camera) on the table.
	bool hit_test(const Vector& mouse) override;
	void move_to(const Vector& position) override;
	void place(const Transform& transform) override;
	bool setup(Win3D* parent, MsgArg param) override;
	void update() override;
	void draw() override;
	// The mouse left the table.
	void on_mouse_leave(const Vector& mouse) override;
	// Selection, dragging an edge, the clicks to the parent.
	bool on_mouse_button(const WinEvent* event) override;
	bool layout_lines() override;
	// The window's, unless the table has its own.
	ToolTipInfo* get_tool_tip() override;

	void set_column_lines(bool value);				// the lines between the columns drawn
	void set_border(bool left, bool right, bool top, bool bottom);	// the sides of the frame drawn
	void set_header_rows(unsigned int row);			// the columns' lines start below this row
	void set_selection_bar(bool value);				// the selected and the marked row are bars
	bool clear_cell(unsigned int row, unsigned int column);

	// A cell's text, for the caller to fill (update_cell afterwards); false:
	// no such cell.
	bool get_cell(unsigned int row, unsigned int column, RenderDisplayList*& list);
	void update_cell(unsigned int row, unsigned int column);
	void set_cell_span(unsigned int row, unsigned int column, bool span);
	bool set_column_pos(unsigned int column, float x);	// kept between its neighbours (the first stays)
	bool set_row_pos(unsigned int row, float y);	// the same
	Row* get_row(unsigned int row);					// NULL: no such row
	void get_state(UITableState& state);
	void set_state(const UITableState& state);		// if it is one of this table
	void clear_selection();
	bool select(unsigned int row);					// the parent told when it is another one
	bool get_selection(unsigned int& row);			// false: none
	void set_line_color(const RGBA& color);			// the frame and the lines between the rows and columns
	void set_grab_distance(float distance);
	void set_resizable(bool rows, bool columns);
	void set_margins(int x, int y);					// pixels kept free between a cell's edges and its text
	void set_single_line(bool value);
	void set_tip_mode(int mode);					// TIP_; the tool tips made, their ids the table's address + 1, + 2 ...
	ToolTipInfo* get_row_tip(unsigned int row);		// NULL unless the tool tips are the rows'
	ToolTipInfo* get_cell_tip(unsigned int row, unsigned int column);	// NULL unless they are the cells'

	unsigned int get_row_count() const
	{
		return rows.size();
	}

	unsigned int get_column_count() const
	{
		return columns.size();
	}

	unsigned int get_cell_count() const
	{
		return cells.size();
	}

	bool has_cell(unsigned int row, unsigned int column) const
	{
		return row < rows.size() && column < columns.size();
	}

	unsigned int cell_index(unsigned int row, unsigned int column) const
	{
		return columns.size() * row + column;
	}

	Cell* find_cell(unsigned int row, unsigned int column)
	{
		if (has_cell(row, column))
		{
			unsigned int index = cell_index(row, column);
			if (index < cells.size())
				return &cells[index];
		}
		return nullptr;
	}

	ToolTipInfo* find_tip(unsigned int index)
	{
		if (index < tips.size())
			return &tips[index];
		return nullptr;
	}

	float tableWidth;
	float tableHeight;
	std::vector<Cell> cells;			// row by row
	std::vector<float> rows;			// the y of each row's upper edge (0 downwards: negative)
	std::vector<float> columns;			// the x of each column's left edge
	std::vector<Row> rowInfo;
	int unknown4D0[2];					// (the constructor leaves them)
	bool selected;
	unsigned int selectedRow;
	unsigned int mouseColumn;			// the cell under the mouse (-1: none)
	unsigned int mouseRow;
	bool highlighted;
	unsigned int highlightRow;
	unsigned char lineColor[4];			// red, green, blue, alpha (the constructor leaves the three colours)
	unsigned char selectColor[4];
	unsigned char highlightColor[4];
	float grabDistance;					// how near to an edge the mouse grabs it (0.004)
	bool resizeColumns;
	bool resizeRows;
	Transform inverse;					// the window's transform inverted (move_to / place)
	Vector unknown534;					// (the constructor leaves it)
	bool overEdge;						// the mouse is over an edge that can be dragged
	bool dragging;
	bool dragColumn;					// the edge is a column's (else a row's)
	unsigned int dragIndex;
	float dragOffset;					// the edge's distance from the mouse
	bool singleLine;					// each cell's text laid out on one line, cut with "..." (LayoutRichText's single_line)
	bool rowLines;
	bool columnLines;
	bool border;
	bool borderTop;
	bool borderBottom;
	bool borderLeft;
	bool borderRight;
	bool selectionBar;					// the selected and the marked row are bars (else the marked one a frame)
	unsigned int headerRows;			// the columns' lines start below this row
	int tipMode;
	std::vector<ToolTipInfo> tips;
	int marginX;						// 2
	int marginY;
};

class UIScrollTable : public UIFastTable
{
public:
	// The scroll bar moved: the position and the count of rows that scroll.
	typedef void (*Callback)(void* data, int pos, int count);

	UIScrollTable();
	~UIScrollTable() override;

	// The scroll bar made, nothing to scroll yet.
	bool setup(Win3D* parent, MsgArg param) override;
	bool handle_command(int command, MsgArg arg1, MsgArg arg2) override;

	// The count of rows there are to show and the count of the table's rows
	// that do not scroll; the scroll bar is hidden while the table's other
	// rows hold them all.
	void set_range(int total, int fixed);
	int get_pos();									// the first row shown
	void set_callback(Callback callback, void* data);	// who fills the rows; asked at once
	void set_scroll_distance(float distance);		// from the table's right edge

	Callback callback;
	int total;							// the count of rows there are to show
	int fixed;							// the count of the table's rows that do not scroll
	void* callbackData;
	UIScroll* scroll;
};

#endif // LANCER_INTERFACE_UIFASTTABLE_H
