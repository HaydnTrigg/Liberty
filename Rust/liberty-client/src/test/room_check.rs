use crate::bases::CharacterObject;
use crate::bases::LocationController;
use crate::bases::RoomObject;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::common::ResourceStrings;
use glam::Affine3;
use glam::Vec3;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::CharacterProperties;
use liberty_game::common::CostumeDescriptions;
use liberty_game::common::Occupancy;
use liberty_game::common::StringId;
use std::any::Any;
use std::ops::RangeInclusive;
use std::rc::Rc;

pub struct RoomCheck;

impl RoomCheck {
    pub const PART_NAMES: [&str; 4] = ["body", "head", "left hand", "right hand"];
    pub const MAX_PLACE_DISTANCE: f32 = 3.0;
    pub const MAX_PART_DISTANCE: f32 = 2.5;
    pub const SCALES: RangeInclusive<f32> = 0.5..=2.0;
    pub const MIN_VOLUME: f32 = 0.9;
    pub fn characters(room: &Rc<RoomObject>) -> Result<i32, String> {
        let Some(characters) = LocationController::instance().get_characters(room.room.get())
        else {
            return Err("the room has no character list".to_string());
        };
        let mut count = 0;
        for index in 0..characters.count() {
            let properties = characters.require_record_at(index);
            if properties.room.get() != room.room.get()
                || !CharacterObject::has_costume(&properties.costume.borrow())
            {
                continue;
            }
            let character = room
                .find_character(properties.get_key())
                .ok_or_else(|| "it was not created".to_string());
            character
                .and_then(|character| Self::character(&character))
                .map_err(|why| format!("{}: {why}", Self::name(&properties)))?;
            count += 1;
        }
        Ok(count)
    }
    pub fn objects(room: &Rc<RoomObject>) -> Result<i32, String> {
        let mut pending: Vec<Rc<EngineInstance>> = room.instance.borrow().iter().cloned().collect();
        pending.extend(
            SupportObjectBase::all()
                .values()
                .into_iter()
                .filter(|object| {
                    object
                        .support_object_base()
                        .owner_room
                        .as_ref()
                        .is_some_and(|owner| Rc::ptr_eq(owner, room))
                        && !(object.clone() as Rc<dyn Any>).is::<CharacterObject>()
                })
                .filter_map(|object| object.get_instance()),
        );
        let mut count = 0;
        while let Some(instance) = pending.pop() {
            pending.extend(std::iter::successors(instance.first_child(), |child| {
                child.next()
            }));
            if let Some(why) = Self::broken(instance.transform()) {
                return Err(format!(
                    "the scene object {} {why}",
                    instance.archetype().name()
                ));
            }
            count += 1;
        }
        Ok(count)
    }
    pub fn broken(transform: Affine3) -> Option<String> {
        let matrix = transform.matrix3;
        let scales = [matrix.x_axis, matrix.y_axis, matrix.z_axis].map(Vec3::length);
        let volume = matrix.determinant().abs() / scales.iter().product::<f32>();
        if !transform.is_finite() {
            Some(format!(
                "is at {} with scales {scales:?}",
                transform.translation
            ))
        } else if scales.iter().any(|scale| !Self::SCALES.contains(scale))
            || volume < Self::MIN_VOLUME
        {
            Some(format!(
                "is scaled {scales:?} with {volume:.3} of its volume at {}",
                transform.translation
            ))
        } else {
            None
        }
    }
    pub fn name(properties: &CharacterProperties) -> String {
        let name = if properties.individual_name.get() != StringId::None {
            ResourceStrings::load_copy(properties.individual_name.get())
        } else {
            properties.name.borrow().clone()
        };
        format!(
            "{} at {}",
            name.replace('\n', " "),
            properties.placement.borrow()
        )
    }
    fn character(character: &CharacterObject) -> Result<(), String> {
        let deformable = character
            .get_deformable()
            .ok_or_else(|| "it has no model".to_string())?;
        let body = character
            .get_instance()
            .filter(|body| !body.is_destroyed())
            .ok_or_else(|| "its body has no skeleton".to_string())?;
        let position = body.position();
        if !position.is_finite() {
            return Err(format!("its body is at {position}"));
        }
        if let Some(place) = character.place.borrow().as_ref()
            && character.properties.occupancy.get() != Occupancy::Player
        {
            let distance = position.distance(place.csys.position.get());
            if distance > Self::MAX_PLACE_DISTANCE {
                return Err(format!("its body is {distance:.2} m from its placement"));
            }
        }

        let costume = character.properties.costume.borrow().clone();
        let ids = [
            costume.body,
            costume.head,
            costume.left_hand,
            costume.right_hand,
        ];
        let lods = character.model.lods.borrow().clone();
        let parts = deformable.parts();
        let mut made = 0;
        for (kind, name) in Self::PART_NAMES.iter().enumerate() {
            if ids[kind] == 0 {
                continue;
            }
            if lods[kind] <= 0 {
                return Err(format!("its {name} has no mesh"));
            }
            let part = parts
                .get(made)
                .filter(|part| part.mesh_count() > 0 && part.has_skeleton())
                .ok_or_else(|| format!("its {name} was not made"))?;
            made += 1;
            let skeleton = part.skeleton();
            let root = skeleton
                .root()
                .filter(|root| !root.is_destroyed())
                .ok_or_else(|| format!("its {name} has no skeleton"))?;
            if !Rc::ptr_eq(&root.root(), &body) {
                return Err(format!("its {name} is not attached to its body"));
            }
            if let Some(why) = skeleton
                .bones()
                .iter()
                .find_map(|bone| Self::broken(bone.transform()))
            {
                return Err(format!("a bone of its {name} {why}"));
            }
            let distance = root.position().distance(position);
            if distance > Self::MAX_PART_DISTANCE {
                return Err(format!("its {name} is {distance:.2} m from its body"));
            }
        }
        if made != parts.len() {
            return Err(format!("it has {} parts, not {made}", parts.len()));
        }

        let accessories = character.accessories.borrow().clone();
        for (id, accessory) in costume.accessories().into_iter().zip(accessories) {
            let Some(item) = CostumeDescriptions::required().find_accessory(id) else {
                continue;
            };
            if item.mesh.borrow().is_empty()
                || character
                    .hardpoints
                    .find_name(Some(&item.character_hardpoint.borrow()))
                    == -1
            {
                continue;
            }
            if !accessory.is_some_and(|accessory| {
                !accessory.is_destroyed() && Rc::ptr_eq(&accessory.root(), &body)
            }) {
                return Err(format!(
                    "its {} is not attached to its body",
                    item.mesh.borrow()
                ));
            }
        }

        match deformable.get_bounding_sphere() {
            Some((radius, center))
                if radius.is_finite()
                    && center.is_finite()
                    && center.distance(position) <= Self::MAX_PART_DISTANCE =>
            {
                Ok(())
            }
            bounds => Err(format!("it is not drawn (bounds {bounds:?})")),
        }
    }
}
