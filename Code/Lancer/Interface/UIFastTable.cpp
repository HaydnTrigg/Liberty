#include <string.h>

#include <vector>

#include <Common/ClipNode.h>
#include <Common/RDLRefNode.h>
#include <DACOM/DACOM.h>
#include <DALib/DALib.h>
#include <RP9/RenderPipeline.h>
#include <x86math/Matrix4.h>
#include <x86math/Vector4.h>

#include "cmn/Mouse.h"
#include "cmn/OpenGL.h"
#include "Interface/Colors.h"
#include "Interface/KeyMap.h"
#include "Interface/UIFastTable.h"
#include "Interface/UIScroll.h"
#include "Interface/WinFactory.h"

/*
 * Interface/UIFastTable.cpp
 *
 * The interface's tables: a grid of rich text cells drawn through
 * BaseRichTextWin's display list, with lines between the rows and columns, a
 * row that can be selected, rows and columns whose edges the mouse drags,
 * and tool tips for the table, its columns, rows or cells; UIScrollTable adds
 * a scroll bar.
 */

// The default colours: red, green, blue, alpha.
static constexpr unsigned char defaultLineColor[4] = { 0, 255, 0, 255 };
static constexpr unsigned char defaultSelectColor[4] = { 160, 0, 0, 160 };
static constexpr unsigned char defaultHighlightColor[4] = { 128, 128, 128, 128 };

// ---- UITableState ------------------------------------------------------------

// The size of a binary value of the registry key on top (-1: none, or not
// binary).
static int GetBinarySize(RegKeyStack& key, const char* name)
{
	DWORD type;
	DWORD size = 0;
	if (RegQueryValueExA(key.top(), name, NULL, &type, NULL, &size) != ERROR_SUCCESS || type != REG_BINARY)
		return -1;
	return size;
}

// A binary value read into the buffer: its size (-1: none, or not binary).
static int GetBinary(RegKeyStack& key, const char* name, void* buffer, DWORD size)
{
	DWORD type;
	if (RegQueryValueExA(key.top(), name, NULL, &type, static_cast<BYTE*>(buffer), &size) != ERROR_SUCCESS ||
		type != REG_BINARY)
	{
		return -1;
	}
	return size;
}

// The floats of a binary value (a missing one leaves the vector as it is).
static void ReadFloats(RegKeyStack& key, const char* name, std::vector<float>& values)
{
	const int size = GetBinarySize(key, name);
	if (size == -1)
		return;

	std::vector<float> data(size / sizeof(float) + 1);
	if (GetBinary(key, name, data.data(), size) == size)
	{
		data.resize(size / sizeof(float));
		values = data;
	}
}

bool UITableState::save(RegKeyStack& key)
{
	if (!columns.empty())
	{
		RegSetValueExA(key.top(), "Columns", 0, REG_BINARY, reinterpret_cast<const BYTE*>(columns.data()),
			columns.size() * sizeof(float));
	}
	if (!rows.empty())
	{
		RegSetValueExA(key.top(), "Rows", 0, REG_BINARY, reinterpret_cast<const BYTE*>(rows.data()),
			rows.size() * sizeof(float));
	}
	return true;
}

bool UITableState::load(RegKeyStack& key)
{
	ReadFloats(key, "Columns", columns);
	ReadFloats(key, "Rows", rows);
	return true;
}

// ---- UIFastTable ---------------------------------------------------------------

UIFastTable::UIFastTable()
{
	tableWidth = 0.0f;
	tableHeight = 0.0f;
	selected = false;
	selectedRow = 0;
	highlighted = false;
	highlightRow = 0;
	grabDistance = 0.004f;
	resizeColumns = true;
	resizeRows = true;
	mouseColumn = -1;
	mouseRow = -1;
	memcpy(lineColor, defaultLineColor, sizeof(lineColor));
	memcpy(highlightColor, defaultHighlightColor, sizeof(highlightColor));
	memcpy(selectColor, defaultSelectColor, sizeof(selectColor));
	overEdge = false;
	dragging = false;
	dragColumn = false;
	dragIndex = 0;
	dragOffset = 0.0f;
	singleLine = false;
	rowLines = true;
	columnLines = true;
	border = true;
	borderTop = true;
	borderBottom = true;
	borderLeft = true;
	borderRight = true;
	selectionBar = true;
	headerRows = 0;
	tipMode = TIP_TABLE;
	marginX = marginY = 2;
}

