use crate::bases::CharacterObject;
use crate::bases::CharacterPlacement;
use crate::bases::RoomObject;
use crate::screens::Player;
use liberty_game::common::CharacterPlacementInfo;
use liberty_game::common::CharacterProperties;
use liberty_game::common::ClientId;
use liberty_game::common::Csys;
use liberty_game::common::Occupancy;
use liberty_game::common::OwnerVector;
use liberty_game::common::Posture;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CharacterPlacements {
    pub this: Weak<Self>,
    pub placements: RefCell<Vec<Rc<CharacterPlacement>>>,
}

impl CharacterPlacements {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            placements: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count(&self) -> i32 {
        self.placements.borrow().len() as i32
    }
    pub fn init(&self, places: &Rc<OwnerVector<CharacterPlacementInfo>>) {
        for place_index in 0..places.count() {
            let place = places.get(place_index);
            if place.posture.get() != Posture::Special {
                self.placements
                    .borrow_mut()
                    .push(CharacterPlacement::new(place));
            }
        }
    }
    pub fn create(
        &self,
        properties: &Rc<CharacterProperties>,
        room: Option<&Rc<RoomObject>>,
    ) -> Option<Rc<CharacterObject>> {
        let mut occupancy = properties.occupancy.get();
        if properties.client.get() != ClientId::none()
            && properties.client.get() != Player::client_id()
        {
            occupancy = Occupancy::OtherPlayer;
        }

        let placements = self.placements.borrow().clone();
        let placement_name = properties.placement.borrow().clone();

        let index = if !placement_name.is_empty() {
            placements.iter().position(|placement| {
                placement.character.borrow().is_none()
                    && placement.place.is_named(Some(&placement_name))
            })
        } else if occupancy == Occupancy::Player || occupancy == Occupancy::OtherPlayer {
            placements.iter().position(|placement| {
                placement.character.borrow().is_none()
                    && occupancy == placement.place.occupancy.get()
                    && properties.posture.get() == placement.place.posture.get()
            })
        } else {
            let csys = Csys::new();
            csys.set_identity();
            return Some(CharacterObject::create(
                properties, None, -1, room, true, &csys,
            ));
        };

        let index = index?;
        let placement = &placements[index];
        let character = CharacterObject::create(
            properties,
            Some(placement.place.clone()),
            index as i32,
            room,
            false,
            &placement.place.csys,
        );
        *placement.character.borrow_mut() = Some(character.clone());
        Some(character)
    }
    pub fn release(&self, index: i32) {
        let placement = self.placements.borrow()[index as usize].clone();
        *placement.character.borrow_mut() = None;
    }
}
