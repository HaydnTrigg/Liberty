use crate::Random;
use crate::Setup;
use crate::f;
use crate::fixed_context::FixedContext;
use crate::window_dump;
use crate::window_dump::b;
use liberty_client::common::FrameTiming;
use liberty_client::common::Mouse;
use liberty_client::interface::BaseRichTextWindow;
use liberty_client::interface::ButtonIcons;
use liberty_client::interface::KeyMapStateBase;
use liberty_client::interface::RichText;
use liberty_client::interface::RichTextAlignment;
use liberty_client::interface::RichTextEditWindow;
use liberty_client::interface::RichTextEditWindowBase;
use liberty_client::interface::RichTextWindow;
use liberty_client::interface::RichTextWindowBase;
use liberty_client::interface::UIFastTable;
use liberty_client::interface::UIFastTableBase;
use liberty_client::interface::UIPage;
use liberty_client::interface::UIPageMasterWindowBase;
use liberty_client::interface::UIPagePageLoader;
use liberty_client::interface::UIPageTableParametersBase;
use liberty_client::interface::UITableState;
use liberty_client::interface::Window3D;
use liberty_client::interface::WindowEvent;
use liberty_client::interface::WindowEventType;
use liberty_client::interface::WindowManager;
use liberty_engine::mathematics::Vector;
use liberty_files::file_systems::FileSystem;
use liberty_game::common::CensusWriter;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::StringId;
use liberty_game::common::TextRenderContext;
use liberty_platform::VirtualKey;
use liberty_platform::interop::Point;
use std::fmt::Write;
use std::rc::Rc;

const PAGES: [&str; 5] = [
    "Interface\\intro\\PAGE_ServerSelect.page",
    "Interface\\intro\\PAGE_AccountSelect.page",
    "Interface\\intro\\PAGE_CharacterSelect.page",
    "Interface\\intro\\PAGE_CharSelectSingle.page",
    "Interface\\intro\\PAGE_CharacterCreate.page",
];

pub fn dump(setup: &Setup, out: &mut String) {
    let census = CensusWriter::create(&setup.path("page_census.txt")).expect("the census opens");
    UIPage::write_census(&census);
    census.close();

    for name in ["next", "prev", "nothing"] {
        let _ = writeln!(
            out,
            "icon {name} {}",
            b(ButtonIcons::find(Some(name)).is_some())
        );
    }
    for icon in ButtonIcons::with_icons(|icons| icons.borrow().clone()) {
        let _ = writeln!(
            out,
            "icon {} {} {} {} {} {}",
            icon.name,
            f(icon.texture_u),
            f(icon.texture_v),
            f(icon.size),
            f(icon.scale),
            b(icon.shape.is_some())
        );
    }

    for page in PAGES {
        let loader = UIPagePageLoader::new();
        let _ = writeln!(out, "page {page} {}", b(loader.load(Some(page))));
        let window = UIPageMasterWindowBase::new_rc(Some(loader.page.clone()));
        let _ = writeln!(out, "setup {}", b(window.setup(None, None)));
        window_dump::tree(&window.window3_d_rc(), 0, out);
        window.on_close();
        window.delete();
        WindowManager::remove_closed();
    }
    WindowManager::begin_draw();
    table(out);
    edit(out);
    infocards(setup);
}

const CARDS: std::ops::Range<u32> = 65536..66536;

fn lines(window: &Rc<dyn BaseRichTextWindow>, context: &Rc<FixedContext>, out: &mut String) {
    context.log.borrow_mut().clear();
    let render: Rc<dyn TextRenderContext> = context.clone();
    render.reset_to_default();
    render.set_position_x(0);
    render.set_position_y(0);
    window
        .base_rich_text_window_base()
        .lines
        .execute(&render, true);
    let _ = writeln!(out, "lines{}", context.log.borrow());
}

