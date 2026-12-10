
namespace Liberty.Client;
using static Liberty.Client.UIFastTable_cpp;

public partial class UITableState
{
    public bool save(RegKeyStack key)
    {
        if (!columns.empty())
        {
            key.top()?.SetValue("Columns", global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(columns.data()).ToArray(),
                global::Microsoft.Win32.RegistryValueKind.Binary);
        }
        if (!rows.empty())
        {
            key.top()?.SetValue("Rows", global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(rows.data()).ToArray(),
                global::Microsoft.Win32.RegistryValueKind.Binary);
        }
        return true;
    }

    public bool load(RegKeyStack key)
    {
        ReadFloats(key, "Columns", columns);
        ReadFloats(key, "Rows", rows);
        return true;
    }
}

public partial class UIFastTable
{
    public UIFastTable()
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
        mouseColumn = unchecked((uint)-1);
        mouseRow = unchecked((uint)-1);
        defaultLineColor.CopyTo(lineColor, 0);
        defaultHighlightColor.CopyTo(highlightColor, 0);
        defaultSelectColor.CopyTo(selectColor, 0);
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

    public void set_column_lines(bool value)
    {
        columnLines = value;
    }

    public void set_border(bool left, bool right, bool top, bool bottom)
    {
        borderTop = top;
        borderBottom = bottom;
        borderLeft = left;
        borderRight = right;
    }

    public void set_header_rows(uint row)
    {
        if (row < (uint)rows.size())
            headerRows = row;
    }

    public void set_selection_bar(bool value)
    {
        selectionBar = value;
    }

    public bool clear_cell(uint row, uint column)
    {
        UIFastTable.Cell? cell = find_cell(row, column);
        if (cell == null)
            return false;
        cell.text.nodes.clear();
        invalidate(true, true);
        return true;
    }

    public bool get_cell(uint row, uint column, ref RenderDisplayList? list)
    {
        UIFastTable.Cell? cell = find_cell(row, column);
        if (cell == null)
            return false;
        list = cell.text;
        return true;
    }

    public void update_cell(uint row, uint column)
    {
        if (has_cell(row, column))
            invalidate(true, true);
    }

    public void set_cell_span(uint row, uint column, bool span)
    {
        UIFastTable.Cell? cell = find_cell(row, column);
        if (cell != null)
            cell.span = span;
    }

    public bool set_column_pos(uint column, float x)
    {
        if (column == 0 || column >= (uint)columns.size())
            return false;

        float distance = 2.0f * grabDistance;
        float low = distance + columns[(int)(column - 1)];
        float high = (column + 1 == (uint)columns.size() ? tableWidth : columns[(int)(column + 1)]) - distance;
        if (x < low)
            x = low;
        else if (x > high)
            x = high;
        if (x != columns[(int)column])
        {
            columns[(int)column] = x;
            update_cell(0, column - 1);
        }
        return true;
    }

    public bool set_row_pos(uint row, float y)
    {
        if (row == 0 || row >= (uint)rows.size())
            return false;

        float distance = 2.0f * grabDistance;
        float high = rows[(int)(row - 1)] - distance;
        float low = (row + 1 == (uint)rows.size() ? -tableHeight : rows[(int)(row + 1)]) + distance;
        if (y < low)
            y = low;
        else if (y > high)
            y = high;
        if (rows[(int)row] != y)
        {
            rows[(int)row] = y;
            update_cell(row - 1, 0);
        }
        return true;
    }

    public UIFastTable.Row? get_row(uint row)
    {
        if (row < (uint)rows.size())
            return rowInfo[(int)row];
        return null;
    }

    public void get_state(UITableState state)
    {
        state.columns.CopyFrom(columns);
        state.rows.CopyFrom(rows);
    }

