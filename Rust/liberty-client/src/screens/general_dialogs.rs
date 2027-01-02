use crate::ClientMain;
use crate::Modal;
use crate::ModalDialog;
use crate::common::DisplayManager;
use crate::common::FrameTiming;
use crate::common::Letterbox;
use crate::interface::IWindowSetup;
use crate::interface::TextControl;
use crate::interface::Window3D;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::BlockingDialog;
use crate::screens::NeuroNetError;
use crate::screens::NeuroNetNetworkOperation;
use crate::screens::NeuroNetPause;
use crate::screens::NeuroNetPrompt;
use crate::screens::PromptAnswer;
use crate::screens::PromptKind;
use crate::screens::PromptSetup;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::find_window_by_type;
use glam::Vec3;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RunPermission;
use liberty_game::common::StringId;
use liberty_game::common::TextStyle;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;

pub struct GeneralDialogs;

impl GeneralDialogs {
    pub const DIALOG_Z_ORDER: u32 = 110;
    pub const DIALOG_LAYER: u32 = 6;
    pub const IDS_NETWORK_OPERATION: StringId = StringId(1846);
    pub const IDS_OK_TIP: StringId = StringId(3400);
    pub const PROMPT_TEXT_WIDTH: f32 = 0.7;
    pub const PROMPT_TEXT_HEIGHT: f32 = 0.15;
    pub const PROMPT_TEXT_X: f32 = -0.35;
    pub const PROMPT_TEXT_Y: f32 = 0.12;
    pub const PROMPT_EDIT_WIDTH: f32 = 0.6;
    pub const PROMPT_EDIT_HEIGHT: f32 = 0.03;
    pub const PROMPT_EDIT_X: f32 = -0.3;
    pub const PROMPT_EDIT_Y: f32 = -0.015;
    pub const ORIGIN: Vec3 = Vec3::new(0.0, 0.0, 0.0);
    pub fn open_network_operation(ids: StringId) {
        if WindowManager::find_by_type(Some("NN_NetworkOperation")).is_some() {
            return;
        }
        if let Some(dialog) = create_window::<NeuroNetNetworkOperation>(
            "NN_NetworkOperation",
            "NN_NetworkOperation",
            None,
            None,
        ) {
            Self::show_dialog_at_origin(&dialog.window_control_rc());
            if let Some(text) = current(&dialog.text) {
                text.replace_text_ids(ids);
            }
            dialog.capture_mouse();
        }
    }
    pub fn close_network_operation() {
        if let Some(dialog) = find_window_by_type::<NeuroNetNetworkOperation>("NN_NetworkOperation")
        {
            dialog.close();
        }
    }
    pub fn is_network_operation_open() -> bool {
        WindowManager::find_by_type(Some("NN_NetworkOperation")).is_some()
    }
    pub fn open_error(ids: StringId, parent: Option<&Rc<dyn Window3D>>) {
        Self::open_error_with(parent, |text| text.replace_text_ids(ids));
    }
    fn open_error_with(
        parent: Option<&Rc<dyn Window3D>>,
        set_text: impl FnOnce(&Rc<dyn TextControl>),
    ) {
        if WindowManager::find_by_type(Some("NN_Error")).is_some() {
            return;
        }
        if let Some(dialog) = Self::create_error(parent) {
            if let Some(text) = current(&dialog.text) {
                set_text(&text);
            }
            dialog.capture_mouse();
        }
    }
    pub fn get_error() -> Option<Rc<dyn Window3D>> {
        WindowManager::find_by_type(Some("NN_Error"))
    }
    fn close_error() {
        if let Some(dialog) = find_window_by_type::<NeuroNetError>("NN_Error") {
            dialog.close();
        }
    }
    fn close_prompt() {
        if let Some(dialog) = find_window_by_type::<NeuroNetPrompt>("NN_Prompt") {
            dialog.close(PromptAnswer::No);
        }
    }
    pub async fn show_error(ids: StringId, online: bool) {
        Self::show_error_with(|| Self::open_error(ids, None), online).await;
    }
    pub async fn show_message(text: &str) {
        Self::show_error_with(
            || Self::open_error_with(None, |control| control.replace_text(Some(text))),
            false,
        )
        .await;
    }
    async fn show_error_with(open: impl FnOnce(), online: bool) {
        let _dialog = ModalDialog::open(open, Self::close_error);
        while WindowManager::find_by_type(Some("NN_Error")).is_some() {
            Modal::sleep(10).await;
            if !ClientMain::pump_messages() {
                break;
            }
            Modal::settle().await;
            if online {
                if ClientMain::has_server() {
                    ClientMain::server().update();
                }
            } else {
                RunPermission::wait_for_client();
            }
            WindowManager::update(FrameTiming::get_delta());
            Modal::settle().await;
            if DisplayManager::begin_scene() {
                WindowManager::draw();
                DisplayManager::end_scene();
                DisplayManager::swap_buffers();
            }
            #[cfg(feature = "testing")]
            {
                crate::test::TestDriver::update().await;
                Modal::settle().await;
            }
            if !online {
                RunPermission::give_server();
            }
        }
    }
    pub async fn ask_text(ids: StringId, text: &mut String) -> bool {
        let answer = Rc::new(Cell::new(PromptAnswer::No));
        let entered_text = Rc::new(RefCell::new(text.clone()));
        if let Some(prompt) = Self::open_prompt(PromptKind::TextEntry) {
            prompt.set_text(ids, TextStyle::Dialog);
            if let Some(edit_box) = current(&prompt.edit_box) {
                edit_box.set_text(text);
            }
            *prompt.entered_text.borrow_mut() = Some(entered_text.clone());
            *prompt.answer.borrow_mut() = Some(answer.clone());
            prompt.capture_mouse();
        }
        let waited = Self::wait_for_prompt().await;
        *text = current(&entered_text);
        waited && answer.get() == PromptAnswer::Yes
    }
    pub async fn ask_yes_no(ids: StringId) -> bool {
        let answer = Rc::new(Cell::new(PromptAnswer::No));
        if let Some(prompt) = Self::open_prompt(PromptKind::YesNo) {
            prompt.set_text(ids, TextStyle::DialogSmall);
            *prompt.answer.borrow_mut() = Some(answer.clone());
            prompt.capture_mouse();
        }
        Self::wait_for_prompt().await && answer.get() == PromptAnswer::Yes
    }
    pub async fn ask_choice(
        text: &Rc<dyn RenderDisplayList>,
        first_choice: &Rc<dyn RenderDisplayList>,
        second_choice: &Rc<dyn RenderDisplayList>,
        choice: &mut i32,
    ) -> bool {
        let answer = Rc::new(Cell::new(PromptAnswer::No));
        if let Some(prompt) = Self::open_prompt(PromptKind::Choice) {
            prompt.set_text_list(text, TextStyle::DialogSmall);
            *prompt.answer.borrow_mut() = Some(answer.clone());
            prompt.set_choice(0, first_choice);
            prompt.set_choice(1, second_choice);
            prompt.capture_mouse();
        }
        if !Self::wait_for_prompt().await {
            return false;
        }
        match answer.get() {
            PromptAnswer::No => return false,
            PromptAnswer::FirstChoice => *choice = 0,
            PromptAnswer::SecondChoice => *choice = 1,
            _ => {}
        }
        true
    }
    pub fn open_blocking() {
        if WindowManager::find_by_type(Some("BlockingDialog")).is_some() {
            return;
        }
        if let Some(dialog) =
            create_window::<BlockingDialog>("BlockingDialog", "BlockingDialog", None, None)
        {
            Self::show_dialog_at_origin(&dialog.window_control_rc());
            dialog.capture_mouse();
        }
    }
    pub fn close_blocking() {
        if let Some(dialog) = find_window_by_type::<BlockingDialog>("BlockingDialog") {
            if Letterbox::is_on() {
                dialog.mouse_shown_before_pause.set(false);
            }
            NeuroNetPause::resume(dialog.mouse_shown_before_pause.get());
            dialog.release_mouse();
            WindowManager::destroy(Some(&dialog.window3d_rc()));
        }
    }
    pub fn create_error(parent: Option<&Rc<dyn Window3D>>) -> Option<Rc<NeuroNetError>> {
        let dialog = create_window::<NeuroNetError>("NN_Error", "NN_Error", parent, None);
        if let Some(dialog) = &dialog {
            Self::show_dialog_at_origin(&dialog.window_control_rc());
        }
        dialog
    }
    pub fn open_prompt(kind: PromptKind) -> Option<Rc<NeuroNetPrompt>> {
        let prompt = find_window_by_type::<NeuroNetPrompt>("NN_Prompt").or_else(|| {
            let setup: Rc<dyn IWindowSetup> = PromptSetup::new(kind);
            create_window::<NeuroNetPrompt>("NN_Prompt", "NN_Prompt", None, Some(&setup))
        });
        if let Some(prompt) = &prompt {
            Self::show_dialog_at_origin(&prompt.window_control_rc());
        }
        prompt
    }
    pub async fn wait_for_prompt() -> bool {
        let _dialog = ModalDialog::open(|| {}, Self::close_prompt);
        while WindowManager::find_by_type(Some("NN_Prompt")).is_some() {
            Modal::sleep(10).await;
            FrameTiming::update();
            if !ClientMain::pump_messages() {
                return false;
            }
            Modal::settle().await;
            RunPermission::wait_for_client();
            let delta_time = FrameTiming::get_delta();
            WindowManager::update(delta_time);
            Modal::settle().await;
            let environment = ClientMain::with_current_environment(current);
            if let Some(environment) = environment {
                environment.update(delta_time as f32).await;
            }
            #[cfg(feature = "testing")]
            {
                crate::test::TestDriver::update().await;
                Modal::settle().await;
            }
            RunPermission::give_server();
        }
        true
    }
    pub fn show_dialog_at(dialog: &Rc<dyn WindowControl>, offset: Vec3) {
        dialog.set_offset(offset);
        dialog.move_to(dialog.window3d_base().transform.get().translation);
    }
    pub fn show_dialog_at_origin(dialog: &Rc<dyn WindowControl>) {
        dialog.show_at(Self::ORIGIN);
    }
}