fn table(out: &mut String) {
    let parameters = UIPageTableParametersBase::new_rc();
    parameters.base.width.set(0.4);
    parameters.base.height.set(0.3);
    parameters.rows.set(12);
    parameters.columns.set(5);
    let table = UIFastTableBase::new_rc();
    table.setup(
        None,
        Some(&(parameters as Rc<dyn liberty_client::interface::IWindowSetup>)),
    );
    table.window3_d_base().set_name(Some("table".to_string()));
    table.move_to(Vector::new(-0.2, 0.15, -1.0));
    table.set_header_rows(1);
    table.set_margins(3, 2);
    table.set_border(true, true, false, true);
    let context = FixedContext::new();
    *table.base_rich_text_window_base().test_context.borrow_mut() = Some(context.clone());
    let mut ids = CARDS.start;
    for row in 0..12 {
        for column in 0..5 {
            let mut list = None;
            if (row + column) % 2 == 0 && table.get_cell(row, column, &mut list) {
                RichText::read_infocard(StringId(ids), &list.expect("the cell has a list"));
                table.update_cell(row, column);
                table.set_cell_span(row, column, (row + column) % 6 == 0);
            }
            ids += 7;
        }
    }
    table.update_screen_rectangle();
    table.layout();
    lines(
        &(table.clone() as Rc<dyn BaseRichTextWindow>),
        &context,
        out,
    );
    let window: Rc<dyn Window3D> = table.clone();
    window_dump::line(&window, 0, out);

    let mut random = Random::new(5);
    for step in 0..1500 {
        let action = random.next(12);
        let mut result = false;
        match action {
            0..=3 => {
                let x = random.next(1001) as f32 / 1000.0 * 0.5 - 0.25;
                let y = random.next(1001) as f32 / 1000.0 * 0.4 - 0.2;
                let mut screen = Vector::default();
                WindowManager::camera().point_to_screen(
                    &mut screen.x,
                    &mut screen.y,
                    &mut screen.z,
                    Vector::new(x, y, -1.0),
                );
                Mouse::set_position(Point {
                    x: screen.x as i32,
                    y: screen.y as i32,
                });
                WindowManager::update_mouse_position();
                result = table.hit_test(WindowManager::mouse_position());
            }
            4..=6 => {
                let event = WindowEvent::new();
                event
                    .key
                    .set(liberty_client::interface::KeyMap::KEY_BUTTON0);
                event.r#type.set(
                    [
                        WindowEventType::Pressed,
                        WindowEventType::Released,
                        WindowEventType::DoubleClicked,
                    ][random.next(3) as usize],
                );
                result = table.on_mouse_button(&event);
            }
            7 | 8 => {
                FrameTiming::set_clamped_delta(1.0 / 60.0);
                table.update();
            }
            9 => {
                let column = random.next(7);
                table.set_column_position(column, random.next(1001) as f32 / 1000.0 * 0.4);
            }
            10 => {
                let row = random.next(13);
                if let Some(info) = table.get_row(row) {
                    info.selectable.set(random.next(4) != 0);
                    info.group.set(random.next(4) as i32);
                }
                result = table.select(row);
            }
            _ => {
                if random.next(2) == 0 {
                    table.clear_selection();
                } else {
                    let state = UITableState::new();
                    table.get_state(&state);
                    if let Some(first) = state.columns.borrow_mut().first_mut() {
                        *first += 0.01;
                    }
                    table.set_state(&state);
                }
            }
        }
        let _ = write!(out, "table {step} {action} {}", b(result));
        window_dump::table_state(table.ui_fast_table_base(), out);
        out.push('\n');
    }
    table.on_close();
    table.delete();
    WindowManager::remove_closed();
}

