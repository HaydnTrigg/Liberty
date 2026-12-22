use crate::common::BaseId;
use crate::common::FormattedArgumentType;
use crate::common::GoodId;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::common::SystemId;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FormattedText {
    pub this: Weak<Self>,
    pub arguments: RefCell<Option<Rc<FormattedTextArgument>>>,
    pub string_id: Cell<StringId>,
    pub navigation_markers: Cell<u8>,
    pub systems: Cell<u8>,
    pub bases: Cell<u8>,
    pub strings: Cell<u8>,
    pub goods: Cell<u8>,
    pub ints: Cell<u8>,
    pub reputation_instances: Cell<u8>,
    pub reputation_groups: Cell<u8>,
    pub zones: Cell<u8>,
    pub formatted_texts: Cell<u8>,
    pub installations: Cell<u8>,
    pub loots: Cell<u8>,
}

impl FormattedText {
    pub const MAX_NESTING: i32 = 8;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            arguments: RefCell::new(Default::default()),
            string_id: Cell::new(Default::default()),
            navigation_markers: Cell::new(Default::default()),
            systems: Cell::new(Default::default()),
            bases: Cell::new(Default::default()),
            strings: Cell::new(Default::default()),
            goods: Cell::new(Default::default()),
            ints: Cell::new(Default::default()),
            reputation_instances: Cell::new(Default::default()),
            reputation_groups: Cell::new(Default::default()),
            zones: Cell::new(Default::default()),
            formatted_texts: Cell::new(Default::default()),
            installations: Cell::new(Default::default()),
            loots: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn clear(&self) {
        self.destroy();
        self.zero();
    }
    pub fn get_flattened_size(&self) -> u32 {
        let mut size = 6u32;
        let mut argument = self.arguments.borrow().clone();
        while let Some(current) = argument {
            size = size.wrapping_add(current.get_flattened_size());
            argument = current.next.borrow().clone();
        }
        size
    }
    pub fn find_argument(
        &self,
        index: u8,
        r#type: FormattedArgumentType,
    ) -> Option<Rc<FormattedTextArgument>> {
        let mut argument = self.arguments.borrow().clone();
        while let Some(current) = argument {
            if current.r#type.get() == r#type && current.index.get() == index {
                return Some(current);
            }
            argument = current.next.borrow().clone();
        }
        None
    }
    pub fn duplicate(&self) -> Rc<FormattedText> {
        let copy = FormattedText::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<FormattedText>) {
        self.string_id.set(other.string_id.get());
        let first = other.arguments.borrow().clone();
        self.copy_values(first.as_ref());
        self.reputation_groups.set(other.reputation_groups.get());
        self.reputation_instances
            .set(other.reputation_instances.get());
        self.navigation_markers.set(other.navigation_markers.get());
        self.systems.set(other.systems.get());
        self.bases.set(other.bases.get());
        self.strings.set(other.strings.get());
        self.goods.set(other.goods.get());
        self.ints.set(other.ints.get());
        self.zones.set(other.zones.get());
        self.formatted_texts.set(other.formatted_texts.get());
        self.installations.set(other.installations.get());
        self.loots.set(other.loots.get());
    }
    pub fn zero(&self) {
        *self.arguments.borrow_mut() = None;
        self.string_id.set(StringId::None);
        self.navigation_markers.set(0);
        self.systems.set(0);
        self.bases.set(0);
        self.strings.set(0);
        self.goods.set(0);
        self.ints.set(0);
        self.reputation_instances.set(0);
        self.reputation_groups.set(0);
        self.zones.set(0);
        self.formatted_texts.set(0);
        self.installations.set(0);
        self.loots.set(0);
    }
    pub fn flattened_size(flattened: &[u8], size: u32, depth: i32) -> i32 {
        if size < 6 {
            return -1;
        }
        let count = read_u16(flattened, 4);
        let mut read = 6u32;
        for _ in 0..count {
            if size.wrapping_sub(read) < 3 {
                return -1;
            }
            let r#type = FormattedArgumentType(read_u16(flattened, read as usize));
            read += 3;
            let mut bytes = 4i32;
            if r#type == FormattedArgumentType::Text {
                bytes = if depth < FormattedText::MAX_NESTING {
                    FormattedText::flattened_size(
                        &flattened[read as usize..],
                        size.wrapping_sub(read),
                        depth + 1,
                    )
                } else {
                    -1
                };
            } else if r#type == FormattedArgumentType::NavigationMarker {
                bytes = FormattedTextNavigationMarker::SIZE;
            }
            if bytes < 0 || size.wrapping_sub(read) < bytes as u32 {
                return -1;
            }
            read = read.wrapping_add(bytes as u32);
        }
        read as i32
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn equal(&self, other: &Rc<FormattedText>) -> bool {
        if self.string_id.get() != other.string_id.get() {
            return false;
        }
        let mut argument = self.arguments.borrow().clone();
        let mut other_argument = other.arguments.borrow().clone();
        while let (Some(current), Some(other_current)) = (argument.clone(), other_argument.clone())
        {
            if !current.equal(&other_current) {
                return false;
            }
            argument = current.next.borrow().clone();
            other_argument = other_current.next.borrow().clone();
        }
        match (argument, other_argument) {
            (None, None) => true,
            (Some(left), Some(right)) => Rc::ptr_eq(&left, &right),
            _ => false,
        }
    }
    pub fn append(&self, value: Option<Rc<FormattedTextArgument>>) {
        let Some(value) = value else {
            return;
        };
        let first = self.arguments.borrow().clone();
        let Some(mut link) = first else {
            *self.arguments.borrow_mut() = Some(value);
            return;
        };
        loop {
            let next = link.next.borrow().clone();
            match next {
                Some(next) => link = next,
                None => break,
            }
        }
        *link.next.borrow_mut() = Some(value);
    }
    pub fn append_navigation_marker(&self, marker: &Rc<FormattedTextNavigationMarker>) {
        let index = FormattedText::post_increment(&self.navigation_markers);
        self.append(Some(FormattedTextArgument::new_marker(
            FormattedTextNavigationMarker::duplicate(marker),
            index,
        )));
    }
    pub fn append_system(&self, system: SystemId) {
        let index = FormattedText::post_increment(&self.systems);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::System,
            system.value,
            index,
        )));
    }
    pub fn append_base(&self, base: BaseId) {
        let index = FormattedText::post_increment(&self.bases);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Base,
            base.value,
            index,
        )));
    }
    pub fn append_string(&self, string_id: StringId) {
        let index = FormattedText::post_increment(&self.strings);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::String,
            string_id.0,
            index,
        )));
    }
    pub fn append_good(&self, good: GoodId) {
        let index = FormattedText::post_increment(&self.goods);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Good,
            good.value,
            index,
        )));
    }
    pub fn append_int(&self, number: u32) {
        let index = FormattedText::post_increment(&self.ints);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Int,
            number,
            index,
        )));
    }
    pub fn append_reputation_instance(&self, vibe: i32) {
        let index = FormattedText::post_increment(&self.reputation_instances);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::ReputationInstance,
            vibe as u32,
            index,
        )));
    }
    pub fn append_reputation_group(&self, group: ReputationGroupId) {
        let index = FormattedText::post_increment(&self.reputation_groups);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::ReputationGroup,
            group.value,
            index,
        )));
    }
    pub fn append_zone_id(&self, zone: u32) {
        let index = FormattedText::post_increment(&self.zones);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Zone,
            zone,
            index,
        )));
    }
    pub fn append_formatted_text(&self, text: &Rc<FormattedText>) {
        let index = FormattedText::post_increment(&self.formatted_texts);
        self.append(Some(FormattedTextArgument::new(
            FormattedText::duplicate(text),
            index,
        )));
    }
    pub fn append_installation(&self, installation: i32) {
        let index = FormattedText::post_increment(&self.installations);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Installation,
            installation as u32,
            index,
        )));
    }
    pub fn append_loot(&self, loot: i32) {
        let index = FormattedText::post_increment(&self.loots);
        self.append(Some(FormattedTextArgument::new_type_number(
            FormattedArgumentType::Loot,
            loot as u32,
            index,
        )));
    }
    pub fn begin_mad_lib(&self, string_id: StringId) {
        self.string_id.set(string_id);
    }
    pub fn destroy(&self) {
        let mut value = self.arguments.borrow().clone();
        while let Some(current) = value {
            let next = current.next.borrow().clone();
            current.delete();
            value = next;
        }
        *self.arguments.borrow_mut() = None;
    }
    fn copy_values(&self, first: Option<&Rc<FormattedTextArgument>>) {
        let mut copies: Option<Rc<FormattedTextArgument>> = None;
        let mut link: Option<Rc<FormattedTextArgument>> = None;
        let mut value = first.cloned();
        while let Some(current) = value {
            let copy = FormattedTextArgument::duplicate(&current);
            match &link {
                None => copies = Some(copy.clone()),
                Some(link) => *link.next.borrow_mut() = Some(copy.clone()),
            }
            link = Some(copy);
            value = current.next.borrow().clone();
        }
        self.destroy();
        *self.arguments.borrow_mut() = copies;
    }
    pub fn flatten(&self, buffer: &mut [u8], size: u32) -> i32 {
        if self.get_flattened_size() > size {
            return 0;
        }
        let mut output = 0usize;
        let mut left = size;

        buffer[output..output + 4].copy_from_slice(&self.string_id.get().0.to_le_bytes());
        output += 4;
        left = left.wrapping_sub(4);

        let mut count: u16 = 0;
        let mut value = self.arguments.borrow().clone();
        while let Some(current) = value {
            count = count.wrapping_add(1);
            value = current.next.borrow().clone();
        }
        buffer[output..output + 2].copy_from_slice(&count.to_le_bytes());
        output += 2;
        left = left.wrapping_sub(2);

        let mut value = self.arguments.borrow().clone();
        while let Some(current) = value {
            let written = current.flatten(&mut buffer[output..], left);
            output += written as usize;
            left = left.wrapping_sub(written);
            value = current.next.borrow().clone();
        }
        size.wrapping_sub(left) as i32
    }
    pub fn unflatten(&self, buffer: &[u8], size: u32) -> i32 {
        self.clear();
        if buffer.is_empty() {
            return 0;
        }
        if size != 0 && FormattedText::flattened_size(buffer, size, 0) < 0 {
            return size as i32;
        }

        let mut input = 0usize;
        self.string_id.set(StringId(read_u32(buffer, input)));
        input += 4;
        let count = read_u16(buffer, input);
        input += 2;

        let mut link: Option<Rc<FormattedTextArgument>> = None;
        for _ in 0..count {
            let mut read = 0;
            let argument = FormattedTextArgument::new_flattened_size(&buffer[input..], &mut read);
            match &link {
                None => *self.arguments.borrow_mut() = Some(argument.clone()),
                Some(link) => *link.next.borrow_mut() = Some(argument.clone()),
            }
            input += read as usize;
            link = Some(argument);
        }
        input as i32
    }
    fn post_increment(counter: &Cell<u8>) -> u8 {
        let value = counter.get();
        counter.set(value.wrapping_add(1));
        value
    }
}

