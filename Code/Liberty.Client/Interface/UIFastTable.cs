using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Platform.Interop;
using Liberty.Rendering;
using Microsoft.Win32;

namespace Liberty.Client.Interface;

public class UIFastTable : BaseRichTextWindow
{
    public class CountedRowData
    {
        public CountedRowData() => Count = 1;

        public virtual void Delete()
        {
        }

        public void AddReference() => Count++;

        public void Release()
        {
            if (Count > 0)
                Count--;
            if (Count == 0)
            {
                Count = 1;
                Delete();
                return;
            }
        }

        public uint Count;
    }

    public class RowDataReference
    {
        public RowDataReference() => Target = null;

        public virtual void Delete() => Clear();

        public void Clear()
        {
            if (Target != null)
            {
                Target.Release();
                Target = null;
            }
        }

        public void CopyFrom(UIFastTable.CountedRowData? data)
        {
            if (Target != data)
            {
                Clear();
                if ((Target = data) != null)
                    Target.AddReference();
            }
        }

        public UIFastTable.CountedRowData? Target;
    }

    public class Row
    {
        public Row()
        {
            Highlight = Selectable = true;
            Line = true;
        }

        public bool Highlight;

        public bool Selectable;

        public bool Line;

        public int Group;

        public readonly UIFastTable.RowDataReference Data = new();

        public virtual void Delete() => Data.Delete();
    }

    public class Cell
    {
        public Cell() => Span = false;

        public readonly RenderDisplayList Text = new();

        public readonly RenderDisplayList Layout = new();

        public bool Span;

        public virtual void Delete()
        {
            Layout.Delete();
            Text.Delete();
        }
    }

    public class Create : UIPage.TableParameters
    {
    }

    public override void Delete()
    {
        foreach (ToolTipInfo tip in Tips)
            tip.Delete();
        foreach (UIFastTable.Row row in RowInfo)
            row.Delete();
        foreach (UIFastTable.Cell cell in Cells)
            cell.Delete();
        base.Delete();
    }

    public uint GetRowCount() => (uint)Rows.Length;

    public uint GetColumnCount() => (uint)Columns.Length;

    public uint GetCellCount() => (uint)Cells.Count;

    public bool HasCell(uint row, uint column) => row < (uint)Rows.Length && column < (uint)Columns.Length;

    public uint CellIndex(uint row, uint column) => (uint)Columns.Length * row + column;

    public UIFastTable.Cell? FindCell(uint row, uint column)
    {
        if (HasCell(row, column))
        {
            uint index = CellIndex(row, column);
            if (index < (uint)Cells.Count)
                return Cells[(int)index];
        }
        return null;
    }

    public ToolTipInfo? FindTip(uint index)
    {
        if (index < (uint)Tips.Count)
            return Tips[(int)index];
        return null;
    }

    public float TableWidth;

    public float TableHeight;

    public readonly List<UIFastTable.Cell> Cells = [];

    public float[] Rows = [];

    public float[] Columns = [];

    public readonly List<UIFastTable.Row> RowInfo = [];

    public bool Selected;

    public uint SelectedRow;

    public uint MouseColumn;

    public uint MouseRow;

    public bool Highlighted;

    public uint HighlightRow;

    public readonly byte[] LineColor = new byte[4];

    public readonly byte[] SelectColor = new byte[4];

    public readonly byte[] HighlightColor = new byte[4];

    public bool ResizeColumns;

    public Transform Inverse = Transform.Identity;

    public bool OverEdge;

    public bool Dragging;

    public uint DragIndex;

    public float DragOffset;

    public bool SingleLine;

    public bool ColumnLines;

    public bool BorderTop;

    public bool BorderBottom;

    public bool BorderLeft;

    public bool BorderRight;

    public bool SelectionBar;

    public uint HeaderRows;

    public TableToolTipMode TipMode;

    public readonly List<ToolTipInfo> Tips = [];

    public int MarginX;

    public int MarginY;