void UIFastTable::set_column_lines(bool value)
{
	columnLines = value;
}

void UIFastTable::set_border(bool left, bool right, bool top, bool bottom)
{
	borderTop = top;
	borderBottom = bottom;
	borderLeft = left;
	borderRight = right;
}

void UIFastTable::set_header_rows(unsigned int row)
{
	if (row < rows.size())
		headerRows = row;
}

void UIFastTable::set_selection_bar(bool value)
{
	selectionBar = value;
}

bool UIFastTable::clear_cell(unsigned int row, unsigned int column)
{
	Cell* cell = find_cell(row, column);
	if (cell == nullptr)
		return false;
	cell->text.nodes.clear();
	invalidate(true, true);
	return true;
}

bool UIFastTable::get_cell(unsigned int row, unsigned int column, RenderDisplayList*& list)
{
	Cell* cell = find_cell(row, column);
	if (cell == nullptr)
		return false;
	list = &cell->text;
	return true;
}

void UIFastTable::update_cell(unsigned int row, unsigned int column)
{
	if (has_cell(row, column))
		invalidate(true, true);
}

void UIFastTable::set_cell_span(unsigned int row, unsigned int column, bool span)
{
	Cell* cell = find_cell(row, column);
	if (cell != nullptr)
		cell->span = span;
}

bool UIFastTable::set_column_pos(unsigned int column, float x)
{
	if (column == 0 || column >= columns.size())
		return false;

	const float distance = 2.0f * grabDistance;
	const float low = distance + columns[column - 1];
	const float high = (column + 1 == columns.size() ? tableWidth : columns[column + 1]) - distance;
	if (x < low)
		x = low;
	else if (x > high)
		x = high;
	if (x != columns[column])
	{
		columns[column] = x;
		update_cell(0, column - 1);
	}
	return true;
}

bool UIFastTable::set_row_pos(unsigned int row, float y)
{
	if (row == 0 || row >= rows.size())
		return false;

	const float distance = 2.0f * grabDistance;
	const float high = rows[row - 1] - distance;
	const float low = (row + 1 == rows.size() ? -tableHeight : rows[row + 1]) + distance;
	if (y < low)
		y = low;
	else if (y > high)
		y = high;
	if (rows[row] != y)
	{
		rows[row] = y;
		update_cell(row - 1, 0);
	}
	return true;
}

UIFastTable::Row* UIFastTable::get_row(unsigned int row)
{
	if (row < rows.size())
		return &rowInfo[row];
	return nullptr;
}

void UIFastTable::get_state(UITableState& state)
{
	state.columns = columns;
	state.rows = rows;
}

void UIFastTable::set_state(const UITableState& state)
{
	if (state.columns.size() != columns.size() || state.rows.size() != rows.size() ||
		(!columns.empty() && state.columns[0] != columns[0]) || (!rows.empty() && state.rows[0] != rows[0]))
	{
		GENERAL_NOTICE("Table state does not match table.\n");
		return;
	}

	columns = state.columns;
	rows = state.rows;
	if (!rows.empty() && !columns.empty())
		invalidate(true, true);
}

void UIFastTable::clear_selection()
{
	selected = false;
}

bool UIFastTable::select(unsigned int row)
{
	if (row >= get_row_count() || !rowInfo[row].selectable || !rowInfo[row].highlight)
		return false;

	unsigned int old;
	const bool changed = !(get_selection(old) && old == row);
	selectedRow = row;
	selected = true;
	if (parent != nullptr && changed)
		parent->handle_command(TABLE_SELECTED, reinterpret_cast<MsgArg>(this), row);
	return true;
}

bool UIFastTable::get_selection(unsigned int& row)
{
	if (!selected)
		return false;
	row = selectedRow;
	return true;
}

void UIFastTable::set_line_color(const RGBA& color)
{
	lineColor[0] = color.r;
	lineColor[1] = color.g;
	lineColor[2] = color.b;
	lineColor[3] = color.a;
}

void UIFastTable::set_grab_distance(float distance)
{
	if (distance >= 0.0f)
		grabDistance = distance;
}

void UIFastTable::set_resizable(bool rows, bool columns)
{
	resizeRows = rows;
	resizeColumns = columns;
}

void UIFastTable::set_margins(int x, int y)
{
	marginX = x;
	marginY = y;
}