#[derive(Default)]
pub struct FormattedTextNavigationMarker {
    pub this: Weak<Self>,
    pub system: Cell<SystemId>,
    pub ids_name: Cell<StringId>,
    pub position: Cell<Vector>,
}

impl FormattedTextNavigationMarker {
    pub const SIZE: i32 = 20;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            system: Cell::new(Default::default()),
            ids_name: Cell::new(Default::default()),
            position: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn equal(&self, marker: &Rc<FormattedTextNavigationMarker>) -> bool {
        self.system.get() == marker.system.get()
            && self.ids_name.get() == marker.ids_name.get()
            && self.position.get().equal(marker.position.get(), 0.1)
    }
    pub fn duplicate(&self) -> Rc<FormattedTextNavigationMarker> {
        let copy = FormattedTextNavigationMarker::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<FormattedTextNavigationMarker>) {
        self.system.set(other.system.get());
        self.ids_name.set(other.ids_name.get());
        self.position.set(other.position.get());
    }
}

#[derive(Default)]
pub struct FormattedTextArgument {
    pub this: Weak<Self>,
    pub next: RefCell<Option<Rc<FormattedTextArgument>>>,
    pub number: Cell<u32>,
    pub text: RefCell<Option<Rc<FormattedText>>>,
    pub marker: RefCell<Option<Rc<FormattedTextNavigationMarker>>>,
    pub r#type: Cell<FormattedArgumentType>,
    pub index: Cell<u8>,
}