fn edit(out: &mut String) {
    let edit = RichTextEditWindowBase::new_rc();
    edit.setup(None, None);
    let context = FixedContext::new();
    *edit.base_rich_text_window_base().test_context.borrow_mut() = Some(context.clone());
    edit.set_size(0.2, 0.05);
    edit.set_position(Vector::new(0.0, 0.0, -1.0));
    let window: Rc<dyn Window3D> = edit.clone();
    let mut random = Random::new(9);
    let keys = [0x25, 0x27, 0x24, 0x23, 0x08, 0x2E, 0x0D, 0x1B, 0x25, 0x27];
    for step in 0..1500 {
        let action = random.next(16);
        let mut result = false;
        let state = KeyMapStateBase::new_rc();
        state.down.set(random.next(4) != 0);
        state.from_keyboard.set(true);
        match action {
            0..=6 => {
                state.character.set(
                    [0x41, 0x7A, 0x20, 0x35, 0xE9, 0x4E2D, 0x08, 0x0D, 0x2F]
                        [random.next(9) as usize],
                );
                result = edit
                    .handle_character(&(state as Rc<dyn liberty_client::interface::KeyMapState>));
            }
            7..=11 => {
                state.key.set(VirtualKey(keys[random.next(10) as usize]));
                result =
                    edit.handle_key(&(state as Rc<dyn liberty_client::interface::KeyMapState>));
            }
            12 => edit.set_max_length([0, 5, 30][random.next(3) as usize]),
            13 => edit.set_password(random.next(3) == 0),
            14 => match random.next(4) {
                0 => edit.set_text("Pre set text"),
                1 => edit.clear_text(),
                2 => edit.focus(),
                _ => edit.unfocus(random.next(2) == 0),
            },
            _ => {
                FrameTiming::set_clamped_delta(0.3);
                edit.update();
            }
        }
        let _ = write!(
            out,
            "edit {step} {action} {} {}",
            b(result),
            edit.get_length()
        );
        window_dump::line(&window, 0, out);
        if step % 10 == 0 {
            edit.update_screen_rectangle();
            edit.layout();
            lines(&(edit.clone() as Rc<dyn BaseRichTextWindow>), &context, out);
        }
    }
    edit.delete();
    WindowManager::remove_closed();
}

fn infocards(setup: &Setup) {
    for (name, fixed) in [("infocards.txt", true), ("infocards_gdi.txt", false)] {
        let mut out = String::new();
        for (index, ids) in CARDS
            .step_by(3)
            .chain([393220, 393251, 131834, 131835])
            .enumerate()
        {
            let list: Rc<dyn RenderDisplayList> = RenderDisplayListBase::new_rc();
            if !RichText::read_infocard(StringId(ids), &list) {
                continue;
            }
            let window = RichTextWindowBase::new_rc();
            window.setup(None, None);
            let context = FixedContext::new();
            if fixed {
                *window
                    .base_rich_text_window_base()
                    .test_context
                    .borrow_mut() = Some(context.clone());
            }
            window.set_size([0.25, 0.1, 0.4][index % 3], [0.2, 0.05][index % 2]);
            window.set_position(Vector::new(-0.1, 0.1, -1.0));
            window.set_auto_scroll_bar(index % 4 != 0);
            window.set_vertical_align(
                [
                    RichTextAlignment::Top,
                    RichTextAlignment::Center,
                    RichTextAlignment::Bottom,
                ][index % 3],
            );
            window.append(&list);
            window.update_screen_rectangle();
            window.layout();
            let _ = write!(out, "card {ids}");
            window_dump::rich(
                &(window.clone() as Rc<dyn BaseRichTextWindow>),
                true,
                &mut out,
            );
            window.set_scroll(5, 40);
            window_dump::rich(
                &(window.clone() as Rc<dyn BaseRichTextWindow>),
                true,
                &mut out,
            );
            window.scroll_to_end();
            window_dump::rich(
                &(window.clone() as Rc<dyn BaseRichTextWindow>),
                true,
                &mut out,
            );
            out.push('\n');
            if fixed {
                window_dump::tree(&window.window3_d_rc(), 1, &mut out);
                lines(
                    &(window.clone() as Rc<dyn BaseRichTextWindow>),
                    &context,
                    &mut out,
                );
            }
            window.on_close();
            window.delete();
            WindowManager::remove_closed();
        }
        FileSystem::write_all_bytes(&setup.path(name), out.as_bytes())
            .expect("cannot write the dump");
    }
}
