use crate::common::Mouse;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use crate::common::Rgba;
use crate::common::registry_store::RegistryValue;
use crate::interface::BaseRichTextWindow;
use crate::interface::BaseRichTextWindowBase;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::KeyMap;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RegistryKeyStack;
use crate::interface::TableToolTipMode;
use crate::interface::UIPage;
use crate::interface::UIPageSizeParameters;
use crate::interface::UIPageSizeParametersBase;
use crate::interface::UIPageTableParameters;
use crate::interface::UIPageTableParametersBase;
use crate::interface::UITableState;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowEventType;
use crate::interface::WindowManager;
use crate::interface::base_rich_text_window_delete;
use crate::interface::base_rich_text_window_draw;
use crate::interface::base_rich_text_window_move_to;
use crate::interface::base_rich_text_window_setup;
use crate::interface::base_rich_text_window_update;
use crate::interface::same_window;
use crate::interface::window_cast;
use crate::interface::window_control_on_mouse_button;
use crate::interface::window3_d_place;
use crate::screens::ToolTip;
use crate::screens::ToolTipInfo;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ClipNode;
use liberty_game::common::RdlEntry;
use liberty_game::common::RdlNode;
use liberty_game::common::RdlReferenceNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::RichTextArea;
use liberty_game::common::RichTextLayout;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use liberty_platform::Log;
use liberty_platform::interop::Rect;
use liberty_rendering::PipelineExtensions;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static UI_FAST_TABLE_DEFAULT_LINE_COLOR: RefCell<Vec<u8>> = RefCell::new(vec![0, 255, 0, 255]);
    static UI_FAST_TABLE_DEFAULT_SELECT_COLOR: RefCell<Vec<u8>> = RefCell::new(vec![160, 0, 0, 160]);
    static UI_FAST_TABLE_DEFAULT_HIGHLIGHT_COLOR: RefCell<Vec<u8>> = RefCell::new(vec![128, 128, 128, 128]);
}

pub struct UIFastTableBase {
    pub this: Weak<Self>,
    pub base: BaseRichTextWindowBase,
    pub table_width: Cell<f32>,
    pub table_height: Cell<f32>,
    pub cells: RefCell<Vec<Rc<UIFastTableCell>>>,
    pub rows: RefCell<Vec<f32>>,
    pub columns: RefCell<Vec<f32>>,
    pub row_info: RefCell<Vec<Rc<UIFastTableRow>>>,
    pub selected: Cell<bool>,
    pub selected_row: Cell<u32>,
    pub mouse_column: Cell<u32>,
    pub mouse_row: Cell<u32>,
    pub highlighted: Cell<bool>,
    pub highlight_row: Cell<u32>,
    pub line_color: RefCell<Vec<u8>>,
    pub select_color: Vec<u8>,
    pub highlight_color: Vec<u8>,
    pub resize_columns: Cell<bool>,
    pub inverse: Cell<Transform>,
    pub over_edge: Cell<bool>,
    pub dragging: Cell<bool>,
    pub drag_index: Cell<u32>,
    pub drag_offset: Cell<f32>,
    pub single_line: Cell<bool>,
    pub column_lines: Cell<bool>,
    pub border_top: Cell<bool>,
    pub border_bottom: Cell<bool>,
    pub border_left: Cell<bool>,
    pub border_right: Cell<bool>,
    pub selection_bar: Cell<bool>,
    pub header_rows: Cell<u32>,
    pub tip_mode: Cell<TableToolTipMode>,
    pub tips: RefCell<Vec<Rc<ToolTipInfo>>>,
    pub margin_x: Cell<i32>,
    pub margin_y: Cell<i32>,
}