    public void set_state(UITableState state)
    {
        if (state.columns.size() != columns.size() || state.rows.size() != rows.size() ||
            (!columns.empty() && state.columns[0] != columns[0]) || (!rows.empty() && state.rows[0] != rows[0]))
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_NOTICE), "%s(%d) : NOTICE:General:%s", "Lancer/Interface/UIFastTable.cpp", 249,
                "Table state does not match table.\n");
            return;
        }

        columns.CopyFrom(state.columns);
        rows.CopyFrom(state.rows);
        if (!rows.empty() && !columns.empty())
            invalidate(true, true);
    }

    public void clear_selection()
    {
        selected = false;
    }

    public bool select(uint row)
    {
        if (row >= get_row_count() || !rowInfo[(int)row].selectable || !rowInfo[(int)row].highlight)
            return false;

        uint old = 0;
        bool changed = !(get_selection(ref old) && old == row);
        selectedRow = row;
        selected = true;
        if (parent != null && changed)
            parent.handle_command(TABLE_SELECTED, MsgArg.Of(this), row);
        return true;
    }

    public bool get_selection(ref uint row)
    {
        if (!selected)
            return false;
        row = selectedRow;
        return true;
    }

    public void set_line_color(in RGBA color)
    {
        lineColor[0] = color.r;
        lineColor[1] = color.g;
        lineColor[2] = color.b;
        lineColor[3] = color.a;
    }

    public void set_grab_distance(float distance)
    {
        if (distance >= 0.0f)
            grabDistance = distance;
    }

    public void set_resizable(bool rows, bool columns)
    {
        resizeRows = rows;
        resizeColumns = columns;
    }

    public void set_margins(int x, int y)
    {
        marginX = x;
        marginY = y;
    }

    public void set_single_line(bool value)
    {
        singleLine = value;
    }

    public void set_tip_mode(int mode)
    {
        if (mode == tipMode)
            return;

        tipMode = mode;
        foreach (ToolTipInfo t in tips)
            t.Delete();
        tips.clear();
        switch (tipMode)
        {
            case TIP_COLUMN:
                tips.resize((int)get_column_count());
                break;
            case TIP_ROW:
                tips.resize((int)get_row_count());
                break;
            case TIP_CELL:
                tips.resize((int)get_cell_count());
                break;
        }

        int id = 1;
        foreach (ToolTipInfo tip in tips)
        {
            tip.clear();
            tip.id = ToolTip_ObjectId(this, id++);
            tip.ids = 0;
        }
    }

    public override ToolTipInfo? get_tool_tip()
    {
        if (tipMode == TIP_TABLE)
            return tip;
        return null;
    }

    public ToolTipInfo? get_row_tip(uint row)
    {
        if (tipMode == TIP_ROW && row < (uint)tips.size())
            return tips[(int)row];
        return null;
    }

    public ToolTipInfo? get_cell_tip(uint row, uint column)
    {
        if (tipMode == TIP_CELL)
            return find_tip(cell_index(row, column));
        return null;
    }

    public override bool layout_lines()
    {
        int columnEdges = columns.size() + 1;
        int rowEdges = rows.size() + 1;
        StdVector<int> columnPixels = new(columnEdges);
        StdVector<int> rowPixels = new(rowEdges);

        Matrix4 projection;
        global::Liberty.Rendering.PipelineExtensions.GetProjection(ClientDALib.Pipeline!, out projection);
        int x, y, w, h;
        ClientDALib.Pipeline!.GetViewport(out x, out y, out w, out h);

        for (int i = 0; i < columnEdges - 1; i++)
        {
            Vector p = transform * new Vector(columns[i], 0.0f, 0.0f);
            Vector4 s = projection * new Vector4(p.X, p.Y, p.Z, 1.0f);
            if (s.W == 0.0f)
            {
                columnPixels[i] = i > 0 ? columnPixels[i - 1] : 0;
            }
            else
            {
                float sx = s.X * (1.0f / s.W);
                float pixel = (1.0f - sx) * w * 0.5f + x;
                columnPixels[i] = FloatToInt(i > 0 ? pixel - columnPixels[0] : pixel);
            }
        }
        columnPixels[columnEdges - 1] = pixelWidth;
        columnPixels[0] = 0;

        for (int i = 0; i < rowEdges - 1; i++)
        {
            Vector p = transform * new Vector(0.0f, rows[i], 0.0f);
            Vector4 s = projection * new Vector4(p.X, p.Y, p.Z, 1.0f);
            if (s.W == 0.0f)
            {
                rowPixels[i] = i > 0 ? rowPixels[i - 1] : 0;
            }
            else
            {
                float sy = s.Y * (1.0f / s.W);
                float pixel = (sy + 1.0f) * h * 0.5f + y;
                rowPixels[i] = FloatToInt(i > 0 ? pixel - rowPixels[0] : pixel);
            }
        }
        rowPixels[rowEdges - 1] = pixelHeight;
        rowPixels[0] = 0;

        int index = 0;
        for (int row = 0; row < rowEdges - 1; row++)
        {
            for (int column = 0; column < columnEdges - 1; column++)
            {
                UIFastTable.Cell cell = cells[index++];
                cell.layout.nodes.clear();

                global::Liberty.Platform.Interop.Rect rect = default;
                rect.Top = rowPixels[row] + marginY;
                rect.Bottom = rowPixels[row + 1] - marginY;
                rect.Left = columnPixels[column] + marginX;
                rect.Right = columnPixels[cell.span ? columnEdges - 1 : column + 1] - marginX;
                cell.layout.nodes.push_back(new RDLNodePtr(new ClipNode(rect)));
                LayoutRichText(trc, cell.text, rect.Right - rect.Left, cell.layout, rect.Left, rect.Top, singleLine,
                    ref global::System.Runtime.CompilerServices.Unsafe.NullRef<int>(), true);

                lines.nodes.push_back(new RDLNodePtr(new RDLRefNode(cell.layout)));
            }
        }
        return true;
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        bool result = base.setup(parent, 0);

        UIPage.TableParams? create = param.AsObject<UIPage.TableParams>();
        if (create != null)
        {
            tableWidth = create.width;
            tableHeight = create.height;
            rows.resize((int)create.rows);
            columns.resize((int)create.columns);
            cells.resize((int)(create.rows * create.columns));
            rowInfo.resize((int)create.rows);
        }

        if (get_column_count() > 0 && get_row_count() > 0)
        {
            float rowHeight = tableHeight / get_row_count();
            float columnWidth = tableWidth / get_column_count();
            for (uint i = 0; i < get_row_count(); i++)
                rows[(int)i] = -(i * rowHeight);
            for (uint i = 0; i < get_column_count(); i++)
                columns[(int)i] = i * columnWidth;
        }

        set_size(tableWidth, tableHeight);
        return result;
    }

    public override void place(in Transform transform)
    {
        base.place(transform);

        float w;
        inverse = this.transform.GeneralInverse(out w);
        update_cell(0, 0);
    }

    public override void move_to(in Vector position)
    {
        base.move_to(position);

        float w;
        inverse = transform.GeneralInverse(out w);
        update_cell(0, 0);
    }

    public override void update()
    {
        base.update();

        Win3D? capture = Win3D_GetCapture();
        if (capture == this && dragging)
        {
            Vector mouse = Win3D_GetMousePosition();
            mouse *= transform.Translation.Z / mouse.Z;
            Vector local = inverse.RotateTranslate(mouse);
            if (dragColumn)
            {
                set_column_pos(dragIndex, local.X + dragOffset);
                Mouse_SetCursor("Stretch", false);
            }
            else
            {
                set_row_pos(dragIndex, local.Y + dragOffset);
                Mouse_SetCursor("Arrow", false);
            }
            return;
        }
        if (capture != null)
            return;

        Vector mouse2 = Win3D_GetMousePosition();
        mouse2 *= transform.Translation.Z / mouse2.Z;
        Vector local2 = inverse.RotateTranslate(mouse2);

        mouseRow = mouseColumn = unchecked((uint)-1);
        highlighted = false;
        overEdge = false;
        dragging = false;

        if (local2.X < 0.0f || local2.X >= tableWidth || local2.Y > 0.0f || local2.Y <= -tableHeight)
            return;

        float left = columns.empty() ? 0.0f : columns[0];
        float right = 0.0f;
        for (uint i = 0; i < (uint)columns.size(); i++)
        {
            right = i + 1 < (uint)columns.size() ? columns[(int)(i + 1)] : tableWidth;
            if (local2.X >= left && local2.X < right)
            {
                mouseColumn = i;
                break;
            }
            left = right;
        }

        float top = rows.empty() ? 0.0f : rows[0];
        float bottom = 0.0f;
        for (uint i = 0; i < (uint)rows.size(); i++)
        {
            bottom = i + 1 < (uint)rows.size() ? rows[(int)(i + 1)] : -tableHeight;
            if (local2.Y <= top && local2.Y > bottom)
            {
                mouseRow = i;
                break;
            }
            top = bottom;
        }

        if (hasTip)
        {
            ToolTipInfo? tip;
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
            if (tip != null && tip.ids != 0)
                ToolTip_Request(tip);
        }

        if (resizeColumns && mouseRow >= headerRows)
        {
            if (mouseColumn > 0 && local2.X - left < grabDistance)
            {
                Mouse_SetCursor("Stretch", false);
                dragOffset = left - local2.X;
                overEdge = true;
                dragIndex = mouseColumn;
                dragColumn = true;
                return;
            }
            if (columns.size() >= 2 && mouseColumn < (uint)(columns.size() - 2))
            {
                float distance = right - local2.X;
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
                float distance = top - local2.Y;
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
            if (rows.size() >= 2 && mouseRow < (uint)(rows.size() - 2))
            {
                float distance = local2.Y - bottom;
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

        if (mouseRow < (uint)rows.size() && rowInfo[(int)mouseRow].highlight)
        {
            highlightRow = mouseRow;
            highlighted = true;
        }
        Mouse_SetCursor("Arrow", false);
    }

    public override void draw()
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

        base.draw();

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
            for (uint i = 1; i < (uint)rows.size(); i++)
            {
                if (rowInfo[(int)i].line)
                {
                    glVertex3f(0.0f, rows[(int)i], 0.0f);
                    glVertex3f(tableWidth, rows[(int)i], 0.0f);
                }
            }
        }
        if (columnLines)
        {
            float top = headerRows > 0 ? rows[(int)headerRows] : 0.0f;
            for (uint i = 1; i < (uint)columns.size(); i++)
            {
                glVertex3f(columns[(int)i], top, 0.0f);
                glVertex3f(columns[(int)i], -tableHeight, 0.0f);
            }
        }
        glEnd();

        if (!selectionBar && highlighted)
        {
            uint first = highlightRow;
            uint last = first;
            int group = rowInfo[(int)first].group;
            if (group != 0)
            {
                while (first > 0 && rowInfo[(int)(first - 1)].group == group)
                    first--;
                while (last + 1 < (uint)rows.size() && rowInfo[(int)(last + 1)].group == group)
                    last++;
            }

            RGBA color = BlinkColor(colorYellow);
            global::System.Span<byte> colorBytes = stackalloc byte[] { color.r, color.g, color.b, color.a };
            glColor4ubv(colorBytes);
            glBegin(GL_LINE_LOOP);
            RowsVertices(this, first, last);
            glEnd();
        }
    }

    public override void on_mouse_leave(in Vector mouse)
    {
        Mouse_SetCursor("Arrow", false);
    }

    public override bool on_mouse_button(WinEvent? @event)
    {
        if (@event!.key == KEY_BUTTON0)
        {
            if (@event.type == WINEVENT_DOUBLE_CLICKED)
            {
                if (highlighted)
                {
                    uint row = highlightRow;
                    if (select(row) && parent != null)
                        parent.handle_command(TABLE_DOUBLECLICKED, MsgArg.Of(this), row);
                }
                return true;
            }
            if (@event.type == WINEVENT_PRESSED)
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
                if (parent != null)
                    parent.handle_command(TABLE_CLICKED, MsgArg.Of(this), (mouseRow << 16) | mouseColumn);
                return true;
            }
            if (Win3D_GetCapture() == this && dragging)
            {
                dragging = false;
                Win3D_ReleaseCapture(this);
                return true;
            }
        }
        return base.on_mouse_button(@event);
    }

    public override bool hit_test(in Vector mouse)
    {
        Vector p = mouse;
        p *= transform.Translation.Z / p.Z;
        Vector local = inverse.RotateTranslate(p);
        return local.X >= 0.0f && local.X < tableWidth && local.Y <= 0.0f && -tableHeight < local.Y;
    }
}

