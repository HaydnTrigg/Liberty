use crate::common::ResourceStrings;
use crate::screens::NeuroNetInventoryBase;
use liberty_game::common::BaseId;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedStringIds;
use liberty_game::common::FormattedText;
use liberty_game::common::GoodId;
use liberty_game::common::GoodList;
use liberty_game::common::Reputation;
use liberty_game::common::ReputationGroupId;
use liberty_game::common::ReputationVibe;
use liberty_game::common::StringId;
use liberty_game::common::SystemId;
use liberty_game::common::Universe;
use liberty_platform::Log;
use std::rc::Rc;

pub struct FormattedStringExtensions;

impl FormattedStringExtensions {
    pub fn append_reputation_name(
        reputation: i32,
        characters: &mut [u16],
        position: &mut i32,
        end: i32,
    ) {
        let first = FormattedText::new();
        let last = FormattedText::new();
        let mut name: Option<String> = None;
        ReputationVibe::get_name(reputation, &first, &last, &mut name);

        let mut buffer = String::new();
        let name = match name {
            Some(name) if !name.is_empty() => name,
            _ => {
                last.format(&mut buffer, 24);
                ReputationVibe::set_name(reputation, &first, &last, Some(&buffer));
                buffer
            }
        };

        let units: Vec<u16> = name.encode_utf16().collect();
        let room = (end - *position - 1) as u32;
        let length = if room < units.len() as u32 {
            room
        } else {
            units.len() as u32
        } as usize;
        let start = *position as usize;
        characters[start..start + length].copy_from_slice(&units[..length]);
        *position += length as i32;
        characters[*position as usize] = 0;
    }
}

pub trait FormattedStringExtensionsTrait {
    fn format(&self, buffer: &mut String, count: i32) -> i32;
}