impl UIFastTableBase {
    pub const GRAB_DISTANCE: f32 = 0.004;
    pub fn with_default_line_color<R>(f: impl FnOnce(&RefCell<Vec<u8>>) -> R) -> R {
        UI_FAST_TABLE_DEFAULT_LINE_COLOR.with(f)
    }
    pub fn with_default_select_color<R>(f: impl FnOnce(&RefCell<Vec<u8>>) -> R) -> R {
        UI_FAST_TABLE_DEFAULT_SELECT_COLOR.with(f)
    }
    pub fn with_default_highlight_color<R>(f: impl FnOnce(&RefCell<Vec<u8>>) -> R) -> R {
        UI_FAST_TABLE_DEFAULT_HIGHLIGHT_COLOR.with(f)
    }
    pub fn new() -> Self {
        let base = BaseRichTextWindowBase::new();
        Self {
            this: Weak::new(),
            base,
            table_width: Cell::new(0.0),
            table_height: Cell::new(0.0),
            cells: RefCell::new(Vec::new()),
            rows: RefCell::new(Vec::new()),
            columns: RefCell::new(Vec::new()),
            row_info: RefCell::new(Vec::new()),
            selected: Cell::new(false),
            selected_row: Cell::new(0),
            mouse_column: Cell::new(u32::MAX),
            mouse_row: Cell::new(u32::MAX),
            highlighted: Cell::new(false),
            highlight_row: Cell::new(0),
            line_color: RefCell::new(Self::with_default_line_color(|color| {
                color.borrow().clone()
            })),
            select_color: Self::with_default_select_color(|color| color.borrow().clone()),
            highlight_color: Self::with_default_highlight_color(|color| color.borrow().clone()),
            resize_columns: Cell::new(true),
            inverse: Cell::new(Transform::identity()),
            over_edge: Cell::new(false),
            dragging: Cell::new(false),
            drag_index: Cell::new(0),
            drag_offset: Cell::new(0.0),
            single_line: Cell::new(false),
            column_lines: Cell::new(true),
            border_top: Cell::new(true),
            border_bottom: Cell::new(true),
            border_left: Cell::new(true),
            border_right: Cell::new(true),
            selection_bar: Cell::new(true),
            header_rows: Cell::new(0),
            tip_mode: Cell::new(TableToolTipMode::Table),
            tips: RefCell::new(Vec::new()),
            margin_x: Cell::new(2),
            margin_y: Cell::new(2),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        let table = Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        });
        table.base.initialize_tip(table.clone());
        table
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_binary_size(key: &Rc<RegistryKeyStack>, name: Option<&str>) -> i32 {
        let Some(RegistryValue::Binary(value)) = key.value(name) else {
            return -1;
        };
        value.len() as i32
    }
    pub fn get_binary(
        key: &Rc<RegistryKeyStack>,
        name: Option<&str>,
        buffer: &mut [u8],
        size: u32,
    ) -> i32 {
        let Some(RegistryValue::Binary(bytes)) = key.value(name) else {
            return -1;
        };
        if bytes.len() as u32 > size {
            return -1;
        }
        buffer[..bytes.len()].copy_from_slice(&bytes);
        bytes.len() as i32
    }
    pub fn rows_vertices(table: &Rc<dyn UIFastTable>, first: u32, last: u32) {
        let base = table.ui_fast_table_base();
        let rows = base.rows.borrow().clone();
        let column = base.columns.borrow()[0];
        OpenGl::vertex3f(column, rows[first as usize], 0.0);
        OpenGl::vertex3f(base.table_width.get(), rows[first as usize], 0.0);
        let bottom = if last.wrapping_add(1) < rows.len() as u32 {
            rows[(last + 1) as usize]
        } else {
            -base.table_height.get()
        };
        OpenGl::vertex3f(base.table_width.get(), bottom, 0.0);
        OpenGl::vertex3f(column, bottom, 0.0);
    }
}

