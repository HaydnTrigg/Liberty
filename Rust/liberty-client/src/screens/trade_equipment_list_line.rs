use crate::common::ResourceStrings;
use crate::common::Rgba;
use crate::common::TextAlignment;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::CargoBarControl;
use crate::interface::IControlOwner;
use crate::interface::StaticControl;
use crate::interface::StaticSpec;
use crate::interface::TextControl;
use crate::interface::TextSpec;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::WindowControl;
use crate::interface::WindowManager;
use crate::screens::NeuroNetTrade;
use crate::screens::NeuroNetTradeControlName;
use crate::screens::TradeEquipmentList;
use crate::screens::current;
use crate::screens::size_to_model;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::CacheString;
use liberty_game::common::EquipmentItem;
use liberty_game::common::StringId;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TradeEquipmentListLine {
    pub this: Weak<Self>,
    pub owner: Weak<TradeEquipmentList>,
    pub icon_frame: Rc<dyn ButtonControl>,
    pub info_frame: Rc<dyn ButtonControl>,
    pub infocard_button: Option<Rc<dyn ButtonControl>>,
    pub icon_mesh: Rc<StaticControl>,
    pub item_name: Rc<dyn TextControl>,
    pub item_count: Rc<dyn TextControl>,
    pub cargo_bar: Rc<CargoBarControl>,
    pub item: RefCell<Option<Rc<EquipmentItem>>>,
    pub shown: Cell<bool>,
}

