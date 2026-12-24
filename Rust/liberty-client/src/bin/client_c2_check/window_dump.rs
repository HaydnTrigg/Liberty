use crate::f;
use crate::v;
use glam::{Affine3, Mat3, Vec3};
use liberty_client::common::Rgba;
use liberty_client::interface::BaseRichTextWindow;
use liberty_client::interface::ButtonControl;
use liberty_client::interface::ButtonControlBase;
use liberty_client::interface::CargoBarControl;
use liberty_client::interface::EditControl;
use liberty_client::interface::FrameSides;
use liberty_client::interface::RichTextEditWindow;
use liberty_client::interface::RichTextEditWindowBase;
use liberty_client::interface::RichTextWindow;
use liberty_client::interface::RichTextWireButtonControl;
use liberty_client::interface::ScrollControl;
use liberty_client::interface::ScrollRectangle;
use liberty_client::interface::TextControl;
use liberty_client::interface::TextControlBase;
use liberty_client::interface::ToggleButtonControl;
use liberty_client::interface::UIFastTable;
use liberty_client::interface::UIFastTableBase;
use liberty_client::interface::UIScroll;
use liberty_client::interface::UITextEdit;
use liberty_client::interface::UITextMessageButton;
use liberty_client::interface::UIWindowObject;
use liberty_client::interface::Window3D;
use liberty_client::interface::WindowCast;
use liberty_client::interface::WireButtonControl;
use liberty_client::interface::WireButtonControlBase;
use liberty_client::interface::WireStaticControl;
use liberty_client::interface::WireStaticControlBase;
use liberty_client::screens::ChatTextInputDisplay;
use liberty_engine::mathematics::affine_to_floats;
use std::fmt::Write;
use std::rc::Rc;

pub fn b(value: bool) -> char {
    if value { '1' } else { '0' }
}

fn m(value: Mat3) -> String {
    let mut floats = [0.0; 12];
    affine_to_floats(
        &Affine3::from_mat3_translation(value, Vec3::ZERO),
        &mut floats,
    );
    floats
        .iter()
        .map(|&value| f(value))
        .collect::<Vec<_>>()
        .join(" ")
}

pub fn t(value: Affine3) -> String {
    format!("{} {}", m(value.matrix3), v(value.translation))
}

fn c(value: Rgba) -> String {
    format!("{:08x}", Rgba::to_argb(value))
}

fn s(value: FrameSides) -> String {
    format!(
        "{}{}{}{}",
        b(value.top),
        b(value.right),
        b(value.bottom),
        b(value.left)
    )
}

fn r(value: &ScrollRectangle) -> String {
    format!(
        "{} {} {} {} {}",
        f(value.left.get()),
        f(value.top.get()),
        f(value.right.get()),
        f(value.bottom.get()),
        b(value.hot.get())
    )
}

pub fn tree(window: &Rc<dyn Window3D>, depth: usize, out: &mut String) {
    line(window, depth, out);
    for child in window.window3_d_base().children() {
        tree(&child, depth + 1, out);
    }
}