impl FormattedStringExtensionsTrait for Rc<FormattedText> {
    fn format(&self, buffer: &mut String, count: i32) -> i32 {
        let start = 0i32;
        let end = count;
        if end == start {
            return 0;
        }

        let mut characters = vec![0u16; count as usize];
        let mut position = start;
        characters[position as usize] = 0;
        *buffer = String::new();
        if self.string_id.get() == StringId::None {
            return 0;
        }

        let format: Vec<u16> = ResourceStrings::load(self.string_id.get(), 4096)
            .encode_utf16()
            .collect();

        let mut format_index = 0usize;
        let mut after_percent = false;
        let mut too_long = true;
        while position < end {
            if format_index == format.len() {
                too_long = false;
                break;
            }

            let value_type = format[format_index];
            format_index += 1;
            if value_type == u16::from(b'%') {
                after_percent = true;
                continue;
            }

            if !after_percent {
                characters[position as usize] = value_type;
                position += 1;
                if position == end {
                    too_long = false;
                    break;
                }

                characters[position as usize] = 0;
                continue;
            }

            after_percent = false;
            let mut index_number = 0i64;
            while format_index < format.len() && is_ascii_digit(format[format_index]) {
                index_number = (index_number * 10 + i64::from(format[format_index])
                    - i64::from(b'0'))
                .min(i64::from(i32::MAX));
                format_index += 1;
            }

            let index = index_number as u8;

            let mut variant = -1i32;
            if format_index + 1 < format.len()
                && format[format_index] == u16::from(b'v')
                && is_ascii_digit(format[format_index + 1])
            {
                variant = i32::from(format[format_index + 1]) - i32::from(b'0');
                format_index += 2;
            }

            let argument_type = FormattedArgumentType(value_type);
            let Some(format_value) = self.find_argument(index, argument_type) else {
                continue;
            };

            let value = format_value.number.get();
            match argument_type {
                FormattedArgumentType::String => {
                    if format_value.string_id() != FormattedStringIds::IDS_NONE {
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            format_value.string_id(),
                        );
                    }
                }
                FormattedArgumentType::Int => {
                    let mut number = String::new();
                    NeuroNetInventoryBase::format_number(
                        &mut number,
                        value as i32,
                        FormattedStringIds::IDS_NUMBER_PREFIX,
                    );
                    let units: Vec<u16> = number.encode_utf16().collect();
                    let length = units.len() as i32;
                    if position + length < end {
                        let at = position as usize;
                        characters[at..at + units.len()].copy_from_slice(&units);
                        characters[at + units.len()] = 0;
                        position += length;
                    }
                }
                FormattedArgumentType::System => {
                    if let Some(system) = Universe::get_system(SystemId::new(value)) {
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            system.get_name(),
                        );
                    }
                }
                FormattedArgumentType::Base => {
                    if let Some(base) = Universe::get_base(BaseId::new(value)) {
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            base.get_name(),
                        );
                    }
                }
                FormattedArgumentType::ReputationInstance => {
                    FormattedStringExtensions::append_reputation_name(
                        value as i32,
                        &mut characters,
                        &mut position,
                        end,
                    );
                }
                FormattedArgumentType::ReputationGroup => {
                    let id = Reputation::get_name(ReputationGroupId::new(value));
                    if id != StringId::Invalid {
                        let offset = id.0.wrapping_sub(FormattedStringIds::IDS_FACTION_FIRST.0);
                        if variant < 0 {
                            ResourceStrings::append(&mut characters, &mut position, end, id);
                        } else if offset < FormattedStringIds::FACTION_COUNT {
                            let variant_id = FormattedStringIds::IDS_FACTION_VARIANTS
                                .0
                                .wrapping_add(
                                    FormattedStringIds::FACTION_COUNT.wrapping_mul(variant as u32),
                                )
                                .wrapping_add(offset);
                            ResourceStrings::append(
                                &mut characters,
                                &mut position,
                                end,
                                StringId(variant_id),
                            );
                        }
                    }
                }
                FormattedArgumentType::Good => {
                    if let Some(good) = GoodList::find_by_id(GoodId::new(value)) {
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            good.ids_name.get(),
                        );
                    }
                }
                FormattedArgumentType::NavigationMarker => {
                    let marker = format_value.marker.borrow().clone();
                    if let Some(marker) = marker {
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            marker.ids_name.get(),
                        );
                    }
                }
                FormattedArgumentType::Zone => {
                    if let Some(zone) = Universe::get_zone(value) {
                        let name = zone.get_name();
                        let offset = name.0.wrapping_sub(FormattedStringIds::IDS_ZONE_FIRST.0);
                        if variant < 0 {
                            ResourceStrings::append(&mut characters, &mut position, end, name);
                        } else if offset < FormattedStringIds::ZONE_COUNT {
                            let variant_id = FormattedStringIds::IDS_ZONE_VARIANTS
                                .0
                                .wrapping_add((200 * variant) as u32)
                                .wrapping_add(offset);
                            ResourceStrings::append(
                                &mut characters,
                                &mut position,
                                end,
                                StringId(variant_id),
                            );
                        }
                    } else if value < FormattedStringIds::MAP_GRID_CELLS {
                        let grid_letter = StringId(
                            FormattedStringIds::IDS_GRID_LETTERS
                                .0
                                .wrapping_add((value >> 3) & 7),
                        );
                        let grid_digit =
                            StringId(FormattedStringIds::IDS_DIGITS.0.wrapping_add(value & 7));
                        let sector = if variant < 0 {
                            FormattedStringIds::IDS_SECTOR
                        } else {
                            StringId(
                                FormattedStringIds::IDS_SECTOR_VARIANTS
                                    .0
                                    .wrapping_add((200 * variant) as u32),
                            )
                        };
                        ResourceStrings::append(&mut characters, &mut position, end, sector);
                        ResourceStrings::append(
                            &mut characters,
                            &mut position,
                            end,
                            FormattedStringIds::IDS_SPACE,
                        );
                        ResourceStrings::append(&mut characters, &mut position, end, grid_digit);
                        ResourceStrings::append(&mut characters, &mut position, end, grid_letter);
                    }
                }
                FormattedArgumentType::Text => {
                    let nested = format_value.text.borrow().clone();
                    if let Some(nested) = nested {
                        let mut text = String::new();
                        let written = nested.format(&mut text, end - position);
                        let at = position as usize;
                        characters[at..at + written as usize + 1].fill(0);
                        let units: Vec<u16> = text.encode_utf16().collect();
                        characters[at..at + units.len()].copy_from_slice(&units);
                        position += written;
                    }
                }
                FormattedArgumentType::Installation => {
                    if value < FormattedStringIds::DESCRIPTION_COUNT {
                        let variant_index = if variant > 0 { variant } else { 0 };
                        let id = FormattedStringIds::DESCRIPTION_COUNT
                            .wrapping_mul(variant_index as u32)
                            .wrapping_add(value)
                            .wrapping_add(FormattedStringIds::IDS_INSTALLATIONS.0);
                        ResourceStrings::append(&mut characters, &mut position, end, StringId(id));
                    }
                }
                FormattedArgumentType::Loot if value < FormattedStringIds::DESCRIPTION_COUNT => {
                    let variant_index = if variant > 0 { variant } else { 0 };
                    let id = FormattedStringIds::DESCRIPTION_COUNT
                        .wrapping_mul(variant_index as u32)
                        .wrapping_add(value)
                        .wrapping_add(FormattedStringIds::IDS_LOOT.0);
                    ResourceStrings::append(&mut characters, &mut position, end, StringId(id));
                }
                _ => {}
            }
        }

        if too_long {
            let text = String::from_utf16_lossy(&characters[..position as usize]);
            Log::warning(&format!(
                "FormattedStringExtensions.Format: string {} ({text}) was too long, please shorten",
                self.string_id.get().0
            ));
        }

        if position >= end {
            position = end - 1;
        }

        *buffer = String::from_utf16_lossy(&characters[..position as usize]);
        position - start
    }
}

fn is_ascii_digit(unit: u16) -> bool {
    (u16::from(b'0')..=u16::from(b'9')).contains(&unit)
}