impl Default for UIFastTableBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait UIFastTable: BaseRichTextWindow {
    fn ui_fast_table_base(&self) -> &UIFastTableBase;
    fn ui_fast_table_rc(&self) -> Rc<dyn UIFastTable>;
    fn get_row_count(&self) -> u32 {
        self.ui_fast_table_base().rows.borrow().len() as u32
    }
    fn get_column_count(&self) -> u32 {
        self.ui_fast_table_base().columns.borrow().len() as u32
    }
    fn get_cell_count(&self) -> u32 {
        self.ui_fast_table_base().cells.borrow().len() as u32
    }
    fn has_cell(&self, row: u32, column: u32) -> bool {
        row < self.get_row_count() && column < self.get_column_count()
    }
    fn cell_index(&self, row: u32, column: u32) -> u32 {
        self.get_column_count()
            .wrapping_mul(row)
            .wrapping_add(column)
    }
    fn find_cell(&self, row: u32, column: u32) -> Option<Rc<UIFastTableCell>> {
        if self.has_cell(row, column) {
            let index = self.cell_index(row, column);
            if index < self.get_cell_count() {
                return Some(self.ui_fast_table_base().cells.borrow()[index as usize].clone());
            }
        }
        None
    }
    fn find_tip(&self, index: u32) -> Option<Rc<ToolTipInfo>> {
        self.ui_fast_table_base()
            .tips
            .borrow()
            .get(index as usize)
            .cloned()
    }
    fn set_border(&self, left: bool, right: bool, top: bool, bottom: bool) {
        let base = self.ui_fast_table_base();
        base.border_top.set(top);
        base.border_bottom.set(bottom);
        base.border_left.set(left);
        base.border_right.set(right);
    }
    fn set_header_rows(&self, row: u32) {
        if row < self.get_row_count() {
            self.ui_fast_table_base().header_rows.set(row);
        }
    }
    fn clear_cell(&self, row: u32, column: u32) {
        let Some(cell) = self.find_cell(row, column) else {
            return;
        };
        cell.text
            .render_display_list_base()
            .nodes
            .borrow_mut()
            .clear();
        self.invalidate(true, true);
    }
    fn get_cell(
        &self,
        row: u32,
        column: u32,
        list: &mut Option<Rc<dyn RenderDisplayList>>,
    ) -> bool {
        let Some(cell) = self.find_cell(row, column) else {
            return false;
        };
        *list = Some(cell.text.clone());
        true
    }
    fn update_cell(&self, row: u32, column: u32) {
        if self.has_cell(row, column) {
            self.invalidate(true, true);
        }
    }
    fn set_cell_span(&self, row: u32, column: u32, span: bool) {
        if let Some(cell) = self.find_cell(row, column) {
            cell.span.set(span);
        }
    }
    fn set_column_position(&self, column: u32, left: f32) {
        let base = self.ui_fast_table_base();
        let count = self.get_column_count();
        if column == 0 || column >= count {
            return;
        }

        let mut left = left;
        let distance = 2.0 * UIFastTableBase::GRAB_DISTANCE;
        let (low, high, current) = {
            let columns = base.columns.borrow();
            let low = distance + columns[(column - 1) as usize];
            let high = (if column + 1 == count {
                base.table_width.get()
            } else {
                columns[(column + 1) as usize]
            }) - distance;
            (low, high, columns[column as usize])
        };
        if left < low {
            left = low;
        } else if left > high {
            left = high;
        }
        if left != current {
            base.columns.borrow_mut()[column as usize] = left;
            self.update_cell(0, column - 1);
        }
    }
    fn require_row(&self, row: u32) -> Rc<UIFastTableRow> {
        self.get_row(row)
            .unwrap_or_else(|| panic!("The table has no such row."))
    }
    fn get_row(&self, row: u32) -> Option<Rc<UIFastTableRow>> {
        if row < self.get_row_count() {
            return Some(self.ui_fast_table_base().row_info.borrow()[row as usize].clone());
        }
        None
    }
    fn get_state(&self, state: &Rc<UITableState>) {
        let base = self.ui_fast_table_base();
        *state.columns.borrow_mut() = base.columns.borrow().clone();
        *state.rows.borrow_mut() = base.rows.borrow().clone();
    }
    fn set_state(&self, state: &Rc<UITableState>) {
        let base = self.ui_fast_table_base();
        {
            let state_columns = state.columns.borrow();
            let state_rows = state.rows.borrow();
            let columns = base.columns.borrow();
            let rows = base.rows.borrow();
            if state_columns.len() != columns.len()
                || state_rows.len() != rows.len()
                || (!columns.is_empty() && state_columns[0] != columns[0])
                || (!rows.is_empty() && state_rows[0] != rows[0])
            {
                Log::notice("Table state does not match table.");
                return;
            }
        }

        base.columns
            .borrow_mut()
            .copy_from_slice(&state.columns.borrow());
        base.rows.borrow_mut().copy_from_slice(&state.rows.borrow());
        if !base.rows.borrow().is_empty() && !base.columns.borrow().is_empty() {
            self.invalidate(true, true);
        }
    }
    fn clear_selection(&self) {
        self.ui_fast_table_base().selected.set(false);
    }
    fn select(&self, row: u32) -> bool {
        let base = self.ui_fast_table_base();
        if row >= self.get_row_count() {
            return false;
        }
        let info = base.row_info.borrow()[row as usize].clone();
        if !info.selectable.get() || !info.highlight.get() {
            return false;
        }

        let mut old = 0;
        let changed = !(self.get_selection(&mut old) && old == row);
        base.selected_row.set(row);
        base.selected.set(true);
        if let Some(parent) = self.window3_d_base().parent()
            && changed
        {
            parent.handle_command(
                WindowCommand::TableSelected,
                Some(&self.window_control_rc()),
                row as i32,
            );
        }
        true
    }
    fn get_selection(&self, row: &mut u32) -> bool {
        let base = self.ui_fast_table_base();
        if !base.selected.get() {
            return false;
        }
        *row = base.selected_row.get();
        true
    }
    fn set_line_color(&self, color: Rgba) {
        *self.ui_fast_table_base().line_color.borrow_mut() =
            vec![color.r, color.g, color.b, color.a];
    }
    fn set_margins(&self, margin_x: i32, margin_y: i32) {
        self.ui_fast_table_base().margin_x.set(margin_x);
        self.ui_fast_table_base().margin_y.set(margin_y);
    }
    fn set_tip_mode(&self, mode: TableToolTipMode) {
        let base = self.ui_fast_table_base();
        if mode == base.tip_mode.get() {
            return;
        }

        base.tip_mode.set(mode);
        let old_tips = base.tips.borrow().clone();
        for old_tip in old_tips {
            old_tip.delete();
        }
        base.tips.borrow_mut().clear();
        let tip_count = match base.tip_mode.get() {
            TableToolTipMode::Row => self.get_row_count() as i32,
            TableToolTipMode::Cell => self.get_cell_count() as i32,
            TableToolTipMode::Table => 0,
        };
        for _ in 0..tip_count {
            base.tips.borrow_mut().push(ToolTipInfo::new());
        }

        let this = self.window3_d_rc() as Rc<dyn Any>;
        let tips = base.tips.borrow().clone();
        for (id, tip) in (1..).zip(tips) {
            tip.clear();
            tip.id.set(WindowControlBase::tool_tip_object_id(&this, id));
            tip.text_id.set(StringId::None);
        }
    }
    fn get_row_tip(&self, row: u32) -> Option<Rc<ToolTipInfo>> {
        let base = self.ui_fast_table_base();
        if base.tip_mode.get() == TableToolTipMode::Row {
            return base.tips.borrow().get(row as usize).cloned();
        }
        None
    }
    fn get_cell_tip(&self, row: u32, column: u32) -> Option<Rc<ToolTipInfo>> {
        if self.ui_fast_table_base().tip_mode.get() == TableToolTipMode::Cell {
            return self.find_tip(self.cell_index(row, column));
        }
        None
    }
}