public partial class UIScrollTable
{
    public UIScrollTable()
    {
        callback = null;
        callbackData = null;
        total = 0;
        @fixed = 0;
        scroll = null;
    }

    protected override void Destruct()
    {
        base.Destruct();
    }

    public void set_range(int total, int @fixed)
    {
        this.total = total;
        this.@fixed = @fixed;
        uint shown = (uint)(rows.size() - @fixed);
        if ((uint)total <= shown)
        {
            scroll!.set_pos(0.0f);
            scroll.hide();
        }
        else
        {
            scroll!.show();
            scroll.set_range(0.0f, (float)total);
            scroll.set_page((float)shown);
            scroll.set_step(1.0f);
        }
        invalidate(true, true);
    }

    public int get_pos()
    {
        return FloatToInt(scroll!.get_pos());
    }

    public void set_callback(UIScrollTable.Callback? callback, object? data)
    {
        this.callback = callback;
        callbackData = data;
        if (callback != null)
            callback(callbackData, get_pos(), rows.size() - @fixed);
    }

    public override bool setup(Win3D? parent, MsgArg param)
    {
        if (!base.setup(parent, param))
            return false;

        scroll = create_scroll_bar();
        set_range(rows.size(), 0);
        scroll!.set_pos(0.0f);
        return true;
    }