pub fn line(window: &Rc<dyn Window3D>, depth: usize, out: &mut String) {
    let base = window.window3_d_base();
    let _ = write!(
        out,
        "{}{} {} {}{}{}{} {} {} {} {}",
        "  ".repeat(depth),
        base.r#type.borrow().as_deref().unwrap_or("-"),
        base.name.borrow().as_deref().unwrap_or("-"),
        b(base.active.get()),
        b(base.visible.get()),
        b(base.is_closed.get()),
        b(base.pickable.get()),
        base.z_order.get(),
        base.pick_order.get(),
        base.layer.get(),
        t(base.transform.get())
    );
    if let Some(control) = window.as_control() {
        let control = control.window_control_base();
        let size = control.size.get();
        let _ = write!(
            out,
            " control {} {} {} {} {}{} {}",
            v(control.offset.get()),
            f(size.x),
            f(size.y),
            f(size.z),
            b(control.has_capture.get()),
            b(control.hardpoint_found.get()),
            t(control.hardpoint_transform.get())
        );
    }
    if let Some(toggle) = ToggleButtonControl::cast_window(window) {
        button(toggle.button_control_base(), out);
        let _ = write!(out, " toggle {}", b(toggle.state.get()));
    } else if let Some(control) = ButtonControlBase::cast_window(window) {
        button(control.button_control_base(), out);
    }
    if let Some(control) = WireStaticControlBase::cast_window(window) {
        wire(control.wire_static_control_base(), out);
    } else if let Some(control) = wire_button(window) {
        wire(control.wire_static_control_base(), out);
        let button = control.wire_button_control_base();
        let _ = write!(
            out,
            " wirebutton {}{}{}",
            b(button.pressed.get()),
            b(button.double_click.get()),
            b(button.enabled.get())
        );
    }
    if let Some(edit) = EditControl::cast_window(window) {
        text(edit.text_control_base(), out);
        let _ = write!(
            out,
            " edit {} {} {}{}",
            f(edit.cursor_time.get()),
            edit.max_length.get(),
            b(edit.cursor_shown.get()),
            b(edit.editing.get())
        );
    } else if let Some(control) = TextControlBase::cast_window(window) {
        text(control.text_control_base(), out);
    }
    if let Some(scroll) = ScrollControl::cast_window(window) {
        let _ = write!(
            out,
            " scroll {} {} {} {} {}{}{}{}{}{}{}{}{} {}",
            scroll.min_range.get(),
            scroll.max_range.get(),
            scroll.page_size.get(),
            scroll.scroll_position.get(),
            b(scroll.thumb_visible.get()),
            b(scroll.dragging.get()),
            b(scroll.paging.get()),
            b(scroll.next_button_pressed.get()),
            b(scroll.previous_button_pressed.get()),
            b(scroll.thumb_hover.get()),
            b(scroll.next_button_hover.get()),
            b(scroll.previous_button_hover.get()),
            b(scroll.page_back.get()),
            v(scroll.thumb_transform.get().translation)
        );
    }
    if let Some(cargo) = CargoBarControl::cast_window(window) {
        let _ = write!(
            out,
            " cargo {} {} {}{}",
            f(cargo.capacity.get()),
            f(cargo.used.get()),
            b(cargo.mouse_over.get()),
            b(cargo.has_tip.get())
        );
    }
    if let Some(scroll) = <dyn UIScroll>::cast_window(window) {
        let scroll = scroll.ui_scroll_base();
        let _ = write!(
            out,
            " uiscroll {} {} {} {} {} {} {} {} {} {} {} {}{}{}{} {}",
            f(scroll.width.get()),
            f(scroll.height.get()),
            f(scroll.arrow.get()),
            f(scroll.minimum.get()),
            f(scroll.maximum.get()),
            f(scroll.scroll_position.get()),
            f(scroll.page.get()),
            f(scroll.saved_page.get()),
            f(scroll.step.get()),
            f(scroll.repeat_delay.get()),
            f(scroll.drag_offset.get()),
            b(scroll.enabled.get()),
            b(scroll.discrete.get()),
            b(scroll.horizontal.get()),
            b(scroll.dragging.get()),
            scroll.repeat.get() as i32
        );
        for part in [
            &scroll.up_arrow,
            &scroll.down,
            &scroll.before,
            &scroll.after,
            &scroll.thumb,
        ] {
            let _ = write!(out, " {}", r(part));
        }
        let _ = write!(
            out,
            " {} {}",
            t(scroll.inverse.get()),
            v(scroll.origin.get())
        );
    }
    if let Some(table) = UIFastTableBase::cast_window(window) {
        rich(&(table.clone() as Rc<dyn BaseRichTextWindow>), false, out);
        table_state(table.ui_fast_table_base(), out);
    } else if let Some(rich_text) = <dyn RichTextWindow>::cast_window(window) {
        rich(&(rich_text as Rc<dyn BaseRichTextWindow>), false, out);
    }
    if let Some(edit) = UITextEdit::cast_window(window) {
        rich_edit(&(edit as Rc<dyn RichTextEditWindow>), out);
    } else if let Some(edit) = ChatTextInputDisplay::cast_window(window) {
        rich_edit(&(edit as Rc<dyn RichTextEditWindow>), out);
    } else if let Some(edit) = RichTextEditWindowBase::cast_window(window) {
        rich_edit(&(edit as Rc<dyn RichTextEditWindow>), out);
    }
    if let Some(button) = UITextMessageButton::cast_window(window) {
        let _ = write!(
            out,
            " msgbutton {} {} {} {}",
            b(button.enabled.get()),
            f(button.box_width.get()),
            f(button.box_height.get()),
            button.message.get()
        );
    }
    if let Some(object) = UIWindowObject::cast_window(window) {
        let _ = write!(
            out,
            " object {} {} {}",
            f(object.box_width.get()),
            f(object.box_height.get()),
            f(object.distance.get())
        );
        if let Some(instance) = object.base.object.instance() {
            let _ = write!(out, " {}", t(instance.transform()));
        }
    }
    out.push('\n');
}