    public UIFastTable()
    {
        TableWidth = 0.0f;
        TableHeight = 0.0f;
        Selected = false;
        SelectedRow = 0;
        Highlighted = false;
        HighlightRow = 0;
        ResizeColumns = true;
        MouseColumn = unchecked((uint)-1);
        MouseRow = unchecked((uint)-1);
        s_defaultLineColor.CopyTo(LineColor, 0);
        s_defaultHighlightColor.CopyTo(HighlightColor, 0);
        s_defaultSelectColor.CopyTo(SelectColor, 0);
        OverEdge = false;
        Dragging = false;
        DragIndex = 0;
        DragOffset = 0.0f;
        SingleLine = false;
        ColumnLines = true;
        BorderTop = true;
        BorderBottom = true;
        BorderLeft = true;
        BorderRight = true;
        SelectionBar = true;
        HeaderRows = 0;
        TipMode = TableToolTipMode.Table;
        MarginX = MarginY = 2;
    }

    public void SetBorder(bool left, bool right, bool top, bool bottom)
    {
        BorderTop = top;
        BorderBottom = bottom;
        BorderLeft = left;
        BorderRight = right;
    }

    public void SetHeaderRows(uint row)
    {
        if (row < (uint)Rows.Length)
            HeaderRows = row;
    }

    public void ClearCell(uint row, uint column)
    {
        if (FindCell(row, column) is not { } cell)
            return;
        cell.Text.Nodes.Clear();
        Invalidate(true, true);
    }

    public bool GetCell(uint row, uint column, [NotNullWhen(true)] ref RenderDisplayList? list)
    {
        if (FindCell(row, column) is not { } cell)
            return false;
        list = cell.Text;
        return true;
    }

    public void UpdateCell(uint row, uint column)
    {
        if (HasCell(row, column))
            Invalidate(true, true);
    }

    public void SetCellSpan(uint row, uint column, bool span)
    {
        UIFastTable.Cell? cell = FindCell(row, column);
        cell?.Span = span;
    }

    public void SetColumnPosition(uint column, float left)
    {
        if (column == 0 || column >= (uint)Columns.Length)
            return;

        float distance = 2.0f * GrabDistance;
        float low = distance + Columns[(int)(column - 1)];
        float high = (column + 1 == (uint)Columns.Length ? TableWidth : Columns[(int)(column + 1)]) - distance;
        if (left < low)
            left = low;
        else if (left > high)
            left = high;
        if (left != Columns[(int)column])
        {
            Columns[(int)column] = left;
            UpdateCell(0, column - 1);
        }
    }

    public UIFastTable.Row RequireRow(uint row) => GetRow(row) ?? throw new InvalidOperationException("The table has no such row.");

    public UIFastTable.Row? GetRow(uint row)
    {
        if (row < (uint)Rows.Length)
            return RowInfo[(int)row];
        return null;
    }

    public void GetState(UITableState state)
    {
        state.Columns = [.. Columns];
        state.Rows = [.. Rows];
    }

    public void SetState(UITableState state)
    {
        if (state.Columns.Length != Columns.Length || state.Rows.Length != Rows.Length ||
            (Columns.Length != 0 && state.Columns[0] != Columns[0]) || (Rows.Length != 0 && state.Rows[0] != Rows[0]))
        {
            Log.Notice("Table state does not match table.");
            return;
        }

        state.Columns.CopyTo(Columns, 0);
        state.Rows.CopyTo(Rows, 0);
        if (Rows.Length != 0 && Columns.Length != 0)
            Invalidate(true, true);
    }

    public void ClearSelection() => Selected = false;

    public bool Select(uint row)
    {
        if (row >= GetRowCount() || !RowInfo[(int)row].Selectable || !RowInfo[(int)row].Highlight)
            return false;

        uint old = 0;
        bool changed = !(GetSelection(ref old) && old == row);
        SelectedRow = row;
        Selected = true;
        if (Parent != null && changed)
            Parent.HandleCommand(WindowCommand.TableSelected, this, (int)row);
        return true;
    }

    public bool GetSelection(ref uint row)
    {
        if (!Selected)
            return false;
        row = SelectedRow;
        return true;
    }

    public void SetLineColor(in Rgba color)
    {
        LineColor[0] = color.R;
        LineColor[1] = color.G;
        LineColor[2] = color.B;
        LineColor[3] = color.A;
    }