void UIFastTable::set_single_line(bool value)
{
	singleLine = value;
}

void UIFastTable::set_tip_mode(int mode)
{
	if (mode == tipMode)
		return;

	tipMode = mode;
	tips.clear();
	switch (tipMode)
	{
	case TIP_COLUMN:
		tips.resize(get_column_count());
		break;
	case TIP_ROW:
		tips.resize(get_row_count());
		break;
	case TIP_CELL:
		tips.resize(get_cell_count());
		break;
	}

	int id = static_cast<int>(reinterpret_cast<intptr_t>(this)) + 1;
	for (ToolTipInfo& tip : tips)
	{
		tip.clear();
		tip.id = id++;
		tip.ids = 0;
	}
}

ToolTipInfo* UIFastTable::get_tool_tip()
{
	if (tipMode == TIP_TABLE)
		return &tip;
	return nullptr;
}

ToolTipInfo* UIFastTable::get_row_tip(unsigned int row)
{
	if (tipMode == TIP_ROW && row < tips.size())
		return &tips[row];
	return nullptr;
}

ToolTipInfo* UIFastTable::get_cell_tip(unsigned int row, unsigned int column)
{
	if (tipMode == TIP_CELL)
		return find_tip(cell_index(row, column));
	return nullptr;
}

// The edges of the rows and columns projected to the pane's pixels (relative
// to the first ones; one edge more than there are rows / columns: the last is
// the pane's width / height), every cell's text laid out into its rectangle
// behind a clip node, and a reference to each cell's list appended to the
// window's.
bool UIFastTable::layout_lines()
{
	const int columnEdges = columns.size() + 1;
	const int rowEdges = rows.size() + 1;
	std::vector<int> columnPixels(columnEdges);
	std::vector<int> rowPixels(rowEdges);

	Matrix4 projection;
	DALib::Pipeline->get_projection(projection);
	int x, y, w, h;
	DALib::Pipeline->get_viewport(&x, &y, &w, &h);

	for (int i = 0; i < columnEdges - 1; i++)
	{
		const Vector p = transform * Vector(columns[i], 0.0f, 0.0f);
		const Vector4 s = projection * Vector4(p.x, p.y, p.z, 1.0f);
		if (s.w == 0.0f)
		{
			columnPixels[i] = i > 0 ? columnPixels[i - 1] : 0;
		}
		else
		{
			const float sx = s.x * (1.0f / s.w);
			const float pixel = (1.0f - sx) * w * 0.5f + x;
			columnPixels[i] = static_cast<int>(i > 0 ? pixel - columnPixels[0] : pixel);
		}
	}
	columnPixels[columnEdges - 1] = pixelWidth;
	columnPixels[0] = 0;

	for (int i = 0; i < rowEdges - 1; i++)
	{
		const Vector p = transform * Vector(0.0f, rows[i], 0.0f);
		const Vector4 s = projection * Vector4(p.x, p.y, p.z, 1.0f);
		if (s.w == 0.0f)
		{
			rowPixels[i] = i > 0 ? rowPixels[i - 1] : 0;
		}
		else
		{
			const float sy = s.y * (1.0f / s.w);
			const float pixel = (sy + 1.0f) * h * 0.5f + y;
			rowPixels[i] = static_cast<int>(i > 0 ? pixel - rowPixels[0] : pixel);
		}
	}
	rowPixels[rowEdges - 1] = pixelHeight;
	rowPixels[0] = 0;

	int index = 0;
	for (int row = 0; row < rowEdges - 1; row++)
	{
		for (int column = 0; column < columnEdges - 1; column++)
		{
			Cell& cell = cells[index++];
			cell.layout.nodes.clear();

			RECT rect;
			rect.top = rowPixels[row] + marginY;
			rect.bottom = rowPixels[row + 1] - marginY;
			rect.left = columnPixels[column] + marginX;
			rect.right = columnPixels[cell.span ? columnEdges - 1 : column + 1] - marginX;
			cell.layout.nodes.push_back(RDLNodePtr(ClipNode(rect)));
			LayoutRichText(trc, cell.text, rect.right - rect.left, cell.layout, rect.left, rect.top, singleLine,
				nullptr, true);

			lines.nodes.push_back(RDLNodePtr(RDLRefNode(cell.layout)));
		}
	}
	return true;
}