pub fn ui_fast_table_delete<This: UIFastTable + ?Sized>(this: &This) {
    let base = this.ui_fast_table_base();
    let tips = base.tips.borrow().clone();
    for tip in tips {
        tip.delete();
    }
    let rows = base.row_info.borrow().clone();
    for row in rows {
        row.delete();
    }
    let cells = base.cells.borrow().clone();
    for cell in cells {
        cell.delete();
    }
    base_rich_text_window_delete(this);
}

pub fn ui_fast_table_get_tool_tip<This: UIFastTable + ?Sized>(
    this: &This,
) -> Option<Rc<ToolTipInfo>> {
    if this.ui_fast_table_base().tip_mode.get() == TableToolTipMode::Table {
        return Some(this.base_rich_text_window_base().tip.clone());
    }
    None
}

pub fn ui_fast_table_layout_lines<This: UIFastTable + ?Sized>(this: &This) {
    let base = this.ui_fast_table_base();
    let window = this.base_rich_text_window_base();
    let columns = base.columns.borrow().clone();
    let rows = base.rows.borrow().clone();
    let column_edges = columns.len() + 1;
    let row_edges = rows.len() + 1;
    let mut column_pixels = vec![0i32; column_edges];
    let mut row_pixels = vec![0i32; row_edges];

    let pipeline = RenderHost::pipeline();
    let (mut viewport_x, mut viewport_y, mut viewport_width, mut viewport_height) = (0, 0, 0, 0);
    pipeline.borrow().get_viewport(
        &mut viewport_x,
        &mut viewport_y,
        &mut viewport_width,
        &mut viewport_height,
    );

    let transform = this.window3_d_base().transform.get();
    for column_index in 0..column_edges - 1 {
        let column_point = transform * Vector::new(columns[column_index], 0.0, 0.0);
        let column_clip = pipeline.borrow().project(column_point);
        if column_clip.w == 0.0 {
            column_pixels[column_index] = if column_index > 0 {
                column_pixels[column_index - 1]
            } else {
                0
            };
        } else {
            let device_x = column_clip.x * (1.0 / column_clip.w);
            let pixel = (1.0 - device_x) * viewport_width as f32 * 0.5 + viewport_x as f32;
            column_pixels[column_index] = FloatConversion::float_to_int(if column_index > 0 {
                pixel - column_pixels[0] as f32
            } else {
                pixel
            });
        }
    }
    column_pixels[column_edges - 1] = window.pixel_width.get();
    column_pixels[0] = 0;

    for row_index in 0..row_edges - 1 {
        let row_point = transform * Vector::new(0.0, rows[row_index], 0.0);
        let row_clip = pipeline.borrow().project(row_point);
        if row_clip.w == 0.0 {
            row_pixels[row_index] = if row_index > 0 {
                row_pixels[row_index - 1]
            } else {
                0
            };
        } else {
            let device_y = row_clip.y * (1.0 / row_clip.w);
            let pixel = (device_y + 1.0) * viewport_height as f32 * 0.5 + viewport_y as f32;
            row_pixels[row_index] = FloatConversion::float_to_int(if row_index > 0 {
                pixel - row_pixels[0] as f32
            } else {
                pixel
            });
        }
    }
    row_pixels[row_edges - 1] = window.pixel_height.get();
    row_pixels[0] = 0;

    let context = window.context();
    let cells = base.cells.borrow().clone();
    let mut index = 0;
    for row in 0..row_edges - 1 {
        for column in 0..column_edges - 1 {
            let cell = cells[index].clone();
            index += 1;
            cell.layout
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .clear();

            let cell_rectangle = Rect {
                top: row_pixels[row] + base.margin_y.get(),
                bottom: row_pixels[row + 1] - base.margin_y.get(),
                left: column_pixels[column] + base.margin_x.get(),
                right: column_pixels[if cell.span.get() {
                    column_edges - 1
                } else {
                    column + 1
                }] - base.margin_x.get(),
            };
            let clip = ClipNode::new_clip(cell_rectangle) as Rc<dyn RdlNode>;
            cell.layout
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&clip));
            RichTextLayout::layout(
                &context,
                &cell.text,
                &cell.layout,
                RichTextArea {
                    x: cell_rectangle.left,
                    y: cell_rectangle.top,
                    width: cell_rectangle.right - cell_rectangle.left,
                },
                base.single_line.get(),
                true,
            );

            let reference = RdlReferenceNode::new(cell.layout.clone()) as Rc<dyn RdlNode>;
            window
                .lines
                .render_display_list_base()
                .nodes
                .borrow_mut()
                .push(RdlEntry::new(&reference));
        }
    }
}