    public void SetMargins(int marginX, int marginY)
    {
        MarginX = marginX;
        MarginY = marginY;
    }

    public void SetTipMode(TableToolTipMode mode)
    {
        if (mode == TipMode)
            return;

        TipMode = mode;
        foreach (ToolTipInfo oldTip in Tips)
            oldTip.Delete();
        Tips.Clear();
        int tipCount = TipMode switch
        {
            TableToolTipMode.Row => (int)GetRowCount(),
            TableToolTipMode.Cell => (int)GetCellCount(),
            _ => 0,
        };
        for (int tipIndex = 0; tipIndex < tipCount; tipIndex++)
            Tips.Add(new ToolTipInfo());

        int id = 1;
        foreach (ToolTipInfo tip in Tips)
        {
            tip.Clear();
            tip.Id = ToolTipObjectId(this, id++);
            tip.TextId = StringId.None;
        }
    }

    public override ToolTipInfo? GetToolTip()
    {
        if (TipMode == TableToolTipMode.Table)
            return Tip;
        return null;
    }

    public ToolTipInfo? GetRowTip(uint row)
    {
        if (TipMode == TableToolTipMode.Row && row < (uint)Tips.Count)
            return Tips[(int)row];
        return null;
    }

    public ToolTipInfo? GetCellTip(uint row, uint column)
    {
        if (TipMode == TableToolTipMode.Cell)
            return FindTip(CellIndex(row, column));
        return null;
    }

    public override void LayoutLines()
    {
        int columnEdges = Columns.Length + 1;
        int rowEdges = Rows.Length + 1;
        int[] columnPixels = new int[columnEdges];
        int[] rowPixels = new int[rowEdges];

        int viewportX, viewportY, viewportWidth, viewportHeight;
        RenderHost.Pipeline.GetViewport(out viewportX, out viewportY, out viewportWidth, out viewportHeight);

        for (int columnIndex = 0; columnIndex < columnEdges - 1; columnIndex++)
        {
            Vector columnPoint = Transform * new Vector(Columns[columnIndex], 0.0f, 0.0f);
            global::System.Numerics.Vector4 columnClip = PipelineExtensions.Project(RenderHost.Pipeline, columnPoint);
            if (columnClip.W == 0.0f)
            {
                columnPixels[columnIndex] = columnIndex > 0 ? columnPixels[columnIndex - 1] : 0;
            }
            else
            {
                float deviceX = columnClip.X * (1.0f / columnClip.W);
                float pixel = (1.0f - deviceX) * viewportWidth * 0.5f + viewportX;
                columnPixels[columnIndex] = FloatToInt(columnIndex > 0 ? pixel - columnPixels[0] : pixel);
            }
        }
        columnPixels[columnEdges - 1] = PixelWidth;
        columnPixels[0] = 0;

        for (int rowIndex = 0; rowIndex < rowEdges - 1; rowIndex++)
        {
            Vector rowPoint = Transform * new Vector(0.0f, Rows[rowIndex], 0.0f);
            global::System.Numerics.Vector4 rowClip = PipelineExtensions.Project(RenderHost.Pipeline, rowPoint);
            if (rowClip.W == 0.0f)
            {
                rowPixels[rowIndex] = rowIndex > 0 ? rowPixels[rowIndex - 1] : 0;
            }
            else
            {
                float deviceY = rowClip.Y * (1.0f / rowClip.W);
                float pixel = (deviceY + 1.0f) * viewportHeight * 0.5f + viewportY;
                rowPixels[rowIndex] = FloatToInt(rowIndex > 0 ? pixel - rowPixels[0] : pixel);
            }
        }
        rowPixels[rowEdges - 1] = PixelHeight;
        rowPixels[0] = 0;

        int index = 0;
        for (int row = 0; row < rowEdges - 1; row++)
        {
            for (int column = 0; column < columnEdges - 1; column++)
            {
                UIFastTable.Cell cell = Cells[index++];
                cell.Layout.Nodes.Clear();

                Rect cellRectangle = default;
                cellRectangle.Top = rowPixels[row] + MarginY;
                cellRectangle.Bottom = rowPixels[row + 1] - MarginY;
                cellRectangle.Left = columnPixels[column] + MarginX;
                cellRectangle.Right = columnPixels[cell.Span ? columnEdges - 1 : column + 1] - MarginX;
                cell.Layout.Nodes.Add(new RdlEntry(new ClipNode(cellRectangle)));
                Game.Common.RichTextLayout.Layout(TextContext, cell.Text, cellRectangle.Right - cellRectangle.Left, cell.Layout, cellRectangle.Left, cellRectangle.Top, SingleLine,
                    out _, true);

                Lines.Nodes.Add(new RdlEntry(new RdlReferenceNode(cell.Layout)));
            }
        }
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        bool result = base.Setup(parent, null);

        if ((UIPage.TableParameters?)setup is { } create)
        {
            TableWidth = create.Width;
            TableHeight = create.Height;
            Rows = new float[create.Rows];
            Columns = new float[create.Columns];
            for (uint cellIndex = 0; cellIndex < create.Rows * create.Columns; cellIndex++)
                Cells.Add(new UIFastTable.Cell());
            for (uint rowIndex = 0; rowIndex < create.Rows; rowIndex++)
                RowInfo.Add(new UIFastTable.Row());
        }

        if (GetColumnCount() > 0 && GetRowCount() > 0)
        {
            float rowHeight = TableHeight / GetRowCount();
            float columnWidth = TableWidth / GetColumnCount();
            for (uint rowIndex = 0; rowIndex < GetRowCount(); rowIndex++)
                Rows[(int)rowIndex] = -(rowIndex * rowHeight);
            for (uint columnIndex = 0; columnIndex < GetColumnCount(); columnIndex++)
                Columns[(int)columnIndex] = columnIndex * columnWidth;
        }

        SetSize(TableWidth, TableHeight);
        return result;
    }