impl FormattedTextArgument {
    pub fn new_type_number(r#type: FormattedArgumentType, number: u32, index: u8) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(Default::default()),
            number: Cell::new(number),
            text: RefCell::new(Default::default()),
            marker: RefCell::new(Default::default()),
            r#type: Cell::new(r#type),
            index: Cell::new(index),
        })
    }
    pub fn new(text: Rc<FormattedText>, index: u8) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(None),
            number: Cell::new(0),
            text: RefCell::new(Some(text)),
            marker: RefCell::new(None),
            r#type: Cell::new(FormattedArgumentType::Text),
            index: Cell::new(index),
        })
    }
    pub fn new_marker(marker: Rc<FormattedTextNavigationMarker>, index: u8) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(None),
            number: Cell::new(0),
            text: RefCell::new(None),
            marker: RefCell::new(Some(marker)),
            r#type: Cell::new(FormattedArgumentType::NavigationMarker),
            index: Cell::new(index),
        })
    }
    pub fn new_flattened_size(flattened: &[u8], size: &mut i32) -> Rc<Self> {
        let argument = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            next: RefCell::new(None),
            number: Cell::new(0),
            text: RefCell::new(None),
            marker: RefCell::new(None),
            r#type: Cell::new(FormattedArgumentType::default()),
            index: Cell::new(0),
        });
        *size = argument.read_flattened(flattened);
        argument
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_flattened_size(&self) -> u32 {
        let mut size = 3u32;
        match self.r#type.get() {
            FormattedArgumentType::Text => {
                size = size.wrapping_add(self.required_text().get_flattened_size())
            }
            FormattedArgumentType::NavigationMarker => {
                size += FormattedTextNavigationMarker::SIZE as u32
            }
            _ => size += 4,
        }
        size
    }
    pub fn string_id(&self) -> StringId {
        StringId(self.number.get())
    }
    pub fn set_string_id(&self, value: StringId) {
        self.number.set(value.0);
    }
    pub fn required_text(&self) -> Rc<FormattedText> {
        self.text
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The value holds no nested text."))
    }
    pub fn required_marker(&self) -> Rc<FormattedTextNavigationMarker> {
        self.marker
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The value holds no navigation marker."))
    }
    pub fn duplicate(&self) -> Rc<FormattedTextArgument> {
        let copy = FormattedTextArgument::new_type_number(FormattedArgumentType::default(), 0, 0);
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<FormattedTextArgument>) {
        let old_text = self.text.borrow().clone();
        *self.next.borrow_mut() = other.next.borrow().clone();
        self.number.set(other.number.get());
        let text = other
            .text
            .borrow()
            .as_ref()
            .map(|text| FormattedText::duplicate(text));
        *self.text.borrow_mut() = text;
        let marker = other
            .marker
            .borrow()
            .as_ref()
            .map(|marker| FormattedTextNavigationMarker::duplicate(marker));
        *self.marker.borrow_mut() = marker;
        self.r#type.set(other.r#type.get());
        self.index.set(other.index.get());
        if let Some(old_text) = old_text {
            old_text.delete();
        }
    }
    pub fn destruct(&self) {
        let text = self.text.borrow().clone();
        if let Some(text) = text {
            text.delete();
        }
    }
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn equal(&self, other: &Rc<FormattedTextArgument>) -> bool {
        if self.r#type.get() != other.r#type.get() {
            return false;
        }
        match self.r#type.get() {
            FormattedArgumentType::NavigationMarker => {
                self.required_marker().equal(&other.required_marker())
            }
            FormattedArgumentType::Text => self.required_text().equal(&other.required_text()),
            _ => self.number.get() == other.number.get(),
        }
    }
    pub fn flatten(&self, buffer: &mut [u8], size: u32) -> u32 {
        if self.get_flattened_size() > size {
            return 0;
        }
        let output = buffer;
        output[0..2].copy_from_slice(&self.r#type.get().0.to_le_bytes());
        output[2] = self.index.get();
        let mut written = 3u32;
        match self.r#type.get() {
            FormattedArgumentType::Text => {
                written = written.wrapping_add(
                    self.required_text()
                        .flatten(&mut output[3..], size.wrapping_sub(3)) as u32,
                );
            }
            FormattedArgumentType::NavigationMarker => {
                let marker = self.required_marker();
                let position = marker.position.get();
                output[3..7].copy_from_slice(&marker.system.get().value.to_le_bytes());
                output[7..11].copy_from_slice(&marker.ids_name.get().0.to_le_bytes());
                output[11..15].copy_from_slice(&position.x.to_le_bytes());
                output[15..19].copy_from_slice(&position.y.to_le_bytes());
                output[19..23].copy_from_slice(&position.z.to_le_bytes());
                written += FormattedTextNavigationMarker::SIZE as u32;
            }
            _ => {
                output[3..7].copy_from_slice(&self.number.get().to_le_bytes());
                written += 4;
            }
        }
        written
    }
    fn read_flattened(&self, flattened: &[u8]) -> i32 {
        let input = flattened;
        self.r#type.set(FormattedArgumentType(read_u16(input, 0)));
        self.index.set(input[2]);
        match self.r#type.get() {
            FormattedArgumentType::Text => {
                let text = FormattedText::new();
                *self.text.borrow_mut() = Some(text.clone());
                text.unflatten(&input[3..], 0) + 3
            }
            FormattedArgumentType::NavigationMarker => {
                let marker = FormattedTextNavigationMarker::new();
                marker.system.set(SystemId::new(read_u32(input, 3)));
                marker.ids_name.set(StringId(read_u32(input, 7)));
                marker.position.set(Vector {
                    x: read_f32(input, 11),
                    y: read_f32(input, 15),
                    z: read_f32(input, 19),
                });
                *self.marker.borrow_mut() = Some(marker);
                3 + FormattedTextNavigationMarker::SIZE
            }
            _ => {
                self.number.set(read_u32(input, 3));
                3 + 4
            }
        }
    }
}

fn read_u16(buffer: &[u8], offset: usize) -> u16 {
    u16::from_le_bytes([buffer[offset], buffer[offset + 1]])
}

fn read_u32(buffer: &[u8], offset: usize) -> u32 {
    u32::from_le_bytes([
        buffer[offset],
        buffer[offset + 1],
        buffer[offset + 2],
        buffer[offset + 3],
    ])
}

fn read_f32(buffer: &[u8], offset: usize) -> f32 {
    f32::from_bits(read_u32(buffer, offset))
}
