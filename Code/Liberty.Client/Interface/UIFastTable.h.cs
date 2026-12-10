global using static Liberty.Client.UIFastTable_h;

namespace Liberty.Client;

public partial class UITableState
{
    public StdVector<float> rows = new();
    public StdVector<float> columns = new();
}

public partial class UIFastTable : BaseRichTextWin
{
    public partial class RefCounter
    {
        public RefCounter()
        {
            count = 1;
        }

        protected virtual void Destruct()
        {
        }

        public void Delete() => Destruct();

        public void add_ref()
        {
            count++;
        }

        public void release()
        {
            if (count > 0)
                count--;
            if (count == 0)
            {
                count = 1;
                Delete();
                return;
            }
        }

        public uint count;
    }

    public partial class RefPtr
    {
        public RefPtr()
        {
            ptr = null;
        }

        protected virtual void Destruct()
        {
            clear();
        }

        public void Delete() => Destruct();

        public void clear()
        {
            if (ptr != null)
            {
                ptr.release();
                ptr = null;
            }
        }

        public void CopyFrom(UIFastTable.RefCounter? p)
        {
            if (ptr != p)
            {
                clear();
                if ((ptr = p) != null)
                    ptr.add_ref();
            }
        }

        public UIFastTable.RefCounter? ptr;
    }

    public partial class Row : IClone<Row>
    {
        public Row()
        {
            highlight = selectable = true;
            line = true;
            group = 0;
        }

        public bool highlight;
        public bool selectable;
        public bool line;
        public int group;
        public UIFastTable.RefPtr data = new();

        protected virtual void Destruct()
        {
            data.Delete();
        }

        public void Delete() => Destruct();

        public Row Clone()
        {
            Row copy = new();
            copy.highlight = highlight;
            copy.selectable = selectable;
            copy.line = line;
            copy.group = 0;
            copy.data.clear();
            if ((copy.data.ptr = data.ptr) != null)
                copy.data.ptr.add_ref();
            return copy;
        }

    }

    public partial class Cell
    {
        public Cell()
        {
            span = false;
        }

        public RenderDisplayList text = new();
        public RenderDisplayList layout = new();
        public bool span;

        protected virtual void Destruct()
        {
            layout.Delete();
            text.Delete();
        }

        public void Delete() => Destruct();
    }

    public partial class Create : UIPage.TableParams
    {
    }

    public const int TIP_TABLE = 0;
    public const int TIP_ROW = 2;
    public const int TIP_CELL = 3;

    protected override void Destruct()
    {
        foreach (ToolTipInfo t in tips)
            t.Delete();
        foreach (UIFastTable.Row r in rowInfo)
            r.Delete();
        foreach (UIFastTable.Cell c in cells)
            c.Delete();
        base.Destruct();
    }

    public uint get_row_count()
    {
        return (uint)rows.size();
    }

    public uint get_column_count()
    {
        return (uint)columns.size();
    }

    public uint get_cell_count()
    {
        return (uint)cells.size();
    }

    public bool has_cell(uint row, uint column)
    {
        return row < (uint)rows.size() && column < (uint)columns.size();
    }

    public uint cell_index(uint row, uint column)
    {
        return (uint)columns.size() * row + column;
    }

    public UIFastTable.Cell? find_cell(uint row, uint column)
    {
        if (has_cell(row, column))
        {
            uint index = cell_index(row, column);
            if (index < (uint)cells.size())
                return cells[(int)index];
        }
        return null;
    }

    public ToolTipInfo? find_tip(uint index)
    {
        if (index < (uint)tips.size())
            return tips[(int)index];
        return null;
    }

    public float tableWidth;
    public float tableHeight;
    public StdVector<UIFastTable.Cell> cells = new(() => new UIFastTable.Cell());
    public StdVector<float> rows = new();
    public StdVector<float> columns = new();
    public StdVector<UIFastTable.Row> rowInfo = new(() => new UIFastTable.Row());
    public bool selected;
    public uint selectedRow;
    public uint mouseColumn;
    public uint mouseRow;
    public bool highlighted;
    public uint highlightRow;
    public byte[] lineColor = new byte[4];
    public byte[] selectColor = new byte[4];
    public byte[] highlightColor = new byte[4];
    public bool resizeColumns;
    public Transform inverse = Transform.Identity;
    public bool overEdge;
    public bool dragging;
    public uint dragIndex;
    public float dragOffset;
    public bool singleLine;
    public bool columnLines;
    public bool borderTop;
    public bool borderBottom;
    public bool borderLeft;
    public bool borderRight;
    public bool selectionBar;
    public uint headerRows;
    public int tipMode;
    public StdVector<ToolTipInfo> tips = new(() => new ToolTipInfo());
    public int marginX;
    public int marginY;
}

public partial class UIScrollTable : UIFastTable
{
    public delegate void Callback(object? data, int pos, int count);

    public UIScrollTable.Callback? callback;
    public int @fixed;
    public object? callbackData;
    public UIScroll? scroll;
}

public static partial class UIFastTable_h
{
    public const int TABLE_CLICKED = 0xF001;
    public const int TABLE_DOUBLECLICKED = 0xF002;
    public const int TABLE_SELECTED = 0x300D;
}