fn wire_button(window: &Rc<dyn Window3D>) -> Option<Rc<dyn WireButtonControl>> {
    if let Some(control) = RichTextWireButtonControl::cast_window(window) {
        return Some(control);
    }
    WireButtonControlBase::cast_window(window).map(|control| control as Rc<dyn WireButtonControl>)
}

fn button(button: &ButtonControlBase, out: &mut String) {
    let _ = write!(
        out,
        " button {}{}{}{}{}{}{}{} {} {} {} {:08x}",
        b(button.hover.get()),
        b(button.flash.get()),
        b(button.inside.get()),
        b(button.pressed.get()),
        b(button.selected.get()),
        b(button.double_click.get()),
        b(button.rotate.get()),
        b(button.use_custom_color.get()),
        f(button.angle.get()),
        c(button.custom_color.get()),
        button.sound_id.get().0,
        button.wire_color.get()
    );
}

fn wire(wire: &WireStaticControlBase, out: &mut String) {
    let _ = write!(
        out,
        " wire {}{}{}{}{}{} {} {} {}",
        b(wire.mouse_over.get()),
        b(wire.highlight.get()),
        b(wire.down.get()),
        b(wire.selected.get()),
        b(wire.has_color.get()),
        b(wire.show_disabled.get()),
        c(wire.color.get()),
        s(wire.sides.get()),
        t(wire.center.get())
    );
}

fn text(text: &TextControlBase, out: &mut String) {
    let _ = write!(
        out,
        " text [{}] {} {} {}{}{}{}{}{}{} {} {} {} {} {}",
        text.get_text().unwrap_or_else(|| "null".to_string()),
        f(text.width.get()),
        f(text.height.get()),
        b(text.highlight.get()),
        b(text.clickable.get()),
        b(text.custom_color.get()),
        b(text.typing.get()),
        b(text.typing_sound.get()),
        b(text.blink_state.get()),
        b(text.captured.get()),
        text.typed_chars.get(),
        f(text.type_time.get()),
        f(text.blink_time.get()),
        c(text.custom_rgba.get()),
        TextControlBase::typing_count()
    );
}

pub fn rich(window: &Rc<dyn BaseRichTextWindow>, metrics: bool, out: &mut String) {
    let base = window.base_rich_text_window_base();
    let rectangle = base.screen_rectangle.get();
    let _ = write!(
        out,
        " rich {} {} {} {} {} {} {} {} {} {} {} {} {}{}{}{}{}{}{} {} {}",
        f(base.width.get()),
        f(base.height.get()),
        f(base.left.get()),
        f(base.top.get()),
        f(base.right.get()),
        f(base.bottom.get()),
        rectangle.left,
        rectangle.top,
        rectangle.right,
        rectangle.bottom,
        base.pixel_width.get(),
        base.pixel_height.get(),
        b(base.dirty_layout.get()),
        b(base.dirty_image.get()),
        b(base.auto_scroll_bar.get()),
        b(base.has_tip.get()),
        b(base.no_hit.get()),
        b(base.frozen.get()),
        b(base.follow_end.get()),
        base.vertical_align.get() as i32,
        v(base.text_offset.get())
    );
    if metrics {
        let _ = write!(
            out,
            " {} {} {} {}",
            base.text_height.get(),
            base.scroll_x.get(),
            base.scroll_y.get(),
            base.lines.render_display_list_base().nodes.borrow().len()
        );
    }
}

fn rich_edit(edit: &Rc<dyn RichTextEditWindow>, out: &mut String) {
    let mut content = String::new();
    let length = edit.get_text(&mut content, 256);
    let base = edit.rich_text_edit_window_base();
    let _ = write!(
        out,
        " richedit [{content}] {length} {} {}{}{} {} {}",
        base.cursor.get(),
        b(base.cursor_on.get()),
        b(base.pass_cancel.get()),
        b(base.password.get()),
        f(base.blink_time.get()),
        base.max_length.get()
    );
}

pub fn table_state(table: &UIFastTableBase, out: &mut String) {
    let _ = write!(
        out,
        " table {} {} {} {} {} {} {} {}{}{}{} {} {} {} {}",
        f(table.table_width.get()),
        f(table.table_height.get()),
        table.selected_row.get(),
        table.mouse_column.get(),
        table.mouse_row.get(),
        table.highlight_row.get(),
        table.drag_index.get(),
        b(table.selected.get()),
        b(table.highlighted.get()),
        b(table.over_edge.get()),
        b(table.dragging.get()),
        f(table.drag_offset.get()),
        table.header_rows.get(),
        table.margin_x.get(),
        table.margin_y.get()
    );
    for value in table
        .columns
        .borrow()
        .iter()
        .chain(table.rows.borrow().iter())
    {
        let _ = write!(out, " {}", f(*value));
    }
}
