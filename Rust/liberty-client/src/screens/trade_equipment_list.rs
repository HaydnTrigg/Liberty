use crate::interface::IControlOwner;
use crate::interface::ScrollControl;
use crate::interface::ScrollControlSpec;
use crate::interface::ScrollPartSpec;
use crate::interface::ScrollThumbSpec;
use crate::interface::Window3D;
use crate::interface::WindowControl;
use crate::screens::NeuroNetTradeControlName;
use crate::screens::Player;
use crate::screens::TradeEquipmentListLine;
use crate::screens::current;
use crate::screens::same_object;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ArchetypeId;
use liberty_game::common::EquipmentItem;
use liberty_game::common::EquipmentItemList;
use liberty_game::common::GoodList;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Clone, Copy)]
pub struct TradeListHardpoints<'a> {
    pub list: Option<&'a str>,
    pub back: Option<&'a str>,
    pub previous: Option<&'a str>,
    pub next: Option<&'a str>,
    pub thumb_first: Option<&'a str>,
    pub thumb_last: Option<&'a str>,
}

pub struct TradeEquipmentList {
    pub this: Weak<Self>,
    pub scroll_bar: Rc<ScrollControl>,
    pub lines: Vec<Rc<TradeEquipmentListLine>>,
    pub items: Rc<EquipmentItemList>,
    pub first_shown_item: Cell<i32>,
    pub money: Rc<EquipmentItem>,
    pub infocard_item: RefCell<Option<Rc<EquipmentItem>>>,
    pub has_infocard_buttons: bool,
    pub icons_only: Cell<bool>,
    pub highlight_frames: bool,
    pub cargo_space_occupied: Cell<f64>,
}