pub fn ui_fast_table_setup<This: UIFastTable + ?Sized>(
    this: &This,
    parent: Option<&Rc<dyn Window3D>>,
    setup: Option<&Rc<dyn IWindowSetup>>,
) -> bool {
    let result = base_rich_text_window_setup(this, parent, None);
    let base = this.ui_fast_table_base();

    if let Some(create) = setup.map(|setup| UIPage::table_parameters(setup.clone() as Rc<dyn Any>))
    {
        let sizes = create.ui_page_size_parameters_base();
        let table = create.ui_page_table_parameters_base();
        base.table_width.set(sizes.width.get());
        base.table_height.set(sizes.height.get());
        *base.rows.borrow_mut() = vec![0.0; table.rows.get() as usize];
        *base.columns.borrow_mut() = vec![0.0; table.columns.get() as usize];
        for _ in 0..table.rows.get().wrapping_mul(table.columns.get()) {
            base.cells.borrow_mut().push(UIFastTableCell::new());
        }
        for _ in 0..table.rows.get() {
            base.row_info.borrow_mut().push(UIFastTableRow::new());
        }
    }

    if this.get_column_count() > 0 && this.get_row_count() > 0 {
        let row_height = base.table_height.get() / this.get_row_count() as f32;
        let column_width = base.table_width.get() / this.get_column_count() as f32;
        for row_index in 0..this.get_row_count() {
            base.rows.borrow_mut()[row_index as usize] = -(row_index as f32 * row_height);
        }
        for column_index in 0..this.get_column_count() {
            base.columns.borrow_mut()[column_index as usize] = column_index as f32 * column_width;
        }
    }

    this.set_size(base.table_width.get(), base.table_height.get());
    result
}

pub fn ui_fast_table_place<This: UIFastTable + ?Sized>(this: &This, placement: Transform) {
    window3_d_place(this, placement);

    this.ui_fast_table_base()
        .inverse
        .set(this.window3_d_base().transform.get().general_inverse());
    this.update_cell(0, 0);
}

pub fn ui_fast_table_move_to<This: UIFastTable + ?Sized>(this: &This, position: Vector) {
    base_rich_text_window_move_to(this, position);

    this.ui_fast_table_base()
        .inverse
        .set(this.window3_d_base().transform.get().general_inverse());
    this.update_cell(0, 0);
}

