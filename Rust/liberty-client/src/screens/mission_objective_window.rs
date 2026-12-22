use crate::bases::NavBar;
use crate::common::FrameTiming;
use crate::common::TextAlignment;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::InterfaceSound;
use crate::interface::InterfaceSoundId;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::window_control_delete;
use crate::interface::window_control_draw;
use crate::interface::window3_d_setup;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetStoryStar;
use crate::screens::to_upper_invariant;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::StringId;
use liberty_game::content::mission_scripts::SaveAction;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static MISSION_OBJECTIVE_WINDOW_INSTANCE: RefCell<Option<Rc<MissionObjectiveWindow>>> = RefCell::new(Default::default());
}

pub struct MissionObjectiveWindow {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    phase_time: Cell<f32>,
    holding: Cell<bool>,
    fading_in: Cell<bool>,
    hold_time: f32,
    objective_kept: Cell<bool>,
    pub text_line: RefCell<Option<Rc<dyn TextControl>>>,
}

impl MissionObjectiveWindow {
    pub fn with_instance<R>(
        f: impl FnOnce(&RefCell<Option<Rc<MissionObjectiveWindow>>>) -> R,
    ) -> R {
        MISSION_OBJECTIVE_WINDOW_INSTANCE.with(f)
    }
    pub fn new() -> Rc<Self> {
        let window = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            phase_time: Cell::new(0.0),
            holding: Cell::new(false),
            fading_in: Cell::new(true),
            hold_time: 2.5,
            objective_kept: Cell::new(false),
            text_line: RefCell::new(None),
        });
        Self::with_instance(|instance| instance.replace(Some(window.clone())));
        window
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn text_line(&self) -> Rc<dyn TextControl> {
        self.text_line
            .borrow()
            .clone()
            .expect("The mission objective window has no text.")
    }
    fn set_text_line(&self, value: Rc<dyn TextControl>) {
        *self.text_line.borrow_mut() = Some(value);
    }
    fn close(&self) {
        if !self.objective_kept.get() && NeuroNetStoryStar::objective_shown_queued() {
            NeuroNetStoryStar::change_objectives(|objectives| objectives.remove(0));
        }
        WindowManager::destroy(Some(&self.window3_d_rc()));
    }
    fn is_hidden(&self) -> bool {
        (NeuroNet::is_unavailable() || FrameTiming::is_game_suspended())
            && WindowManager::find(Some("NeuroNetMissionMessage")).is_none()
    }
    pub fn show_objective(&self) {
        let objectives = NeuroNetStoryStar::objectives();
        NeuroNetStoryStar::set_objective_shown_queued(!objectives.is_empty());
        if !NeuroNetStoryStar::objective_shown_queued() {
            return;
        }

        let next = &objectives[0];
        if next.string_id.get() != SaveAction::IDS_GAME_SAVED {
            NeuroNetStoryStar::last_objective().copy_from(next);
            NeuroNetStoryStar::set_last_objective_kept(true);
        }

        let mut buffer = vec![0u16; NeuroNet::BUFFER_SIZE as usize];
        NeuroNetStoryStar::format_text(next, &mut buffer, 0, NeuroNet::BUFFER_SIZE, false);
        let upper = to_upper_invariant(&NeuroNetStoryStar::text_of(&buffer, 0));
        self.text_line()
            .replace_text(Some(&upper.replace('\n', "")));
    }
}

impl LinkTree<dyn Window3D> for MissionObjectiveWindow {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for MissionObjectiveWindow {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        Self::with_instance(|instance| instance.replace(None));
        if NeuroNetStoryStar::objectives().is_empty()
            && WindowManager::find(Some("MissionLogMoveToNNWindow")).is_none()
        {
            WindowManager::create_window(
                Some("MissionLogMoveToNNWindow".to_string()),
                Some("MissionLogMoveToNNWindow".to_string()),
                None,
                None,
            );
        }
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        self.set_text_line(self.create_text(
            Some("MissionObjectiveText"),
            TextSpec {
                font: Some("MissionObjective"),
                position: Vector::new(-0.516, 0.256, 0.0),
                hardpoint: None,
                width: 1.023,
                height: 0.03,
                ids: StringId::None,
                justification: TextAlignment::Center,
                tool_tip: StringId::None,
            },
            true,
        ));
        self.text_line().block().set_wrap(true);

        let objectives = NeuroNetStoryStar::objectives();
        if objectives.is_empty() || objectives[0].string_id.get() != NeuroNetStoryStar::IDS_LEVEL_UP
        {
            InterfaceSound::play_or_restart(InterfaceSoundId::NewStoryStar);
        }

        if NeuroNetStoryStar::quiet_time() > 0.5
            && WindowManager::find(Some("MissionLogMoveFromNNWindow")).is_none()
        {
            WindowManager::create_window(
                Some("MissionLogMoveFromNNWindow".to_string()),
                Some("MissionLogMoveFromNNWindow".to_string()),
                None,
                None,
            );
        }

        self.set_offset(Vector::new(0.0, 0.0, -1.0));
        window3_d_setup(self, parent, setup)
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if self.is_hidden() {
            if !self.fading_in.get() {
                self.close();
            }
            return;
        }

        if (NeuroNet::is_window_open()
            || NavBar::is_vendor_open()
            || WindowManager::find(Some("NeuroNetMissionMessage")).is_some()
            || WindowManager::find(Some("NN_Trade")).is_some()
            || WindowManager::find(Some("NN_Scanner")).is_some()
            || WindowManager::find(Some("NN_CommodityByBase")).is_some())
            && (self.holding.get() || self.fading_in.get())
            && self.hold_time * 0.5 > self.phase_time.get()
        {
            self.fading_in.set(false);
            self.holding.set(false);
            self.phase_time.set(0.0);
            self.objective_kept.set(true);
        }

        let mut elapsed = FrameTiming::get_delta() as f32;
        if elapsed > 0.05 {
            elapsed = 0.05;
        }
        if self.fading_in.get() {
            elapsed += elapsed;
        }
        self.phase_time.set(self.phase_time.get() + elapsed);
        if self.holding.get() {
            if self.phase_time.get() < self.hold_time {
                return;
            }
            self.holding.set(false);
            self.phase_time.set(self.phase_time.get() - self.hold_time);
        }

        let mut color = InterfaceColors::light_blue();
        if self.fading_in.get() {
            let fade = if self.phase_time.get() > 1.0 {
                self.phase_time.set(self.phase_time.get() - 1.0);
                self.fading_in.set(false);
                self.holding.set(true);
                1.0
            } else {
                self.phase_time.get()
            };
            color.a = FloatConversion::float_to_int(color.a as f32 * fade) as u8;
        } else {
            if self.phase_time.get() > 1.0 {
                self.close();
                return;
            }
            color.a = color.a.wrapping_sub(FloatConversion::float_to_int(
                color.a as f32 * self.phase_time.get(),
            ) as u8);
        }
        self.text_line().set_custom_color(color, true);
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        crate::interface::window_control_handle_command(self, command, sender, value)
    }
    fn draw(&self) {
        if !self.is_hidden() {
            window_control_draw(self);
        }
    }
}

impl WindowControl for MissionObjectiveWindow {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
}

impl IDataViewOwner for MissionObjectiveWindow {}
