
namespace Liberty.Client;
using static Liberty.Client.UITable_cpp;

internal static partial class UITable_cpp
{
    internal static readonly byte[] defaultLineColor = new byte[] { 0, 255, 0, 255 };
    internal static readonly byte[] defaultSelectColor = new byte[] { 160, 0, 0, 160 };
    internal static readonly byte[] defaultHighlightColor = new byte[] { 128, 128, 128, 128 };

    public partial class UITable : Win3D
    {
        public partial class Row
        {
            public bool highlight = true;
            public bool selectable = true;
        }

        public partial class Cell
        {
            public BaseRichTextWin? window;
        }

        private Vector to_plane(in Vector mouse)
        {
            Vector p = mouse;
            p *= transform.Translation.Z / p.Z;
            return inverse * p;
        }

        private bool on_table(in Vector point)
        {
            return point.X >= 0.0f && point.X < tableWidth && point.Y <= 0.0f && point.Y > -tableHeight;
        }

        private UITable.Cell? find_cell(uint row, uint column)
        {
            if (row < (uint)rows.size() && column < (uint)columns.size())
            {
                int index = columns.size() * (int)row + (int)column;
                if (index < cells.size())
                    return cells[index];
            }
            return null;
        }

        private bool select(uint row)
        {
            if (row < (uint)rows.size() && rowInfo[(int)row].selectable && rowInfo[(int)row].highlight)
            {
                selectedRow = row;
                selected = true;
                return true;
            }
            return false;
        }

        private void draw_row(uint row, global::System.ReadOnlySpan<byte> color)
        {
            float bottom = row + 1 < (uint)rows.size() ? rows[(int)(row + 1)] : -tableHeight;
            glColor4ubv(color);
            glBegin(GL_QUADS);
            glVertex3f(columns[0], rows[(int)row], 0.0f);
            glVertex3f(tableWidth, rows[(int)row], 0.0f);
            glVertex3f(tableWidth, bottom, 0.0f);
            glVertex3f(columns[0], bottom, 0.0f);
            glEnd();
        }

        private float tableWidth = 0.0f;
        private float tableHeight = 0.0f;
        private StdVector<UITable.Cell> cells = new(() => new UITable.Cell());
        private StdVector<float> rows = new();
        private StdVector<float> columns = new();
        private StdVector<UITable.Row> rowInfo = new(() => new UITable.Row());
        private bool selected = false;
        private uint selectedRow = 0;
        private bool highlighted = false;
        private uint highlightRow = 0;
        private byte[] lineColor = new byte[4];
        private byte[] selectColor = new byte[4];
        private byte[] highlightColor = new byte[4];
        private float grabDistance = 0.004f;
        private bool resizeColumns = true;
        private bool resizeRows = true;
        private Transform inverse = Transform.Identity;
        private nint cursorNS;
        private nint cursorWE;
        private nint cursor;
        private bool overEdge = false;
        private bool dragging = false;
        private bool dragColumn = false;
        private uint dragIndex = 0;
        private float dragOffset = 0.0f;
    }

    internal static WINFACTORY<UITable> factory;

    public partial class UITable
    {
        public UITable()
        {
            defaultLineColor.CopyTo(lineColor, 0);
            defaultHighlightColor.CopyTo(highlightColor, 0);
            defaultSelectColor.CopyTo(selectColor, 0);
            cursorNS = global::Liberty.Platform.Gdi.LoadImage(0, 32645, 2, 0, 0, 0x8000);
            cursorWE = global::Liberty.Platform.Gdi.LoadImage(0, 32644, 2, 0, 0, 0x8000);
            cursor = global::Liberty.Platform.Cursor.Get();
        }

        private bool set_column_pos(uint column, float x)
        {
            if (column == 0 || column >= (uint)columns.size())
                return false;

            uint before = column - 1;
            uint count = 2;
            if (before + 2 > (uint)columns.size())
                count = (uint)columns.size() - before;
            float distance = grabDistance + grabDistance;
            float low = distance + columns[(int)before];
            float high = (column + 1 == (uint)columns.size() ? tableWidth : columns[(int)(column + 1)]) - distance;
            if (x < low)
                x = low;
            else if (x > high)
                x = high;
            if (x != columns[(int)column])
            {
                columns[(int)column] = x;
                layout(0, 0, before, count);
            }
            return true;
        }

        private bool set_row_pos(uint row, float y)
        {
            if (row == 0 || row >= (uint)rows.size())
                return false;

            uint before = row - 1;
            uint count = 2;
            if (before + 2 > (uint)rows.size())
                count = (uint)rows.size() - before;
            float distance = grabDistance + grabDistance;
            float high = rows[(int)before] - distance;
            float low = (row + 1 == (uint)rows.size() ? -tableHeight : rows[(int)(row + 1)]) + distance;
            if (y < low)
                y = low;
            else if (y > high)
                y = high;
            if (rows[(int)row] != y)
            {
                rows[(int)row] = y;
                layout(before, count, 0, 0);
            }
            return true;
        }