pub fn ui_fast_table_update<This: UIFastTable + ?Sized>(this: &This) {
    base_rich_text_window_update(this);

    let base = this.ui_fast_table_base();
    let transform = this.window3_d_base().transform.get();
    let capture = WindowManager::capture();
    if same_window(capture.as_ref(), Some(&this.window3_d_rc())) && base.dragging.get() {
        let mut mouse = WindowManager::mouse_position();
        mouse *= transform.translation.z / mouse.z;
        let local = base.inverse.get().rotate_translate(mouse);
        this.set_column_position(base.drag_index.get(), local.x + base.drag_offset.get());
        Mouse::set_cursor(Some("Stretch"), false);
        return;
    }
    if capture.is_some() {
        return;
    }

    let mut mouse_at_table = WindowManager::mouse_position();
    mouse_at_table *= transform.translation.z / mouse_at_table.z;
    let local_mouse = base.inverse.get().rotate_translate(mouse_at_table);

    base.mouse_row.set(u32::MAX);
    base.mouse_column.set(u32::MAX);
    base.highlighted.set(false);
    base.over_edge.set(false);
    base.dragging.set(false);

    let table_width = base.table_width.get();
    let table_height = base.table_height.get();
    if local_mouse.x < 0.0
        || local_mouse.x >= table_width
        || local_mouse.y > 0.0
        || local_mouse.y <= -table_height
    {
        return;
    }

    let columns = base.columns.borrow().clone();
    let rows = base.rows.borrow().clone();
    let mut left = if columns.is_empty() { 0.0 } else { columns[0] };
    let mut right = 0.0;
    for column_index in 0..columns.len() as u32 {
        right = if column_index + 1 < columns.len() as u32 {
            columns[(column_index + 1) as usize]
        } else {
            table_width
        };
        if local_mouse.x >= left && local_mouse.x < right {
            base.mouse_column.set(column_index);
            break;
        }
        left = right;
    }

    let mut top = if rows.is_empty() { 0.0 } else { rows[0] };
    for row_index in 0..rows.len() as u32 {
        let bottom = if row_index + 1 < rows.len() as u32 {
            rows[(row_index + 1) as usize]
        } else {
            -table_height
        };
        if local_mouse.y <= top && local_mouse.y > bottom {
            base.mouse_row.set(row_index);
            break;
        }
        top = bottom;
    }

    if this.base_rich_text_window_base().has_tip.get() {
        let tip = match base.tip_mode.get() {
            TableToolTipMode::Row => this.find_tip(base.mouse_row.get()),
            TableToolTipMode::Cell => {
                this.find_tip(this.cell_index(base.mouse_row.get(), base.mouse_column.get()))
            }
            TableToolTipMode::Table => this.get_tool_tip(),
        };
        if let Some(tip) = tip
            && tip.text_id.get() != StringId::None
        {
            ToolTip::request_tip(&tip);
        }
    }

    let mouse_row = base.mouse_row.get();
    let mouse_column = base.mouse_column.get();
    if base.resize_columns.get() && mouse_row >= base.header_rows.get() {
        if mouse_column > 0 && local_mouse.x - left < UIFastTableBase::GRAB_DISTANCE {
            Mouse::set_cursor(Some("Stretch"), false);
            base.drag_offset.set(left - local_mouse.x);
            base.over_edge.set(true);
            base.drag_index.set(mouse_column);
            return;
        }
        if columns.len() >= 2 && mouse_column < (columns.len() - 2) as u32 {
            let distance = right - local_mouse.x;
            if distance < UIFastTableBase::GRAB_DISTANCE {
                Mouse::set_cursor(Some("Stretch"), false);
                base.over_edge.set(true);
                base.drag_index.set(mouse_column + 1);
                base.drag_offset.set(distance);
                return;
            }
        }
    }

    if mouse_row < rows.len() as u32 && base.row_info.borrow()[mouse_row as usize].highlight.get() {
        base.highlight_row.set(mouse_row);
        base.highlighted.set(true);
    }
    Mouse::set_cursor(Some("Arrow"), false);
}

pub fn ui_fast_table_draw<This: UIFastTable + ?Sized>(this: &This) {
    let base = this.ui_fast_table_base();
    OpenGl::begin_flat_draw(this.window3_d_base().transform.get());

    if base.selection_bar.get() {
        if base.selected.get() {
            OpenGl::color4ubv(&base.select_color);
            OpenGl::begin(PrimitiveMode::Quads);
            UIFastTableBase::rows_vertices(
                &this.ui_fast_table_rc(),
                base.selected_row.get(),
                base.selected_row.get(),
            );
            OpenGl::end();
        }
        if base.highlighted.get() {
            OpenGl::color4ubv(&base.highlight_color);
            OpenGl::begin(PrimitiveMode::Quads);
            UIFastTableBase::rows_vertices(
                &this.ui_fast_table_rc(),
                base.highlight_row.get(),
                base.highlight_row.get(),
            );
            OpenGl::end();
        }
    }

    base_rich_text_window_draw(this);

    OpenGl::begin_flat_draw(this.window3_d_base().transform.get());

    let table_width = base.table_width.get();
    let table_height = base.table_height.get();
    OpenGl::color4ubv(&base.line_color.borrow());
    OpenGl::begin(PrimitiveMode::Lines);
    if base.border_top.get() {
        OpenGl::vertex3f(0.0, 0.0, 0.0);
        OpenGl::vertex3f(table_width, 0.0, 0.0);
    }
    if base.border_bottom.get() {
        OpenGl::vertex3f(0.0, -table_height, 0.0);
        OpenGl::vertex3f(table_width, -table_height, 0.0);
    }
    if base.border_left.get() {
        OpenGl::vertex3f(0.0, 0.0, 0.0);
        OpenGl::vertex3f(0.0, -table_height, 0.0);
    }
    if base.border_right.get() {
        OpenGl::vertex3f(table_width, 0.0, 0.0);
        OpenGl::vertex3f(table_width, -table_height, 0.0);
    }
    OpenGl::end();

    let rows = base.rows.borrow().clone();
    let columns = base.columns.borrow().clone();
    let row_info = base.row_info.borrow().clone();
    OpenGl::begin(PrimitiveMode::Lines);
    for row_index in 1..rows.len() {
        if row_info[row_index].line.get() {
            OpenGl::vertex3f(0.0, rows[row_index], 0.0);
            OpenGl::vertex3f(table_width, rows[row_index], 0.0);
        }
    }
    if base.column_lines.get() {
        let top = if base.header_rows.get() > 0 {
            rows[base.header_rows.get() as usize]
        } else {
            0.0
        };
        for column in columns.iter().skip(1) {
            OpenGl::vertex3f(*column, top, 0.0);
            OpenGl::vertex3f(*column, -table_height, 0.0);
        }
    }
    OpenGl::end();

    if !base.selection_bar.get() && base.highlighted.get() {
        let mut first = base.highlight_row.get();
        let mut last = first;
        let group = row_info[first as usize].group.get();
        if group != 0 {
            while first > 0 && row_info[(first - 1) as usize].group.get() == group {
                first -= 1;
            }
            while last + 1 < rows.len() as u32 && row_info[(last + 1) as usize].group.get() == group
            {
                last += 1;
            }
        }

        let color = InterfaceColors::blink_color(InterfaceColors::yellow());
        let color_bytes = [color.r, color.g, color.b, color.a];
        OpenGl::color4ubv(&color_bytes);
        OpenGl::begin(PrimitiveMode::LineLoop);
        UIFastTableBase::rows_vertices(&this.ui_fast_table_rc(), first, last);
        OpenGl::end();
    }
}