impl TradeEquipmentListLine {
    pub fn new(
        owner: Option<&Weak<TradeEquipmentList>>,
        has_infocard_button: bool,
        parent: &Rc<dyn WindowControl>,
        position: Vector,
    ) -> Rc<Self> {
        let zero = Vector::new(0.0, 0.0, 0.0);
        let info_frame_position = Vector::new(position.x + 0.029, position.y, position.z);
        let infocard_button = has_infocard_button.then(|| {
            let button = parent.create_button_control(
                Some(&NeuroNetTradeControlName::new(Some("InfoCard")).text),
                ButtonSpec {
                    model: Some("interface\\multiplayer\\trade\\TRADE_question.3db"),
                    toggled_model: Some("interface\\multiplayer\\trade\\TRADE_question.3db"),
                    sound: None,
                    event_name: None,
                    offset: info_frame_position + Vector::new(0.119, 0.021, 0.0),
                    hardpoint: None,
                    size: zero,
                    no_mesh_render: false,
                    no_color_change: false,
                    tool_tip: StringId::None,
                    toggled_tool_tip: StringId::None,
                },
                UserCommand::None,
            );
            size_to_model(&*button);
            button.window3_d_base().pick_order.set(1000);
            button.hide();
            button
        });
        let info_frame = parent.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("InfoFrame")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_plyr_item_info.3db"),
                sound: None,
                event_name: None,
                offset: info_frame_position,
                hardpoint: None,
                size: zero,
                no_mesh_render: true,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        size_to_model(&*info_frame);
        let icon_frame = parent.create_button_control(
            Some(&NeuroNetTradeControlName::new(Some("IconFrame")).text),
            ButtonSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_item_view.3db"),
                toggled_model: Some("interface\\multiplayer\\trade\\TRADE_item_view.3db"),
                sound: None,
                event_name: None,
                offset: info_frame_position - Vector::new(0.175, 0.0, 0.0),
                hardpoint: None,
                size: zero,
                no_mesh_render: true,
                no_color_change: false,
                tool_tip: StringId::None,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        icon_frame.button_control_base().draw_wire.set(true);
        size_to_model(&*icon_frame);
        let icon_mesh = parent.create_static(
            Some(&NeuroNetTradeControlName::new(Some("IconMesh")).text),
            StaticSpec {
                model: Some("interface\\multiplayer\\trade\\TRADE_item_view.3db"),
                position: info_frame_position - Vector::new(0.175, 0.0, 0.0),
                hardpoint: None,
                size: zero,
                z_enable: false,
                z_clear: false,
                no_mesh_render: false,
                no_wire_render: true,
                no_coloring: false,
                render_to_window: true,
                force_radius: 100,
            },
        );
        size_to_model(&*icon_mesh);
        let item_name = parent.create_text(
            Some(&NeuroNetTradeControlName::new(Some("ItemName")).text),
            TextSpec {
                font: Some("ItemName"),
                position: info_frame_position - Vector::new(0.01, 0.0, 0.0),
                hardpoint: None,
                width: 0.23,
                height: 0.066,
                ids: StringId::None,
                justification: TextAlignment::Near,
                tool_tip: StringId::None,
            },
            false,
        );
        let item_count = parent.create_text(
            Some(&NeuroNetTradeControlName::new(Some("ItemCount")).text),
            TextSpec {
                font: Some("ItemName"),
                position: info_frame_position + Vector::new(0.03, -0.01, 0.0),
                hardpoint: None,
                width: 0.19,
                height: 0.025,
                ids: StringId::None,
                justification: TextAlignment::Far,
                tool_tip: StringId::None,
            },
            false,
        );
        let cargo_bar = WindowManager::require_new_window::<CargoBarControl>(
            Some(&NeuroNetTradeControlName::new(Some("CargoBar")).text),
            "CargoBarControl",
            Some(&parent.window3_d_rc()),
            None,
        );
        cargo_bar
            .base
            .size
            .set(Vector::new(0.0264, 0.0032, 0.0).into());
        cargo_bar
            .base
            .offset
            .set(info_frame_position - Vector::new(0.176, 0.0272, 0.0));
        cargo_bar.capacity.set(100.0);
        cargo_bar.used.set(100.0);
        cargo_bar.color.set(Rgba::new_u8_u8_u8_u8(0, 200, 0, 255));
        cargo_bar.frame.set(false);
        let line = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            owner: owner.cloned().unwrap_or_default(),
            icon_frame,
            info_frame,
            infocard_button,
            icon_mesh,
            item_name,
            item_count,
            cargo_bar,
            item: RefCell::new(None),
            shown: Cell::new(false),
        });
        line.set_user_objects(Some(line.clone()));
        line
    }
    pub fn owner(&self) -> Option<Rc<TradeEquipmentList>> {
        self.owner.upgrade()
    }
    fn set_user_objects(&self, line: Option<Rc<dyn IControlOwner>>) {
        if let Some(infocard_button) = &self.infocard_button {
            *infocard_button
                .window_control_base()
                .user_object
                .borrow_mut() = line.clone();
        }
        *self
            .info_frame
            .window_control_base()
            .user_object
            .borrow_mut() = line.clone();
        *self
            .icon_frame
            .window_control_base()
            .user_object
            .borrow_mut() = line.clone();
        *self.icon_mesh.base.user_object.borrow_mut() = line;
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.set_user_objects(None);
    }
    pub fn clear(&self) {
        self.icon_mesh.set_model(
            "interface\\multiplayer\\trade\\TRADE_item_view.3db".to_string(),
            None,
        );
        self.item_name.replace_text_ids(StringId::None);
        self.item_count.replace_text_ids(StringId::None);
        self.shown.set(false);
        self.hide();
    }
    pub fn show_icon(&self) {
        self.hide();
        self.icon_frame.show();
        self.icon_mesh.show();
        self.cargo_bar.show();
        if current(&self.item).is_some_and(|item| item.archetype_id.get() == ArchetypeId::none()) {
            self.icon_frame.window3_d_base().active.set(false);
            self.icon_mesh.window3_d_base().active.set(false);
        }
        self.highlight(true);
    }
    pub fn hide(&self) {
        self.icon_frame.hide();
        self.icon_mesh.hide();
        self.info_frame.hide();
        self.cargo_bar.hide();
        self.item_name.hide();
        self.item_count.hide();
        if let Some(infocard_button) = &self.infocard_button {
            infocard_button.hide();
        }
    }
    pub fn show(&self) {
        self.icon_frame.show();
        self.icon_frame.window3_d_base().active.set(true);
        self.icon_mesh.show();
        self.icon_mesh.window3_d_base().active.set(true);
        self.info_frame.show();
        self.cargo_bar.show();
        self.item_name.show();
        self.item_count.show();
        if let Some(infocard_button) = &self.infocard_button {
            infocard_button.hide();
        }
    }
    pub fn highlight(&self, enabled: bool) {
        let icon_frame = self.icon_frame.button_control_base();
        let info_frame = self.info_frame.button_control_base();
        icon_frame.press_highlight.set(enabled);
        icon_frame.hover_blink.set(enabled);
        info_frame.press_highlight.set(enabled);
        info_frame.hover_blink.set(enabled);
    }
    pub fn set_z_order(&self, order: u32) {
        self.icon_frame.window3_d_base().z_order.set(order);
        self.icon_mesh.window3_d_base().z_order.set(order);
        self.info_frame.window3_d_base().z_order.set(order);
        self.cargo_bar.window3_d_base().z_order.set(order);
        self.item_count.window3_d_base().z_order.set(order);
        if let Some(infocard_button) = &self.infocard_button {
            infocard_button.window3_d_base().z_order.set(order);
        }
    }
    pub fn set_item(&self, item: Rc<EquipmentItem>) {
        self.show();
        if item.archetype_id.get() == ArchetypeId::none() {
            self.icon_mesh.set_model(
                "equipment\\models\\commodities\\nn_icons\\COMMOD_credits.3db".to_string(),
                None,
            );
            self.item_name
                .replace_text_ids(ResourceStrings::IDS_CREDITS_PREFIX);
            if let Some(infocard_button) = &self.infocard_button {
                infocard_button.hide();
            }
            self.cargo_bar.used.set(0.0);
        } else {
            let mut model = CacheString::new();
            let mut material = CacheString::new();
            let mut ids_name = StringId::None;
            let mut ids_info = StringId::None;
            NeuroNetTrade::get_item_art(
                &item,
                &mut model,
                &mut material,
                &mut ids_name,
                &mut ids_info,
                false,
            );
            self.icon_mesh.set_model(model.value, Some(&material.value));
            self.item_name.replace_text_ids(ids_name);
            self.cargo_bar
                .used
                .set(FloatConversion::double_to_int(item.status.get() as f64 * 100.0) as f32);
        }
        self.item_count
            .replace_text(Some(&item.count.get().to_string()));
        *self.item.borrow_mut() = Some(item.clone());
        let selected = item.selected.get();
        self.icon_frame.button_control_base().selected.set(selected);
        self.info_frame.button_control_base().selected.set(selected);
        if selected {
            self.set_z_order(2);
        } else if self.icon_frame.button_control_base().hover.get() {
            self.set_z_order(1);
        } else {
            self.set_z_order(0);
        }
        self.shown.set(true);
    }
}

impl IControlOwner for TradeEquipmentListLine {}