// param: the table's size and its counts of rows and columns (a const
// Create *, or 0); the rows and columns spread evenly.
bool UIFastTable::setup(Win3D* parent, MsgArg param)
{
	const bool result = BaseRichTextWin::setup(parent, 0);

	const Create* create = reinterpret_cast<const Create*>(param);
	if (create != nullptr)
	{
		tableWidth = create->width;
		tableHeight = create->height;
		rows.resize(create->rows);
		columns.resize(create->columns);
		cells.resize(create->rows * create->columns);
		rowInfo.resize(create->rows);
	}

	if (get_column_count() > 0 && get_row_count() > 0)
	{
		const float rowHeight = tableHeight / get_row_count();
		const float columnWidth = tableWidth / get_column_count();
		for (unsigned int i = 0; i < get_row_count(); i++)
			rows[i] = -(i * rowHeight);
		for (unsigned int i = 0; i < get_column_count(); i++)
			columns[i] = i * columnWidth;
	}

	set_size(tableWidth, tableHeight);
	return result;
}

// The inverse kept, the cells laid out again.
void UIFastTable::place(const Transform& transform)
{
	BaseRichTextWin::place(transform);

	float w;
	inverse = this->transform.get_general_inverse(w);
	update_cell(0, 0);
}

void UIFastTable::move_to(const Vector& position)
{
	BaseRichTextWin::move_to(position);

	float w;
	inverse = transform.get_general_inverse(w);
	update_cell(0, 0);
}

// While an edge is dragged it follows the mouse. Otherwise, with the mouse
// over the table and nobody holding it: the cell under the mouse found, its
// tool tip requested, an edge near enough marked for dragging (the cursor
// "Stretch"), or the row marked.
void UIFastTable::update()
{
	BaseRichTextWin::update();

	Win3D* capture = Win3D_GetCapture();
	if (capture == this && dragging)
	{
		Vector mouse = Win3D_GetMousePosition();
		mouse *= transform.translation.z / mouse.z;
		const Vector local = inverse.rotate_translate(mouse);
		if (dragColumn)
		{
			set_column_pos(dragIndex, local.x + dragOffset);
			Mouse_SetCursor("Stretch", false);
		}
		else
		{
			set_row_pos(dragIndex, local.y + dragOffset);
			Mouse_SetCursor("Arrow", false);
		}
		return;
	}
	if (capture != nullptr)
		return;

	Vector mouse = Win3D_GetMousePosition();
	mouse *= transform.translation.z / mouse.z;
	const Vector local = inverse.rotate_translate(mouse);

	mouseRow = mouseColumn = -1;
	highlighted = false;
	overEdge = false;
	dragging = false;

	if (local.x < 0.0f || local.x >= tableWidth || local.y > 0.0f || local.y <= -tableHeight)
		return;

	float left = columns.empty() ? 0.0f : columns[0];
	float right = 0.0f;
	for (unsigned int i = 0; i < columns.size(); i++)
	{
		right = i + 1 < columns.size() ? columns[i + 1] : tableWidth;
		if (local.x >= left && local.x < right)
		{
			mouseColumn = i;
			break;
		}
		left = right;
	}

	float top = rows.empty() ? 0.0f : rows[0];
	float bottom = 0.0f;
	for (unsigned int i = 0; i < rows.size(); i++)
	{
		bottom = i + 1 < rows.size() ? rows[i + 1] : -tableHeight;
		if (local.y <= top && local.y > bottom)
		{
			mouseRow = i;
			break;
		}
		top = bottom;
	}

	if (hasTip)
	{
		ToolTipInfo* tip;
		switch (tipMode)
		{
		case TIP_COLUMN:
			tip = find_tip(mouseColumn);
			break;
		case TIP_ROW:
			tip = find_tip(mouseRow);
			break;
		case TIP_CELL:
			tip = find_tip(cell_index(mouseRow, mouseColumn));
			break;
		default:
			tip = get_tool_tip();
			break;
		}
		if (tip != nullptr && tip->ids != 0)
			ToolTip_Request(*tip);
	}

	if (resizeColumns && mouseRow >= headerRows)
	{
		if (mouseColumn > 0 && local.x - left < grabDistance)
		{
			Mouse_SetCursor("Stretch", false);
			dragOffset = left - local.x;
			overEdge = true;
			dragIndex = mouseColumn;
			dragColumn = true;
			return;
		}
		if (columns.size() >= 2 && mouseColumn < columns.size() - 2)
		{
			const float distance = right - local.x;
			if (distance < grabDistance)
			{
				Mouse_SetCursor("Stretch", false);
				overEdge = true;
				dragIndex = mouseColumn + 1;
				dragOffset = distance;
				dragColumn = true;
				return;
			}
		}
	}

	if (resizeRows)
	{
		if (mouseRow > 0)
		{
			const float distance = top - local.y;
			if (distance < grabDistance)
			{
				Mouse_SetCursor("Stretch", false);
				dragColumn = false;
				overEdge = true;
				dragIndex = mouseRow;
				dragOffset = distance;
				return;
			}
		}
		if (rows.size() >= 2 && mouseRow < rows.size() - 2)
		{
			const float distance = local.y - bottom;
			if (distance < grabDistance)
			{
				Mouse_SetCursor("Stretch", false);
				dragColumn = false;
				overEdge = true;
				dragIndex = mouseRow + 1;
				dragOffset = distance;
				return;
			}
		}
	}

	if (mouseRow < rows.size() && rowInfo[mouseRow].highlight)
	{
		highlightRow = mouseRow;
		highlighted = true;
	}
	Mouse_SetCursor("Arrow", false);
}

