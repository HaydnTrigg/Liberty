#include <math.h>
#include <string.h>

#include <vector>

#include <windows.h>

#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>

#include "cmn/OpenGL.h"
#include "Interface/KeyMap.h"
#include "Interface/RichTextWin.h"
#include "Interface/UIPage.h"
#include "Interface/Win3D.h"
#include "Interface/WinFactory.h"

/*
 * Interface/UITable.cpp
 *
 * A table of the menus' pages (a page's "UITable" line: the size, the rows,
 * the columns): a grid whose cells are rich text windows of their own, with a
 * line colour, a selected and a marked row, and rows and columns whose edges
 * the mouse drags (the Windows size cursors). The older sibling of
 * Interface/UIFastTable.cpp, which draws its cells itself. Only its factory
 * makes one and nothing in the game fills its cells, so the class is private
 * to this file.
 */

namespace
{
	// The default colours (red, green, blue, alpha).
	const BYTE defaultLineColor[4] = { 0, 255, 0, 255 };
	const BYTE defaultSelectColor[4] = { 160, 0, 0, 160 };
	const BYTE defaultHighlightColor[4] = { 128, 128, 128, 128 };

	class UITable : public Win3D
	{
	public:
		// A row. (The shipped copy constructor left highlight unset, so the
		// rows the set-up made had whatever the memory held - BUGS.md; here
		// they start marked as the default constructor says.)
		struct Row
		{
			bool highlight = true;		// the row under the mouse is marked
			bool selectable = true;		// (with highlight) a click selects the row
		};

		// A cell: its window (nullptr: none).
		struct Cell
		{
			BaseRichTextWin* window = nullptr;
		};

		UITable();

		bool hit_test(const Vector& mouse) override;
		void move_to(const Vector& position) override;
		void place(const Transform& t) override;
		bool setup(Win3D* parent, MsgArg param) override;	// param: a const UIPage::TableParams *
		void update() override;
		void draw() override;
		bool on_mouse_button(const WinEvent* event) override;

	private:
		bool set_column_pos(unsigned int column, float x);
		bool set_row_pos(unsigned int row, float y);
		void layout(unsigned int row, unsigned int rowCount, unsigned int column, unsigned int columnCount);

		// The mouse (hit_test's direction) in the table's plane.
		Vector to_plane(const Vector& mouse) const
		{
			Vector p = mouse;
			p *= transform.translation.z / p.z;
			return inverse * p;
		}

		bool on_table(const Vector& point) const
		{
			return point.x >= 0.0f && point.x < tableWidth && point.y <= 0.0f && point.y > -tableHeight;
		}

		Cell* find_cell(unsigned int row, unsigned int column)
		{
			if (row < rows.size() && column < columns.size())
			{
				size_t index = columns.size() * row + column;
				if (index < cells.size())
					return &cells[index];
			}
			return nullptr;
		}

		bool select(unsigned int row)
		{
			if (row < rows.size() && rowInfo[row].selectable && rowInfo[row].highlight)
			{
				selectedRow = row;
				selected = true;
				return true;
			}
			return false;
		}

		// A row as a bar in the colour.
		void draw_row(unsigned int row, const BYTE* color)
		{
			float bottom = row + 1 < rows.size() ? rows[row + 1] : -tableHeight;
			glColor4ubv(color);
			glBegin(GL_QUADS);
			glVertex3f(columns[0], rows[row], 0.0f);
			glVertex3f(tableWidth, rows[row], 0.0f);
			glVertex3f(tableWidth, bottom, 0.0f);
			glVertex3f(columns[0], bottom, 0.0f);
			glEnd();
		}

		float tableWidth = 0.0f;
		float tableHeight = 0.0f;
		std::vector<Cell> cells;			// row by row
		std::vector<float> rows;			// the y of each row's upper edge (0 downwards: negative)
		std::vector<float> columns;			// the x of each column's left edge
		std::vector<Row> rowInfo;
		bool selected = false;
		unsigned int selectedRow = 0;
		bool highlighted = false;
		unsigned int highlightRow = 0;
		BYTE lineColor[4];
		BYTE selectColor[4];
		BYTE highlightColor[4];
		float grabDistance = 0.004f;		// how near to an edge the mouse grabs it
		bool resizeColumns = true;
		bool resizeRows = true;
		Transform inverse;					// the window's transform inverted
		HCURSOR cursorNS;					// the cursors: over a row's edge,
		HCURSOR cursorWE;					// over a column's edge,
		HCURSOR cursor;						// and the one there was when the table was made
		bool overEdge = false;				// the mouse is over an edge that can be dragged
		bool dragging = false;
		bool dragColumn = false;			// the edge is a column's (else a row's)
		unsigned int dragIndex = 0;
		float dragOffset = 0.0f;			// the edge's distance from the mouse
	};