        private void layout(uint row, uint rowCount, uint column, uint columnCount)
        {
            if (row >= (uint)rows.size() || column >= (uint)columns.size())
                return;

            if (rowCount == 0)
                rowCount = (uint)rows.size() - row;
            if (columnCount == 0)
                columnCount = (uint)columns.size() - column;

            for (uint r = row; r < row + rowCount; r++)
            {
                float height = r < (uint)(rows.size() - 1) ? rows[(int)r] - rows[(int)(r + 1)] : rows[(int)r] + tableHeight;
                for (uint c = column; c < column + columnCount; c++)
                {
                    UITable.Cell? cell = find_cell(r, c);
                    if (cell == null || cell.window == null)
                        continue;

                    Transform t = Transform.Identity;
                    t.Translation = new Vector(columns[(int)c], rows[(int)r], 0.0f);
                    cell.window.place(transform * t);
                    float width = c < (uint)(columns.size() - 1) ? columns[(int)(c + 1)] - columns[(int)c] : tableWidth - columns[(int)c];
                    cell.window.set_size(width, height);
                    cell.window.update_rect();
                }
            }
        }

        public override bool setup(Win3D? parent, MsgArg param)
        {
            base.setup(parent, param);

            UIPage.TableParams? create = param.AsObject<UIPage.TableParams>();
            if (create != null)
            {
                tableWidth = create.width;
                tableHeight = create.height;
                rows.resize((int)create.rows);
                columns.resize((int)create.columns);
                cells.resize((int)(create.columns * create.rows));
                rowInfo.resize((int)create.rows);
            }

            if (!columns.empty() && !rows.empty())
            {
                float rowHeight = tableHeight / rows.size();
                float columnWidth = tableWidth / columns.size();
                for (uint i = 0; i < (uint)rows.size(); i++)
                    rows[(int)i] = -(i * rowHeight);
                for (uint i = 0; i < (uint)columns.size(); i++)
                    columns[(int)i] = i * columnWidth;
            }
            return true;
        }

        public override void place(in Transform t)
        {
            base.place(t);

            float w;
            inverse = transform.GeneralInverse(out w);
            layout(0, 0, 0, 0);
        }

        public override void move_to(in Vector position)
        {
            transform.Translation = position;

            float w;
            inverse = transform.GeneralInverse(out w);
            layout(0, 0, 0, 0);
        }

        public override void update()
        {
            base.update();

            if (Win3D_GetCapture() == this && dragging)
            {
                Vector local = to_plane(Win3D_GetMousePosition());
                if (dragColumn)
                {
                    set_column_pos(dragIndex, local.X + dragOffset);
                    global::Liberty.Platform.Cursor.Set(cursorWE);
                }
                else
                {
                    set_row_pos(dragIndex, local.Y + dragOffset);
                    global::Liberty.Platform.Cursor.Set(cursorNS);
                }
                return;
            }

            if (Win3D_GetCapture() != null)
                return;

            Vector local2 = to_plane(Win3D_GetMousePosition());
            highlighted = false;
            overEdge = false;
            dragging = false;

            if (!on_table(local2))
                return;

            if (resizeColumns)
            {
                for (uint i = 1; i < (uint)columns.size(); i++)
                {
                    float x = columns[(int)i];
                    if (global::System.Math.Abs(local2.X - x) < grabDistance)
                    {
                        global::Liberty.Platform.Cursor.Set(cursorWE);
                        dragIndex = i;
                        overEdge = true;
                        dragOffset = x - local2.X;
                        dragColumn = true;
                        return;
                    }
                }
            }

            for (uint i = 0; i < (uint)rows.size(); i++)
            {
                float top = rows[(int)i];
                float bottom = i + 1 < (uint)rows.size() ? rows[(int)(i + 1)] : -tableHeight;
                if (resizeRows && i > 0 && global::System.Math.Abs(local2.Y - top) < grabDistance)
                {
                    global::Liberty.Platform.Cursor.Set(cursorNS);
                    dragIndex = i;
                    dragColumn = false;
                    dragOffset = top - local2.Y;
                    overEdge = true;
                    return;
                }
                if (local2.Y <= top && local2.Y > bottom)
                {
                    if (rowInfo[(int)i].highlight)
                    {
                        highlightRow = i;
                        highlighted = true;
                    }
                    break;
                }
            }
            global::Liberty.Platform.Cursor.Set(cursor);
        }

        public override void draw()
        {
            glBeginFlatDraw(transform);
            if (selected)
                draw_row(selectedRow, selectColor);
            if (highlighted)
                draw_row(highlightRow, highlightColor);

            base.draw();

            glBeginFlatDraw(transform);
            glColor4ubv(lineColor);
            glBegin(GL_LINE_LOOP);
            glVertex3f(0.0f, 0.0f, 0.0f);
            glVertex3f(tableWidth, 0.0f, 0.0f);
            glVertex3f(tableWidth, -tableHeight, 0.0f);
            glVertex3f(0.0f, -tableHeight, 0.0f);
            glEnd();

            glBegin(GL_LINES);
            foreach (float y in rows)
            {
                glVertex3f(0.0f, y, 0.0f);
                glVertex3f(tableWidth, y, 0.0f);
            }
            foreach (float x in columns)
            {
                glVertex3f(x, 0.0f, 0.0f);
                glVertex3f(x, -tableHeight, 0.0f);
            }
            glEnd();
        }

        public override bool on_mouse_button(WinEvent? @event)
        {
            if (@event!.key == KEY_BUTTON0)
            {
                if (@event.type == WINEVENT_PRESSED)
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
            return base.on_mouse_button(@event);
        }

        public override bool hit_test(in Vector mouse)
        {
            return on_table(to_plane(mouse));
        }
    }
}