impl TradeEquipmentList {
    pub const LINE_COUNT: i32 = 5;
    pub fn new(
        parent: &Rc<dyn WindowControl>,
        hardpoints: TradeListHardpoints<'_>,
        has_infocard_buttons: bool,
        highlight_frames: bool,
    ) -> Rc<Self> {
        let TradeListHardpoints {
            list: hardpoint,
            back: back_hardpoint,
            previous: previous_hardpoint,
            next: next_hardpoint,
            thumb_first: thumb_first_hardpoint,
            thumb_last: thumb_last_hardpoint,
        } = hardpoints;
        let mut hardpoint_transform = Transform::identity();
        parent.get_hardpoint_transform(hardpoint, &mut hardpoint_transform);
        let list = Rc::new_cyclic(|this| {
            let mut position = hardpoint_transform.translation;
            let mut lines = vec![TradeEquipmentListLine::new(
                Some(this),
                has_infocard_buttons,
                parent,
                position,
            )];
            let line_height = lines[0].info_frame.window_control_base().size.get().y * 2.0;
            for _ in 1..Self::LINE_COUNT {
                position.y -= line_height;
                lines.push(TradeEquipmentListLine::new(
                    Some(this),
                    has_infocard_buttons,
                    parent,
                    position,
                ));
            }
            let zero = Vector::new(0.0, 0.0, 0.0);
            let scroll_bar = parent.create_scroll_control(
                Some(&NeuroNetTradeControlName::new(Some("ScrollBar")).text),
                ScrollControlSpec {
                    back: ScrollPartSpec {
                        mesh: Some("interface\\multiplayer\\trade\\TRADE_inventoryscrollbar.3db"),
                        offset: zero,
                        hardpoint: back_hardpoint,
                        mouse: Vector::new(0.01, 0.14, 0.0),
                        no_mesh_render: true,
                    },
                    next_button: ScrollPartSpec {
                        mesh: Some("interface\\multiplayer\\trade\\TRADE_down_arrow.3db"),
                        offset: zero,
                        hardpoint: next_hardpoint,
                        mouse: Vector::new(0.012, 0.009, 0.0),
                        no_mesh_render: false,
                    },
                    previous_button: ScrollPartSpec {
                        mesh: Some("interface\\multiplayer\\trade\\TRADE_up_arrow.3db"),
                        offset: zero,
                        hardpoint: previous_hardpoint,
                        mouse: Vector::new(0.012, 0.009, 0.0),
                        no_mesh_render: false,
                    },
                    thumb: ScrollThumbSpec {
                        mesh: Some("interface\\multiplayer\\trade\\TRADE_scrollhandle.3db"),
                        first_offset: zero,
                        last_offset: zero,
                        first_hardpoint: thumb_first_hardpoint,
                        last_hardpoint: thumb_last_hardpoint,
                        mouse: Vector::new(0.01, 0.018, 0.0),
                        no_mesh_render: false,
                    },
                    min_range: 0,
                    max_range: 0,
                    page_size: Self::LINE_COUNT,
                    slider_behavior: false,
                },
            );
            let money = EquipmentItem::new();
            money.set_count(0);
            Self {
                this: this.clone(),
                scroll_bar,
                lines,
                items: EquipmentItemList::new(),
                first_shown_item: Cell::new(0),
                money,
                infocard_item: RefCell::new(None),
                has_infocard_buttons,
                icons_only: Cell::new(false),
                highlight_frames,
                cargo_space_occupied: Cell::new(0.0),
            }
        });
        *list.scroll_bar.base.user_object.borrow_mut() = Some(list.clone());
        list.refresh();
        list
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.items.delete();
        for line in &self.lines {
            line.delete();
        }
        *self.scroll_bar.base.user_object.borrow_mut() = None;
    }
    pub fn add_money(&self, amount: i32) -> i32 {
        self.set_money(self.money.count.get().wrapping_add(amount))
    }
    pub fn add_item(&self, item: &Rc<EquipmentItem>) {
        let copy = EquipmentItem::duplicate(item);
        copy.selected.set(false);
        self.items
            .add_equipment_item(&copy, GoodList::is_combinable(copy.archetype_id.get()));
        self.cargo_space_occupied
            .set(self.items.get_cargo_space_occupied() as f64);
        self.update_range();
        self.refresh();
    }
    pub fn remove_item(&self, id: u16, count: i32) -> Option<Rc<EquipmentItem>> {
        let found = self.items.find_equipment_item_id(id);
        self.items.remove_equipment_item(id, count);
        self.cargo_space_occupied
            .set(self.items.get_cargo_space_occupied() as f64);
        let remaining = self.items.find_equipment_item_id(id);
        if remaining.is_none() && same_object(current(&self.infocard_item).as_ref(), found.as_ref())
        {
            *self.infocard_item.borrow_mut() = None;
        }
        self.update_range();
        self.refresh();
        remaining.and(found)
    }
    pub fn hide(&self) {
        for line in &self.lines {
            line.hide();
        }
        self.scroll_bar.hide();
    }
    pub fn show(&self) {
        for line in &self.lines {
            line.show();
        }
        self.scroll_bar.show();
    }
    pub fn deselect(&self) {
        if let Some(infocard_item) = self.infocard_item.take() {
            infocard_item.selected.set(false);
        }
    }
    pub fn set_money(&self, amount: i32) -> i32 {
        let mut money_item = self.items.next_of_archetype(ArchetypeId::none(), None);
        if amount == 0
            && let Some(money_item) = &money_item
        {
            if same_object(current(&self.infocard_item).as_ref(), Some(money_item)) {
                *self.infocard_item.borrow_mut() = None;
            }
            let money_id = money_item.id.get();
            self.items
                .equip
                .borrow_mut()
                .retain(|item| item.id.get() != money_id);
        } else {
            if money_item.is_none() && amount != 0 {
                self.items
                    .equip
                    .borrow_mut()
                    .push(EquipmentItem::duplicate(&self.money));
                money_item = self.items.next_of_archetype(ArchetypeId::none(), None);
            }
            if amount != 0
                && let Some(money_item) = &money_item
            {
                money_item.set_count(amount);
            }
        }
        self.money.set_count(amount);
        self.refresh();
        amount
    }
    pub fn fill_from_player(&self) {
        let equipment = Player::equipment();
        self.items.equip.borrow_mut().clear();
        if Player::cash() != 0 {
            self.money.set_count(Player::cash());
            self.items
                .equip
                .borrow_mut()
                .push(EquipmentItem::duplicate(&self.money));
        }
        for item in &current(&equipment.equip) {
            if !item.equipped.get() && !item.temporary.get() {
                self.items
                    .equip
                    .borrow_mut()
                    .push(EquipmentItem::duplicate(item));
            }
        }
        self.refresh();
        self.update_range();
    }
    pub fn update_range(&self) {
        let mut range = self.items.equip.borrow().len() as i32 - Self::LINE_COUNT;
        if range < 0 {
            range = 0;
        }
        self.scroll_bar.set_scroll_range(0, range);
    }
    pub fn refresh(&self) {
        let items = current(&self.items.equip);
        let first = self.first_shown_item.get();
        let mut line_index = 0;
        while line_index < self.lines.len() as i32 && first + line_index < items.len() as i32 {
            let line = &self.lines[line_index as usize];
            line.set_item(items[(first + line_index) as usize].clone());
            if self.icons_only.get() {
                line.show_icon();
            } else {
                line.highlight(self.highlight_frames);
            }
            line_index += 1;
        }
        for line in self.lines.iter().skip(line_index as usize) {
            line.clear();
        }
    }
}

impl IControlOwner for TradeEquipmentList {}
