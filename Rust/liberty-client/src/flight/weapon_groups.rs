use crate::ClientMain;
use crate::flight::ActivateMode;
use crate::flight::ShipKeyCommand;
use crate::flight::Space;
use crate::flight::WeaponGroup;
use crate::interface::UserCommand;
use crate::screens::Player;
use liberty_game::common::Equip;
use liberty_game::common::EquipType;
use liberty_game::common::EquippedObject;
use liberty_game::common::GameObject;
use liberty_game::common::GunEquip;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::common::Watcher;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static WEAPON_GROUPS_INSTANCE: Rc<WeaponGroups> = WeaponGroups::initial_instance();
}

pub struct WeaponGroups {
    pub this: Weak<Self>,
    pub ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub groups: RefCell<Vec<Rc<WeaponGroup>>>,
    pub server_text: RefCell<String>,
    pub current: Cell<i32>,
}

impl WeaponGroups {
    fn initial_instance() -> Rc<WeaponGroups> {
        Self::new()
    }
    pub fn instance() -> Rc<WeaponGroups> {
        WEAPON_GROUPS_INSTANCE.with(Clone::clone)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ship: Watcher::new(None),
            groups: RefCell::new(Vec::new()),
            server_text: RefCell::new(String::new()),
            current: Cell::new(0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_equipped_object(&self) -> Option<Rc<dyn EquippedObject>> {
        self.ship
            .get()
            .and_then(|object| object.get_common_object())
            .and_then(|object| object.as_equipped_object())
    }
    pub fn delete_groups(&self) {
        self.groups.borrow_mut().clear();
    }
    pub fn set_ship(&self, object: Option<&Rc<dyn SpaceObject>>) {
        self.ship.copy_from(object);
    }
    pub fn find(&self, id: i32) -> i32 {
        self.groups
            .borrow()
            .iter()
            .position(|group| group.id.get() == id)
            .map_or(-1, |index| index as i32)
    }
    pub fn store(&self, id: i32) {
        let index = self.find(id);
        let group = if index != -1 {
            let group = self.groups.borrow()[index as usize].clone();
            group.hardpoints.borrow_mut().clear();
            group
        } else {
            let group = WeaponGroup::new();
            group.id.set(id);
            self.groups.borrow_mut().push(group.clone());
            group
        };

        if let Some(equipped) = self.get_equipped_object() {
            for equipment in equipped
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Launchers, false)
            {
                if equipment.is_active() {
                    group
                        .hardpoints
                        .borrow_mut()
                        .push(Self::hardpoint_of(&equipment));
                }
            }
        }
        self.send();
    }
    pub fn get_weapons(&self, id: i32, ids: &mut [u16], max: i32) -> i32 {
        let index = self.find(id);
        if index == -1 {
            return 0;
        }

        let mut count = 0;
        let group = self.groups.borrow()[index as usize].clone();
        if let Some(equipped) = self.get_equipped_object() {
            for equipment in equipped
                .equipped_object_base()
                .equip_manager
                .equipment(EquipType::Launchers, false)
            {
                if count >= max {
                    break;
                }
                if Self::has_hardpoint(&group, &Self::hardpoint_of(&equipment)) {
                    ids[count as usize] = equipment.get_id();
                    count += 1;
                }
            }
        }
        count
    }
    pub fn activate(&self, id: i32) {
        let Some(equipped) = self.get_equipped_object() else {
            return;
        };

        let index = self.find(id);
        let group = if index != -1 {
            Some(self.groups.borrow()[index as usize].clone())
        } else {
            None
        };

        for equipment in equipped
            .equipped_object_base()
            .equip_manager
            .equipment(EquipType::Launchers, false)
        {
            let Some(group) = &group else {
                if equipment.is_active() {
                    Self::toggle_equipment(&equipment);
                }
                continue;
            };

            if equipment.is_active() != Self::has_hardpoint(group, &Self::hardpoint_of(&equipment))
            {
                Self::toggle_equipment(&equipment);

                if equipment.is_active()
                    && equipment.downcast::<GunEquip>().is_some()
                    && let Some(grouped) = self.ship.get()
                {
                    let common: Rc<dyn GameObject> = equipped.clone();
                    let player_ship = common
                        .downcast::<Ship>()
                        .expect("Specified cast is not valid.");
                    grouped.set_gun_target(
                        equipment.get_id(),
                        player_ship.get_target().as_ref(),
                        player_ship.sub_target.get(),
                        Player::client_id(),
                    );
                }
            }
        }
    }
    pub fn send(&self) {
        let mut text = String::new();
        for group in self.groups.borrow().iter() {
            for hardpoint in group.hardpoints.borrow().iter() {
                text += &format!("wg = {}, {hardpoint}\n", group.id.get());
            }
        }
        text += "\n";
        *self.server_text.borrow_mut() = text.clone();
        ClientMain::server().set_weapon_group(Player::client_id(), text);
    }
    pub fn set_from_server_text(&self, lines: &str) {
        self.delete_groups();

        let text: Vec<char> = lines.chars().collect();
        let mut position = 0;
        let size = text.len();

        while position < size {
            while position < size && !text[position].is_ascii_digit() {
                if text[position] < ' ' {
                    return;
                }
                position += 1;
            }

            let mut id = 0i32;
            while position < size && text[position].is_ascii_digit() {
                id = id
                    .wrapping_mul(10)
                    .wrapping_add(text[position] as i32)
                    .wrapping_sub('0' as i32);
                position += 1;
            }

            while position < size && text[position] != ',' {
                if text[position] < ' ' {
                    return;
                }
                position += 1;
            }
            while position < size && (text[position] == ',' || text[position] == ' ') {
                position += 1;
            }

            let mut hardpoint = String::new();
            while position < size && text[position] >= ' ' {
                if text[position] != ' ' {
                    hardpoint.push(text[position]);
                }
                position += 1;
            }
            while position < size && text[position] < ' ' {
                position += 1;
            }

            let index = self.find(id);
            let group = if index != -1 {
                self.groups.borrow()[index as usize].clone()
            } else {
                let group = WeaponGroup::new();
                group.id.set(id);
                self.groups.borrow_mut().push(group.clone());
                group
            };
            group.hardpoints.borrow_mut().push(hardpoint);
        }
    }
    pub fn clear(&self) {
        self.delete_groups();
        self.send();
    }
    pub fn add_weapon(&self, id: i32, hardpoint: &str) {
        let index = self.find(id);
        if index == -1 {
            return;
        }

        let group = self.groups.borrow()[index as usize].clone();
        if Self::has_hardpoint(&group, hardpoint) {
            return;
        }
        group.hardpoints.borrow_mut().push(hardpoint.to_string());
        self.send();
    }
    pub fn remove_weapon(&self, hardpoint: Option<&str>) {
        for group in self.groups.borrow().iter() {
            group
                .hardpoints
                .borrow_mut()
                .retain(|name| !hardpoint.is_some_and(|hardpoint| eq_ignore_case(name, hardpoint)));
        }
        self.send();
    }
    pub fn has_hardpoint(group: &Rc<WeaponGroup>, hardpoint: &str) -> bool {
        group
            .hardpoints
            .borrow()
            .iter()
            .any(|name| eq_ignore_case(name, hardpoint))
    }
    fn hardpoint_of(equipment: &Rc<dyn Equip>) -> String {
        equipment
            .as_external_equip()
            .expect("Specified cast is not valid.")
            .get_parent_hardpoint_name()
            .value()
    }
    pub fn toggle_equipment(equipment: &Rc<dyn Equip>) {
        let command = ShipKeyCommand::new();
        command.event.set(UserCommand::ActivateItem);
        command.equipment.set(equipment.get_id());
        command.mode.set(ActivateMode::Toggle);
        Space::handle_key_command(&command);
    }
}