	WINFACTORY<UITable> factory("UITable");

	UITable::UITable()
	{
		memcpy(lineColor, defaultLineColor, sizeof(lineColor));
		memcpy(highlightColor, defaultHighlightColor, sizeof(highlightColor));
		memcpy(selectColor, defaultSelectColor, sizeof(selectColor));
		cursorNS = static_cast<HCURSOR>(LoadImage(nullptr, IDC_SIZENS, IMAGE_CURSOR, 0, 0, LR_SHARED));
		cursorWE = static_cast<HCURSOR>(LoadImage(nullptr, IDC_SIZEWE, IMAGE_CURSOR, 0, 0, LR_SHARED));
		cursor = GetCursor();
	}

	// A column's left edge moved, kept between its neighbours (the first
	// column stays); the cells of the two columns beside it laid out again.
	bool UITable::set_column_pos(unsigned int column, float x)
	{
		if (column == 0 || column >= columns.size())
			return false;

		unsigned int before = column - 1;
		unsigned int count = 2;
		if (before + 2 > columns.size())
			count = static_cast<unsigned int>(columns.size()) - before;
		float distance = grabDistance + grabDistance;
		float low = distance + columns[before];
		float high = (column + 1 == columns.size() ? tableWidth : columns[column + 1]) - distance;
		if (x < low)
			x = low;
		else if (x > high)
			x = high;
		if (x != columns[column])
		{
			columns[column] = x;
			layout(0, 0, before, count);
		}
		return true;
	}

	// A row's upper edge moved, kept between its neighbours (the first row
	// stays); the last row's lower neighbour is the table's bottom.
	bool UITable::set_row_pos(unsigned int row, float y)
	{
		if (row == 0 || row >= rows.size())
			return false;

		unsigned int before = row - 1;
		unsigned int count = 2;
		if (before + 2 > rows.size())
			count = static_cast<unsigned int>(rows.size()) - before;
		float distance = grabDistance + grabDistance;
		float high = rows[before] - distance;
		float low = (row + 1 == rows.size() ? -tableHeight : rows[row + 1]) + distance;
		if (y < low)
			y = low;
		else if (y > high)
			y = high;
		if (rows[row] != y)
		{
			rows[row] = y;
			layout(before, count, 0, 0);
		}
		return true;
	}

	// Each cell's window placed at its column and row and given the cell's
	// size (a count of 0: every one from the first on).
	void UITable::layout(unsigned int row, unsigned int rowCount, unsigned int column, unsigned int columnCount)
	{
		if (row >= rows.size() || column >= columns.size())
			return;

		if (rowCount == 0)
			rowCount = static_cast<unsigned int>(rows.size()) - row;
		if (columnCount == 0)
			columnCount = static_cast<unsigned int>(columns.size()) - column;

		for (unsigned int r = row; r < row + rowCount; r++)
		{
			float height = r < rows.size() - 1 ? rows[r] - rows[r + 1] : rows[r] + tableHeight;
			for (unsigned int c = column; c < column + columnCount; c++)
			{
				Cell* cell = find_cell(r, c);
				if (cell == nullptr || cell->window == nullptr)
					continue;

				Transform t;
				t.set_position(columns[c], rows[r], 0.0f);
				cell->window->place(transform * t);
				float width = c < columns.size() - 1 ? columns[c + 1] - columns[c] : tableWidth - columns[c];
				cell->window->set_size(width, height);
				cell->window->update_rect();
			}
		}
	}

	// The rows and columns spread evenly over the table.
	bool UITable::setup(Win3D* parent, MsgArg param)
	{
		Win3D::setup(parent, param);

		const UIPage::TableParams* create = reinterpret_cast<const UIPage::TableParams*>(param);
		if (create != nullptr)
		{
			tableWidth = create->width;
			tableHeight = create->height;
			rows.resize(create->rows);
			columns.resize(create->columns);
			cells.resize(create->columns * create->rows);
			rowInfo.resize(create->rows);
		}

		if (!columns.empty() && !rows.empty())
		{
			float rowHeight = tableHeight / rows.size();
			float columnWidth = tableWidth / columns.size();
			for (unsigned int i = 0; i < rows.size(); i++)
				rows[i] = -(i * rowHeight);
			for (unsigned int i = 0; i < columns.size(); i++)
				columns[i] = i * columnWidth;
		}
		return true;
	}

