use std::cell::RefCell;
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_files::ini::Numbers;
use liberty_files::utf::UtfEntry;
use liberty_graphics::BlendFactor;
use liberty_platform::Log;

use super::{
    AlchemyRenderer, EndOfDataException, FxAnimatedKey, FxAnimatedSingle, FxAnimatedSingleRamp,
    FxAnimatedTransform, FxBlendPair, FxCurveRamp, FxEasing, FxFileReader, FxMath, FxNodeClasses,
    FxNodeProperties, FxNodeRef, FxPropertyKey, FxPropertyType, FxRampColor, FxRampColorRamp,
    FxRampSingle, FxRampSingleRamp,
};

const SECTION: &str = "AlchemyNodeLibrary";

const BOOL_VALUE_BIT: u16 = 0x8000;

const PROPERTY_TYPE_MASK: u16 = 0x7FFF;

const HAS_CHANNELS_FLAG: u32 = 0x80;

const MAX_STEM_LENGTH: usize = 211;

const MAX_EXTENSION_LENGTH: usize = 31;

const VERSION10: f32 = 1.0;

const VERSION11: f32 = 1.1;

pub struct FxNodeLibrary {
    renderer: Weak<AlchemyRenderer>,
    nodes: RefCell<IndexMap<u32, FxNodeRef>>,
}

impl FxNodeLibrary {
    pub(crate) fn new(renderer: Weak<AlchemyRenderer>) -> FxNodeLibrary {
        FxNodeLibrary {
            renderer,
            nodes: RefCell::new(IndexMap::new()),
        }
    }

    pub fn name_hash(&self, name: Option<&str>) -> u32 {
        FxMath::crc(name)
    }

    pub fn create_node(&self, hash: u32) -> Option<FxNodeRef> {
        let node = self.nodes.borrow().get(&hash).cloned();
        node.map(|node| node.clone_node())
    }

    pub fn clear_nodes(&self) {
        let nodes: Vec<FxNodeRef> = self.nodes.borrow().values().cloned().collect();
        for node in &nodes {
            node.release();
        }
        self.nodes.borrow_mut().clear();
    }

    pub fn add(&self, name: &str, node: FxNodeRef) -> bool {
        let key = self.name_hash(Some(name));
        let existing = self.nodes.borrow().get(&key).cloned();
        if let Some(existing) = existing {
            if existing.name().as_deref() != Some(name) {
                Log::error("Different name generates same Hash value!!\n");
            }
            node.release();
            return true;
        }
        node.properties().node().set_name(Some(name));
        self.nodes.borrow_mut().insert(key, node);
        true
    }

    pub fn read(&self, directory: Option<&UtfEntry>) {
        let Some(mut file) = directory.and_then(|found| FxFileReader::open(found, SECTION)) else {
            return;
        };
        let _ = self.read_nodes(&mut file);
    }

    fn read_nodes(&self, file: &mut FxFileReader) -> Result<(), EndOfDataException> {
        let version = file.read_single()?;
        let count = file.read_int32()?;
        for _ in 0..count {
            let Some(mut class_name) = file.read_string()? else {
                return Ok(());
            };
            if class_name == "FxColideField" {
                class_name = "FxCollideField".to_string();
            }
            let node = match FxNodeClasses::try_create(&class_name) {
                None => {
                    Log::error(&format!(
                        "Unable to create instance of node \"{}\". Aborting node library load.\n",
                        class_name
                    ));
                    return Ok(());
                }
                Some(None) => {
                    Log::error(&format!(
                        "Node class \"{}\" is not an FxNode. Aborting node library load.\n",
                        class_name
                    ));
                    return Ok(());
                }
                Some(Some(node)) => node,
            };
            node.initialize(self.renderer.clone(), Some(&class_name));
            let properties = node.properties();
            let complete = Self::read_properties(file, properties, version);
            let mut name = properties.node().name().unwrap_or_default();
            if name.is_empty() {
                Log::warning("This node has empty name. Alchemy give new name for this node.");
                name = self.make_unique_name("unnamed");
                properties.node().set_name(Some(&name));
            }
            self.add(&name, node.clone());
            if !complete {
                return Ok(());
            }
        }
        Ok(())
    }