pub fn ui_fast_table_on_mouse_leave<This: UIFastTable + ?Sized>(_this: &This, _mouse: Vector) {
    Mouse::set_cursor(Some("Arrow"), false);
}

pub fn ui_fast_table_on_mouse_button<This: UIFastTable + ?Sized>(
    this: &This,
    mouse_event: &Rc<WindowEvent>,
) -> bool {
    let base = this.ui_fast_table_base();
    if mouse_event.key.get() == KeyMap::KEY_BUTTON0 {
        if mouse_event.r#type.get() == WindowEventType::DoubleClicked {
            if base.highlighted.get() {
                let row = base.highlight_row.get();
                if this.select(row)
                    && let Some(parent) = this.window3_d_base().parent()
                {
                    parent.handle_command(
                        WindowCommand::ItemDoubleClicked,
                        Some(&this.window_control_rc()),
                        row as i32,
                    );
                }
            }
            return true;
        }
        if mouse_event.r#type.get() == WindowEventType::Pressed {
            if base.highlighted.get() {
                if this.select(base.highlight_row.get()) {
                    return true;
                }
            } else if base.over_edge.get() {
                WindowManager::set_capture_window3_d(this.window3_d_rc());
                base.dragging.set(true);
                return true;
            }
            if let Some(parent) = this.window3_d_base().parent() {
                parent.handle_command(
                    WindowCommand::ItemClicked,
                    Some(&this.window_control_rc()),
                    ((base.mouse_row.get() << 16) | base.mouse_column.get()) as i32,
                );
            }
            return true;
        }
        let window = this.window3_d_rc();
        if same_window(WindowManager::capture().as_ref(), Some(&window)) && base.dragging.get() {
            base.dragging.set(false);
            WindowManager::release_capture(Some(&window));
            return true;
        }
    }
    window_control_on_mouse_button(this, mouse_event)
}

pub fn ui_fast_table_hit_test<This: UIFastTable + ?Sized>(this: &This, mouse: Vector) -> bool {
    let base = this.ui_fast_table_base();
    let mut mouse_at_table = mouse;
    mouse_at_table *= this.window3_d_base().transform.get().translation.z / mouse_at_table.z;
    let local = base.inverse.get().rotate_translate(mouse_at_table);
    local.x >= 0.0
        && local.x < base.table_width.get()
        && local.y <= 0.0
        && -base.table_height.get() < local.y
}