    public void set_scroll_distance(float distance)
    {
        margin = distance;
        if (scroll != null)
        {
            scroll.set_offset(transform.Orientation * new Vector(distance + width, 0.0f, 0.0f));
            scroll.place(transform);
        }
    }

    public override bool handle_command(int command, MsgArg arg1, MsgArg arg2)
    {
        if (command == SCROLL_MOVED)
        {
            if (arg1 == MsgArg.Of(scroll))
            {
                if (callback != null)
                    callback(callbackData, get_pos(), rows.size() - @fixed);
                return true;
            }
            if (arg1 == MsgArg.Of(scrollH))
                return true;
        }
        return base.handle_command(command, arg1, arg2);
    }
}

internal static partial class UIFastTable_cpp
{
    internal static readonly byte[] defaultLineColor = new byte[] { 0, 255, 0, 255 };
    internal static readonly byte[] defaultSelectColor = new byte[] { 160, 0, 0, 160 };
    internal static readonly byte[] defaultHighlightColor = new byte[] { 128, 128, 128, 128 };

    internal static int GetBinarySize(RegKeyStack key, string? name)
    {
        global::Microsoft.Win32.RegistryKey? top = key.top();
        object? value = top?.GetValue(name);
        if (value == null || top!.GetValueKind(name) != global::Microsoft.Win32.RegistryValueKind.Binary)
            return -1;
        return ((byte[])value).Length;
    }