    public override void Place(in Transform transform)
    {
        base.Place(transform);

        Inverse = this.Transform.GeneralInverse();
        UpdateCell(0, 0);
    }

    public override void MoveTo(in Vector position)
    {
        base.MoveTo(position);

        Inverse = Transform.GeneralInverse();
        UpdateCell(0, 0);
    }

    public override void Update()
    {
        base.Update();

        Window3D? capture = WindowManager.Capture;
        if (capture == this && Dragging)
        {
            Vector mouse = WindowManager.MousePosition;
            mouse *= Transform.Translation.Z / mouse.Z;
            Vector local = Inverse.RotateTranslate(mouse);
            SetColumnPosition(DragIndex, local.X + DragOffset);
            Mouse.SetCursor("Stretch", false);
            return;
        }
        if (capture != null)
            return;

        Vector mouseAtTable = WindowManager.MousePosition;
        mouseAtTable *= Transform.Translation.Z / mouseAtTable.Z;
        Vector localMouse = Inverse.RotateTranslate(mouseAtTable);

        MouseRow = MouseColumn = unchecked((uint)-1);
        Highlighted = false;
        OverEdge = false;
        Dragging = false;

        if (localMouse.X < 0.0f || localMouse.X >= TableWidth || localMouse.Y > 0.0f || localMouse.Y <= -TableHeight)
            return;

        float left = Columns.Length == 0 ? 0.0f : Columns[0];
        float right = 0.0f;
        for (uint columnIndex = 0; columnIndex < (uint)Columns.Length; columnIndex++)
        {
            right = columnIndex + 1 < (uint)Columns.Length ? Columns[(int)(columnIndex + 1)] : TableWidth;
            if (localMouse.X >= left && localMouse.X < right)
            {
                MouseColumn = columnIndex;
                break;
            }
            left = right;
        }

        float top = Rows.Length == 0 ? 0.0f : Rows[0];
        float bottom = 0.0f;
        for (uint rowIndex = 0; rowIndex < (uint)Rows.Length; rowIndex++)
        {
            bottom = rowIndex + 1 < (uint)Rows.Length ? Rows[(int)(rowIndex + 1)] : -TableHeight;
            if (localMouse.Y <= top && localMouse.Y > bottom)
            {
                MouseRow = rowIndex;
                break;
            }
            top = bottom;
        }

        if (HasTip)
        {
            ToolTipInfo? tip;
            tip = TipMode switch
            {
                TableToolTipMode.Row => FindTip(MouseRow),
                TableToolTipMode.Cell => FindTip(CellIndex(MouseRow, MouseColumn)),
                _ => GetToolTip(),
            };
            if (tip != null && tip.TextId != StringId.None)
                Liberty.Client.Screens.ToolTip.RequestTip(tip);
        }

        if (ResizeColumns && MouseRow >= HeaderRows)
        {
            if (MouseColumn > 0 && localMouse.X - left < GrabDistance)
            {
                Mouse.SetCursor("Stretch", false);
                DragOffset = left - localMouse.X;
                OverEdge = true;
                DragIndex = MouseColumn;
                return;
            }
            if (Columns.Length >= 2 && MouseColumn < (uint)(Columns.Length - 2))
            {
                float distance = right - localMouse.X;
                if (distance < GrabDistance)
                {
                    Mouse.SetCursor("Stretch", false);
                    OverEdge = true;
                    DragIndex = MouseColumn + 1;
                    DragOffset = distance;
                    return;
                }
            }
        }

        if (MouseRow < (uint)Rows.Length && RowInfo[(int)MouseRow].Highlight)
        {
            HighlightRow = MouseRow;
            Highlighted = true;
        }
        Mouse.SetCursor("Arrow", false);
    }