impl LinkTree<dyn Window3D> for UIFastTableBase {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for UIFastTableBase {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        ui_fast_table_delete(self)
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        ui_fast_table_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        ui_fast_table_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn place(&self, placement: Transform) {
        ui_fast_table_place(self, placement)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        ui_fast_table_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        ui_fast_table_update(self)
    }
    fn update_disabled(&self) {
        crate::interface::base_rich_text_window_update_disabled(self)
    }
    fn on_mouse_leave(&self, mouse: Vector) {
        ui_fast_table_on_mouse_leave(self, mouse)
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        ui_fast_table_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::base_rich_text_window_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        ui_fast_table_draw(self)
    }
}

impl WindowControl for UIFastTableBase {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn set_model_offset(&self, offset: Vector) {
        crate::interface::base_rich_text_window_set_model_offset(self, offset)
    }
}

impl BaseRichTextWindow for UIFastTableBase {
    fn base_rich_text_window_base(&self) -> &BaseRichTextWindowBase {
        &self.base
    }
    fn base_rich_text_window_rc(&self) -> Rc<dyn BaseRichTextWindow> {
        self.rc()
    }
    fn layout_lines(&self) {
        ui_fast_table_layout_lines(self)
    }
    fn get_tool_tip(&self) -> Option<Rc<ToolTipInfo>> {
        ui_fast_table_get_tool_tip(self)
    }
}

impl UIFastTable for UIFastTableBase {
    fn ui_fast_table_base(&self) -> &UIFastTableBase {
        self
    }
    fn ui_fast_table_rc(&self) -> Rc<dyn UIFastTable> {
        self.rc()
    }
}

impl IDataViewOwner for UIFastTableBase {}

#[derive(Default)]
pub struct UIFastTableCountedRowDataBase {
    pub count: Cell<u32>,
}

impl UIFastTableCountedRowDataBase {
    pub fn new() -> Self {
        Self {
            count: Cell::new(1),
        }
    }
}

pub trait UIFastTableCountedRowData: Any {
    fn ui_fast_table_counted_row_data_base(&self) -> &UIFastTableCountedRowDataBase;
    fn ui_fast_table_counted_row_data_rc(&self) -> Rc<dyn UIFastTableCountedRowData>;
    fn delete(&self) {
        ui_fast_table_counted_row_data_delete(self)
    }
    fn add_reference(&self) {
        let count = &self.ui_fast_table_counted_row_data_base().count;
        count.set(count.get().wrapping_add(1));
    }
    fn release(&self) {
        let count = &self.ui_fast_table_counted_row_data_base().count;
        if count.get() > 0 {
            count.set(count.get() - 1);
        }
        if count.get() == 0 {
            count.set(1);
            self.delete();
        }
    }
}

pub fn ui_fast_table_counted_row_data_delete<This: UIFastTableCountedRowData + ?Sized>(
    _this: &This,
) {
}

#[derive(Default)]
pub struct UIFastTableRowDataReference {
    pub this: Weak<Self>,
    pub target: RefCell<Option<Rc<dyn UIFastTableCountedRowData>>>,
}

impl UIFastTableRowDataReference {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            target: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.clear();
    }
    pub fn clear(&self) {
        let target = self.target.borrow().clone();
        if let Some(target) = target {
            target.release();
            *self.target.borrow_mut() = None;
        }
    }
    pub fn copy_from(&self, data: Option<Rc<dyn UIFastTableCountedRowData>>) {
        let same = match (self.target.borrow().as_ref(), data.as_ref()) {
            (Some(a), Some(b)) => std::ptr::addr_eq(Rc::as_ptr(a), Rc::as_ptr(b)),
            (None, None) => true,
            _ => false,
        };
        if !same {
            self.clear();
            *self.target.borrow_mut() = data.clone();
            if let Some(target) = data {
                target.add_reference();
            }
        }
    }
}

pub struct UIFastTableRow {
    pub this: Weak<Self>,
    pub highlight: Cell<bool>,
    pub selectable: Cell<bool>,
    pub line: Cell<bool>,
    pub group: Cell<i32>,
    pub data: Rc<UIFastTableRowDataReference>,
}

impl UIFastTableRow {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            highlight: Cell::new(true),
            selectable: Cell::new(true),
            line: Cell::new(true),
            group: Cell::new(0),
            data: UIFastTableRowDataReference::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.data.delete();
    }
}

pub struct UIFastTableCell {
    pub this: Weak<Self>,
    pub text: Rc<dyn RenderDisplayList>,
    pub layout: Rc<dyn RenderDisplayList>,
    pub span: Cell<bool>,
}

impl UIFastTableCell {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text: RenderDisplayListBase::new_rc(),
            layout: RenderDisplayListBase::new_rc(),
            span: Cell::new(false),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.layout.delete();
        self.text.delete();
    }
}

#[derive(Default)]
pub struct UIFastTableCreate {
    pub this: Weak<Self>,
    pub base: UIPageTableParametersBase,
}

impl UIFastTableCreate {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: UIPageTableParametersBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl UIPageSizeParameters for UIFastTableCreate {
    fn ui_page_size_parameters_base(&self) -> &UIPageSizeParametersBase {
        &self.base.base
    }
    fn ui_page_size_parameters_rc(&self) -> Rc<dyn UIPageSizeParameters> {
        self.rc()
    }
}

impl UIPageTableParameters for UIFastTableCreate {
    fn ui_page_table_parameters_base(&self) -> &UIPageTableParametersBase {
        &self.base
    }
    fn ui_page_table_parameters_rc(&self) -> Rc<dyn UIPageTableParameters> {
        self.rc()
    }
}

impl IWindowSetup for UIFastTableCreate {}

window_cast!(UIFastTable: UIFastTableBase, crate::interface::UIScrollTable);