// The rows first .. last as one rectangle: its corners in drawing order.
static void RowsVertices(const UIFastTable* table, unsigned int first, unsigned int last)
{
	glVertex3f(table->columns[0], table->rows[first], 0.0f);
	glVertex3f(table->tableWidth, table->rows[first], 0.0f);
	const float bottom = last + 1 < table->rows.size() ? table->rows[last + 1] : -table->tableHeight;
	glVertex3f(table->tableWidth, bottom, 0.0f);
	glVertex3f(table->columns[0], bottom, 0.0f);
}

// The selected and the marked row as bars behind the text, BaseRichTextWin's
// text, the frame and the lines between the rows and columns, and - when the
// rows are not marked by a bar - a blinking frame round the marked row and
// the rows of its group.
void UIFastTable::draw()
{
	glBeginFlatDraw(transform);

	if (selectionBar)
	{
		if (selected)
		{
			glColor4ubv(selectColor);
			glBegin(GL_QUADS);
			RowsVertices(this, selectedRow, selectedRow);
			glEnd();
		}
		if (highlighted)
		{
			glColor4ubv(highlightColor);
			glBegin(GL_QUADS);
			RowsVertices(this, highlightRow, highlightRow);
			glEnd();
		}
	}

	BaseRichTextWin::draw();

	glBeginFlatDraw(transform);

	glColor4ubv(lineColor);
	if (border)
	{
		glBegin(GL_LINES);
		if (borderTop)
		{
			glVertex3f(0.0f, 0.0f, 0.0f);
			glVertex3f(tableWidth, 0.0f, 0.0f);
		}
		if (borderBottom)
		{
			glVertex3f(0.0f, -tableHeight, 0.0f);
			glVertex3f(tableWidth, -tableHeight, 0.0f);
		}
		if (borderLeft)
		{
			glVertex3f(0.0f, 0.0f, 0.0f);
			glVertex3f(0.0f, -tableHeight, 0.0f);
		}
		if (borderRight)
		{
			glVertex3f(tableWidth, 0.0f, 0.0f);
			glVertex3f(tableWidth, -tableHeight, 0.0f);
		}
		glEnd();
	}

	glBegin(GL_LINES);
	if (rowLines)
	{
		for (unsigned int i = 1; i < rows.size(); i++)
		{
			if (rowInfo[i].line)
			{
				glVertex3f(0.0f, rows[i], 0.0f);
				glVertex3f(tableWidth, rows[i], 0.0f);
			}
		}
	}
	if (columnLines)
	{
		const float top = headerRows > 0 ? rows[headerRows] : 0.0f;
		for (unsigned int i = 1; i < columns.size(); i++)
		{
			glVertex3f(columns[i], top, 0.0f);
			glVertex3f(columns[i], -tableHeight, 0.0f);
		}
	}
	glEnd();

	if (!selectionBar && highlighted)
	{
		unsigned int first = highlightRow;
		unsigned int last = first;
		const int group = rowInfo[first].group;
		if (group != 0)
		{
			while (first > 0 && rowInfo[first - 1].group == group)
				first--;
			while (last + 1 < rows.size() && rowInfo[last + 1].group == group)
				last++;
		}

		const RGBA color = BlinkColor(colorYellow);
		glColor4ubv(&color.r);
		glBegin(GL_LINE_LOOP);
		RowsVertices(this, first, last);
		glEnd();
	}
}