    public override void Draw()
    {
        OpenGl.BeginFlatDraw(Transform);

        if (SelectionBar)
        {
            if (Selected)
            {
                OpenGl.Color4ubv(SelectColor);
                OpenGl.Begin(PrimitiveMode.Quads);
                RowsVertices(this, SelectedRow, SelectedRow);
                OpenGl.End();
            }
            if (Highlighted)
            {
                OpenGl.Color4ubv(HighlightColor);
                OpenGl.Begin(PrimitiveMode.Quads);
                RowsVertices(this, HighlightRow, HighlightRow);
                OpenGl.End();
            }
        }

        base.Draw();

        OpenGl.BeginFlatDraw(Transform);

        OpenGl.Color4ubv(LineColor);
        OpenGl.Begin(PrimitiveMode.Lines);
        if (BorderTop)
        {
            OpenGl.Vertex3f(0.0f, 0.0f, 0.0f);
            OpenGl.Vertex3f(TableWidth, 0.0f, 0.0f);
        }
        if (BorderBottom)
        {
            OpenGl.Vertex3f(0.0f, -TableHeight, 0.0f);
            OpenGl.Vertex3f(TableWidth, -TableHeight, 0.0f);
        }
        if (BorderLeft)
        {
            OpenGl.Vertex3f(0.0f, 0.0f, 0.0f);
            OpenGl.Vertex3f(0.0f, -TableHeight, 0.0f);
        }
        if (BorderRight)
        {
            OpenGl.Vertex3f(TableWidth, 0.0f, 0.0f);
            OpenGl.Vertex3f(TableWidth, -TableHeight, 0.0f);
        }
        OpenGl.End();

        OpenGl.Begin(PrimitiveMode.Lines);
        for (uint rowIndex = 1; rowIndex < (uint)Rows.Length; rowIndex++)
        {
            if (RowInfo[(int)rowIndex].Line)
            {
                OpenGl.Vertex3f(0.0f, Rows[(int)rowIndex], 0.0f);
                OpenGl.Vertex3f(TableWidth, Rows[(int)rowIndex], 0.0f);
            }
        }
        if (ColumnLines)
        {
            float top = HeaderRows > 0 ? Rows[(int)HeaderRows] : 0.0f;
            for (uint columnIndex = 1; columnIndex < (uint)Columns.Length; columnIndex++)
            {
                OpenGl.Vertex3f(Columns[(int)columnIndex], top, 0.0f);
                OpenGl.Vertex3f(Columns[(int)columnIndex], -TableHeight, 0.0f);
            }
        }
        OpenGl.End();

        if (!SelectionBar && Highlighted)
        {
            uint first = HighlightRow;
            uint last = first;
            int group = RowInfo[(int)first].Group;
            if (group != 0)
            {
                while (first > 0 && RowInfo[(int)(first - 1)].Group == group)
                    first--;
                while (last + 1 < (uint)Rows.Length && RowInfo[(int)(last + 1)].Group == group)
                    last++;
            }

            Rgba color = InterfaceColors.Blink(InterfaceColors.Yellow);
            Span<byte> colorBytes = stackalloc byte[] { color.R, color.G, color.B, color.A };
            OpenGl.Color4ubv(colorBytes);
            OpenGl.Begin(PrimitiveMode.LineLoop);
            RowsVertices(this, first, last);
            OpenGl.End();
        }
    }