    internal static int GetBinary(RegKeyStack key, string? name, global::System.Span<byte> buffer, uint size)
    {
        global::Microsoft.Win32.RegistryKey? top = key.top();
        object? value = top?.GetValue(name);
        if (value == null || top!.GetValueKind(name) != global::Microsoft.Win32.RegistryValueKind.Binary)
            return -1;
        byte[] bytes = (byte[])value;
        if ((uint)bytes.Length > size)
            return -1;
        new global::System.ReadOnlySpan<byte>(bytes).CopyTo(buffer);
        return bytes.Length;
    }

    internal static void ReadFloats(RegKeyStack key, string? name, StdVector<float> values)
    {
        int size = GetBinarySize(key, name);
        if (size == -1)
            return;

        StdVector<float> data = new((int)((uint)size / sizeof(float) + 1));
        if (GetBinary(key, name, global::System.Runtime.InteropServices.MemoryMarshal.AsBytes(data.data()), (uint)size) == size)
        {
            data.resize((int)((uint)size / sizeof(float)));
            values.CopyFrom(data);
        }
    }

    internal static void RowsVertices(UIFastTable? table, uint first, uint last)
    {
        glVertex3f(table!.columns[0], table.rows[(int)first], 0.0f);
        glVertex3f(table.tableWidth, table.rows[(int)first], 0.0f);
        float bottom = last + 1 < (uint)table.rows.size() ? table.rows[(int)(last + 1)] : -table.tableHeight;
        glVertex3f(table.tableWidth, bottom, 0.0f);
        glVertex3f(table.columns[0], bottom, 0.0f);
    }

    internal static WINFACTORY<UIFastTable> factory;
    internal static WINFACTORY<UIScrollTable> scrollFactory;
}