void UIFastTable::on_mouse_leave(const Vector& mouse)
{
	Mouse_SetCursor("Arrow", false);
}

// A click selects the marked row, a double click tells the parent too; a
// click on an edge starts dragging it, the button's release ends that; any
// other click goes to the parent with the cell.
bool UIFastTable::on_mouse_button(const WinEvent* event)
{
	if (event->key == KEY_BUTTON0)
	{
		if (event->type == WINEVENT_DOUBLE_CLICKED)
		{
			if (highlighted)
			{
				const unsigned int row = highlightRow;
				if (select(row) && parent != nullptr)
					parent->handle_command(TABLE_DOUBLECLICKED, reinterpret_cast<MsgArg>(this), row);
			}
			return true;
		}
		if (event->type == WINEVENT_PRESSED)
		{
			if (highlighted)
			{
				if (select(highlightRow))
					return true;
			}
			else if (overEdge)
			{
				Win3D_SetCapture(this);
				dragging = true;
				return true;
			}
			if (parent != nullptr)
				parent->handle_command(TABLE_CLICKED, reinterpret_cast<MsgArg>(this), (mouseRow << 16) | mouseColumn);
			return true;
		}
		if (Win3D_GetCapture() == this && dragging)
		{
			dragging = false;
			Win3D_ReleaseCapture(this);
			return true;
		}
	}
	return BaseRichTextWin::on_mouse_button(event);
}

bool UIFastTable::hit_test(const Vector& mouse)
{
	Vector p = mouse;
	p *= transform.translation.z / p.z;
	const Vector local = inverse.rotate_translate(p);
	return local.x >= 0.0f && local.x < tableWidth && local.y <= 0.0f && -tableHeight < local.y;
}

// ---- UIScrollTable -------------------------------------------------------------

UIScrollTable::UIScrollTable()
{
	callback = nullptr;
	callbackData = nullptr;
	total = 0;
	fixed = 0;
	scroll = nullptr;
}

UIScrollTable::~UIScrollTable()
{
}

void UIScrollTable::set_range(int total, int fixed)
{
	this->total = total;
	this->fixed = fixed;
	const unsigned int shown = rows.size() - fixed;
	if (static_cast<unsigned int>(total) <= shown)
	{
		scroll->set_pos(0.0f);
		scroll->hide();
	}
	else
	{
		scroll->show();
		scroll->set_range(0.0f, static_cast<float>(total));
		scroll->set_page(static_cast<float>(shown));
		scroll->set_step(1.0f);
	}
	invalidate(true, true);
}

int UIScrollTable::get_pos()
{
	return static_cast<int>(scroll->get_pos());
}

void UIScrollTable::set_callback(Callback callback, void* data)
{
	this->callback = callback;
	callbackData = data;
	if (callback != nullptr)
		callback(callbackData, get_pos(), rows.size() - fixed);
}

bool UIScrollTable::setup(Win3D* parent, MsgArg param)
{
	if (!UIFastTable::setup(parent, param))
		return false;

	scroll = create_scroll_bar();
	set_range(rows.size(), 0);
	scroll->set_pos(0.0f);
	return true;
}

void UIScrollTable::set_scroll_distance(float distance)
{
	margin = distance;
	if (scroll != nullptr)
	{
		scroll->set_offset(mul(transform, Vector(distance + width, 0.0f, 0.0f)));
		scroll->place(transform);
	}
}

// The scroll bar moved: the rows asked for.
bool UIScrollTable::handle_command(int command, MsgArg arg1, MsgArg arg2)
{
	if (command == SCROLL_MOVED)
	{
		if (reinterpret_cast<UIScroll*>(arg1) == scroll)
		{
			if (callback != nullptr)
				callback(callbackData, get_pos(), rows.size() - fixed);
			return true;
		}
		if (reinterpret_cast<UIScroll*>(arg1) == scrollH)
			return true;
	}
	return BaseRichTextWin::handle_command(command, arg1, arg2);
}

static WINFACTORY<UIFastTable> factory("UIFastTable");
static WINFACTORY<UIScrollTable> scrollFactory("UIScrollTable");