    public override void OnMouseLeave(in Vector mouse) => Mouse.SetCursor("Arrow", false);

    public override bool OnMouseButton(WindowEvent mouseEvent)
    {
        if (mouseEvent.Key == KeyMap.KeyButton0)
        {
            if (mouseEvent.Type == WindowEventType.DoubleClicked)
            {
                if (Highlighted)
                {
                    uint row = HighlightRow;
                    if (Select(row) && Parent != null)
                        Parent.HandleCommand(WindowCommand.ItemDoubleClicked, this, (int)row);
                }
                return true;
            }
            if (mouseEvent.Type == WindowEventType.Pressed)
            {
                if (Highlighted)
                {
                    if (Select(HighlightRow))
                        return true;
                }
                else if (OverEdge)
                {
                    WindowManager.SetCapture(this);
                    Dragging = true;
                    return true;
                }
                Parent?.HandleCommand(WindowCommand.ItemClicked, this, (int)((MouseRow << 16) | MouseColumn));
                return true;
            }
            if (WindowManager.Capture == this && Dragging)
            {
                Dragging = false;
                WindowManager.ReleaseCapture(this);
                return true;
            }
        }
        return base.OnMouseButton(mouseEvent);
    }

    public override bool HitTest(in Vector mouse)
    {
        Vector mouseAtTable = mouse;
        mouseAtTable *= Transform.Translation.Z / mouseAtTable.Z;
        Vector local = Inverse.RotateTranslate(mouseAtTable);
        return local.X >= 0.0f && local.X < TableWidth && local.Y <= 0.0f && -TableHeight < local.Y;
    }

    internal const float GrabDistance = 0.004f;

    internal static readonly byte[] s_defaultLineColor = new byte[] { 0, 255, 0, 255 };

    internal static readonly byte[] s_defaultSelectColor = new byte[] { 160, 0, 0, 160 };

    internal static readonly byte[] s_defaultHighlightColor = new byte[] { 128, 128, 128, 128 };

    internal static int GetBinarySize(RegistryKeyStack key, string? name)
    {
        RegistryKey? top = key.Top();
        if (top?.GetValue(name) is not { } value || top.GetValueKind(name) != RegistryValueKind.Binary)
            return -1;
        return ((byte[])value).Length;
    }

    internal static int GetBinary(RegistryKeyStack key, string? name, Span<byte> buffer, uint size)
    {
        RegistryKey? top = key.Top();
        if (top?.GetValue(name) is not { } value || top.GetValueKind(name) != RegistryValueKind.Binary)
            return -1;
        byte[] bytes = (byte[])value;
        if ((uint)bytes.Length > size)
            return -1;
        new ReadOnlySpan<byte>(bytes).CopyTo(buffer);
        return bytes.Length;
    }

    internal static void RowsVertices(UIFastTable table, uint first, uint last)
    {
        OpenGl.Vertex3f(table.Columns[0], table.Rows[(int)first], 0.0f);
        OpenGl.Vertex3f(table.TableWidth, table.Rows[(int)first], 0.0f);
        float bottom = last + 1 < (uint)table.Rows.Length ? table.Rows[(int)(last + 1)] : -table.TableHeight;
        OpenGl.Vertex3f(table.TableWidth, bottom, 0.0f);
        OpenGl.Vertex3f(table.Columns[0], bottom, 0.0f);
    }
}