    fn make_unique_name(&self, name: &str) -> String {
        let mut name = name.to_string();
        let mut stem = String::new();
        let mut extension = String::new();
        let mut number = 0i32;
        while self
            .nodes
            .borrow()
            .contains_key(&self.name_hash(Some(&name)))
        {
            if number == 0 {
                let dot = name.rfind('.');
                stem = name[..dot.unwrap_or(name.len()).min(MAX_STEM_LENGTH)].to_string();
                extension = match dot {
                    Some(dot) => name[dot..name.len().min(dot + MAX_EXTENSION_LENGTH)].to_string(),
                    None => String::new(),
                };
                if let Some(mark) = stem.rfind('#') {
                    number = Numbers::parse_int(&stem[mark + 1..]);
                    stem.truncate(mark);
                }
            }
            number = number.wrapping_add(1);
            name = format!("{}#{}{}", stem, number, extension);
        }
        name
    }

    fn read_properties(
        file: &mut FxFileReader,
        properties: &dyn FxNodeProperties,
        version: f32,
    ) -> bool {
        Self::read_property_list(file, properties, version).is_ok()
    }

    fn read_property_list(
        file: &mut FxFileReader,
        properties: &dyn FxNodeProperties,
        version: f32,
    ) -> Result<(), EndOfDataException> {
        let mut r#type = file.read_uint16()?;
        while r#type != 0 {
            let key = match FxPropertyKey(file.read_uint32()?) {
                FxPropertyKey::OldEmitterLodCurve => FxPropertyKey::EmitterLodCurve,
                FxPropertyKey::OldBasicAppearanceLodCurve => FxPropertyKey::BasicAppearanceLodCurve,
                hashed => hashed,
            };
            if version == VERSION10 {
                r#type = match FxPropertyType(r#type) {
                    FxPropertyType::RampSingle => FxPropertyType::RampSingleRamp.0,
                    FxPropertyType::RampColor => FxPropertyType::RampColorRamp.0,
                    FxPropertyType::AnimatedSingle => FxPropertyType::AnimatedSingleRamp.0,
                    _ => r#type,
                };
            }
            Self::read_property(file, properties, key, r#type, version)?;
            r#type = file.read_uint16()?;
        }
        Ok(())
    }

    fn read_property(
        file: &mut FxFileReader,
        properties: &dyn FxNodeProperties,
        key: FxPropertyKey,
        r#type: u16,
        version: f32,
    ) -> Result<(), EndOfDataException> {
        match FxPropertyType(r#type & PROPERTY_TYPE_MASK) {
            FxPropertyType::Bool => properties.set_bool(key, (r#type & BOOL_VALUE_BIT) != 0),

            FxPropertyType::RampSingle => {
                Self::read_ramp_single(file, &FxRampSingle::new())?;
            }
            FxPropertyType::RampColor => {
                Self::read_ramp_color(file, &FxRampColor::new())?;
            }
            FxPropertyType::AnimatedSingle => {
                Self::read_animated_single(file, &FxAnimatedSingle::new())?;
            }

            FxPropertyType::String => {
                if let Some(text) = file.read_string()? {
                    properties.set_string(key, Some(&text));
                }
            }

            FxPropertyType::RampSingleRamp => {
                let temporary;
                let ramp = match properties.get_ramp_single_ramp(key) {
                    Some(ramp) => ramp,
                    None => {
                        temporary = FxRampSingleRamp::new();
                        &temporary
                    }
                };
                if Self::read_curve_ramp(
                    file,
                    ramp,
                    version,
                    FxRampSingle::new,
                    Self::read_ramp_single,
                )? {
                    for index in 0..ramp.key_count() {
                        let curve = ramp.get_key_curve(index);
                        if curve.key_count() == 0 {
                            curve.add_key(0.0, 0.0);
                        }
                    }
                }
            }

            FxPropertyType::RampColorRamp => {
                let temporary;
                let ramp = match properties.get_ramp_color_ramp(key) {
                    Some(ramp) => ramp,
                    None => {
                        temporary = FxRampColorRamp::new();
                        &temporary
                    }
                };
                if Self::read_curve_ramp(
                    file,
                    ramp,
                    version,
                    FxRampColor::new,
                    Self::read_ramp_color,
                )? {
                    for index in 0..ramp.key_count() {
                        let curve = ramp.get_key_curve(index);
                        if curve.key_count() == 0 {
                            curve.add_key(0.0, 0.8, 0.8, 0.8);
                        }
                    }
                }
            }

            FxPropertyType::AnimatedSingleRamp => {
                let temporary;
                let ramp = match properties.get_animated_single_ramp(key) {
                    Some(ramp) => ramp,
                    None => {
                        temporary = FxAnimatedSingleRamp::new();
                        &temporary
                    }
                };
                Self::read_curve_ramp(
                    file,
                    ramp,
                    version,
                    FxAnimatedSingle::new,
                    Self::read_animated_single,
                )?;
            }

            FxPropertyType::Blend => {
                let source = BlendFactor(file.read_uint32()?);
                let destination = BlendFactor(file.read_uint32()?);
                properties.set_blend(key, FxBlendPair::new(source, destination));
            }

            FxPropertyType::Int => properties.set_int(key, file.read_int32()?),

            FxPropertyType::Float => properties.set_float(key, file.read_single()?),

            FxPropertyType::Transform => {
                let temporary;
                let transform = match properties.get_transform(key) {
                    Some(transform) => transform,
                    None => {
                        temporary = FxAnimatedTransform::new();
                        &temporary
                    }
                };
                Self::read_transform(file, transform, version)?;
            }

            _ => Log::error("Unknown type of property"),
        }
        Ok(())
    }

    fn read_ramp_single(
        file: &mut FxFileReader,
        curve: &FxRampSingle,
    ) -> Result<bool, EndOfDataException> {
        curve.clear();
        curve.set_easing(FxEasing(u32::from(file.read_byte()?)));
        let count = file.read_byte()?;
        for _ in 0..count {
            let time = file.read_single()?;
            curve.add_key(time, file.read_single()?);
        }
        Ok(true)
    }

    fn read_ramp_color(
        file: &mut FxFileReader,
        curve: &FxRampColor,
    ) -> Result<bool, EndOfDataException> {
        curve.clear();
        curve.set_easing(FxEasing(u32::from(file.read_byte()?)));
        let count = file.read_byte()?;
        for _ in 0..count {
            let time = file.read_single()?;
            let red = file.read_single()?;
            let green = file.read_single()?;
            curve.add_key(time, red, green, file.read_single()?);
        }
        Ok(true)
    }

    fn read_animated_single(
        file: &mut FxFileReader,
        curve: &FxAnimatedSingle,
    ) -> Result<bool, EndOfDataException> {
        curve.clear();
        let default_value = file.read_single()?;
        let extrapolation = file.read_uint16()?;
        let count = file.read_uint16()?;
        curve.set_default_value(default_value);
        for _ in 0..count {
            let time = file.read_single()?;
            let value = file.read_single()?;
            let slope_in = file.read_single()?;
            let slope_out = file.read_single()?;
            curve.add_key(
                time,
                &FxAnimatedKey {
                    value,
                    slope_in,
                    slope_out,
                },
            );
        }
        if !curve.set_extrapolation(u32::from(extrapolation)) && extrapolation != 0 {
            Log::warning("Failed to set non-zero loop type for animated single on load.\n");
            return Ok(false);
        }
        Ok(true)
    }

    fn read_curve_ramp<TCurve>(
        file: &mut FxFileReader,
        ramp: &FxCurveRamp<TCurve>,
        version: f32,
        make_curve: fn() -> TCurve,
        read_curve: fn(&mut FxFileReader, &TCurve) -> Result<bool, EndOfDataException>,
    ) -> Result<bool, EndOfDataException> {
        ramp.clear();
        if version == VERSION10 {
            let curve = make_curve();
            if !read_curve(file, &curve)? {
                return Ok(false);
            }
            ramp.add_key(0.0, Rc::new(curve));
            return Ok(true);
        }
        if version == VERSION11 {
            ramp.set_easing(FxEasing(u32::from(file.read_byte()?)));
            let count = file.read_byte()?;
            for _ in 0..count {
                let curve = make_curve();
                let parameter = file.read_single()?;
                if !read_curve(file, &curve)? {
                    return Ok(false);
                }
                ramp.add_key(parameter, Rc::new(curve));
            }
            return Ok(true);
        }
        Log::error("Unknown version");
        Ok(false)
    }

    fn read_transform(
        file: &mut FxFileReader,
        transform: &FxAnimatedTransform,
        version: f32,
    ) -> Result<(), EndOfDataException> {
        if ((file.read_uint32()? >> 24) & HAS_CHANNELS_FLAG) != 0 {
            for channel in 0..FxAnimatedTransform::CHANNEL_COUNT {
                if !Self::read_curve_ramp(
                    file,
                    transform.get_channel(channel),
                    version,
                    FxAnimatedSingle::new,
                    Self::read_animated_single,
                )? {
                    return Ok(());
                }
            }
            transform.update_constants();
        }
        Ok(())
    }
}