	void UITable::place(const Transform& t)
	{
		Win3D::place(t);

		float w;
		inverse = transform.get_general_inverse(w);
		layout(0, 0, 0, 0);
	}

	void UITable::move_to(const Vector& position)
	{
		transform.translation = position;

		float w;
		inverse = transform.get_general_inverse(w);
		layout(0, 0, 0, 0);
	}

	// While an edge is dragged it follows the mouse; otherwise, with the
	// mouse over the table and nobody holding it, an edge near enough is
	// marked for dragging (the size cursors), or the row under the mouse.
	void UITable::update()
	{
		Win3D::update();

		if (Win3D_GetCapture() == this && dragging)
		{
			Vector local = to_plane(Win3D_GetMousePosition());
			if (dragColumn)
			{
				set_column_pos(dragIndex, local.x + dragOffset);
				SetCursor(cursorWE);
			}
			else
			{
				set_row_pos(dragIndex, local.y + dragOffset);
				SetCursor(cursorNS);
			}
			return;
		}

		if (Win3D_GetCapture() != nullptr)
			return;

		Vector local = to_plane(Win3D_GetMousePosition());
		highlighted = false;
		overEdge = false;
		dragging = false;

		if (!on_table(local))
			return;

		if (resizeColumns)
		{
			for (unsigned int i = 1; i < columns.size(); i++)
			{
				float x = columns[i];
				if (fabsf(local.x - x) < grabDistance)
				{
					SetCursor(cursorWE);
					dragIndex = i;
					overEdge = true;
					dragOffset = x - local.x;
					dragColumn = true;
					return;
				}
			}
		}

		for (unsigned int i = 0; i < rows.size(); i++)
		{
			float top = rows[i];
			float bottom = i + 1 < rows.size() ? rows[i + 1] : -tableHeight;
			if (resizeRows && i > 0 && fabsf(local.y - top) < grabDistance)
			{
				SetCursor(cursorNS);
				dragIndex = i;
				dragColumn = false;
				dragOffset = top - local.y;
				overEdge = true;
				return;
			}
			if (local.y <= top && local.y > bottom)
			{
				if (rowInfo[i].highlight)
				{
					highlightRow = i;
					highlighted = true;
				}
				break;
			}
		}
		SetCursor(cursor);
	}

	// The selected and the marked row as bars, the children, the frame and
	// the lines of the rows and columns.
	void UITable::draw()
	{
		glBeginFlatDraw(transform);
		if (selected)
			draw_row(selectedRow, selectColor);
		if (highlighted)
			draw_row(highlightRow, highlightColor);

		Win3D::draw();

		glBeginFlatDraw(transform);
		glColor4ubv(lineColor);
		glBegin(GL_LINE_LOOP);
		glVertex3f(0.0f, 0.0f, 0.0f);
		glVertex3f(tableWidth, 0.0f, 0.0f);
		glVertex3f(tableWidth, -tableHeight, 0.0f);
		glVertex3f(0.0f, -tableHeight, 0.0f);
		glEnd();

		glBegin(GL_LINES);
		for (float y : rows)
		{
			glVertex3f(0.0f, y, 0.0f);
			glVertex3f(tableWidth, y, 0.0f);
		}
		for (float x : columns)
		{
			glVertex3f(x, 0.0f, 0.0f);
			glVertex3f(x, -tableHeight, 0.0f);
		}
		glEnd();
	}

	// A click selects the row marked, or starts dragging the edge under the
	// mouse; the button's release ends that.
	bool UITable::on_mouse_button(const WinEvent* event)
	{
		if (event->key == KEY_BUTTON0)
		{
			if (event->type == WINEVENT_PRESSED)
			{
				if (highlighted)
				{
					select(highlightRow);
					return true;
				}
				if (overEdge)
				{
					Win3D_SetCapture(this);
					dragging = true;
					return true;
				}
			}
			else if (Win3D_GetCapture() == this && dragging)
			{
				dragging = false;
				Win3D_ReleaseCapture(this);
				return true;
			}
		}
		return Win3D::on_mouse_button(event);
	}

	bool UITable::hit_test(const Vector& mouse)
	{
		return on_table(to_plane(mouse));
	}
}
