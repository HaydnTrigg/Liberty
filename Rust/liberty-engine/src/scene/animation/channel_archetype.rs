use std::cmp::Ordering;
use std::ops::Deref;

use liberty_files::utf::UtfEntry;
use liberty_platform::Log;

use super::ChannelDataType;
use crate::mathematics::MathConstants;

const VECTOR_STORED: u32 = ChannelDataType::Vector.0;

const QUATERNION_STORED: u32 = ChannelDataType::Quaternion.0;

const VECTOR_NONE: u32 = 0x10;

const QUATERNION_NONE: u32 = 0x20;

const QUATERNION_3S: u32 = 0x40;

const QUATERNION_3S_ANGLE: u32 = 0x80;

const QUATERNION_4S: u32 = 0x100;

const PACKED: u32 =
    VECTOR_NONE | QUATERNION_NONE | QUATERNION_3S | QUATERNION_3S_ANGLE | QUATERNION_4S;

const FRACTION16: f32 = 1.0 / 32767.0;

const HEADER_SIZE: i32 = 12;

const MAXIMUM_FRAME_FLOATS: usize = 7;

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct FrameData {
    values: [f32; MAXIMUM_FRAME_FLOATS],
    length: usize,
}

impl FrameData {
    fn new(bytes: &[u8]) -> FrameData {
        let mut values = [0.0f32; MAXIMUM_FRAME_FLOATS];
        let length = bytes.len() / 4;
        for (index, value) in values.iter_mut().take(length).enumerate() {
            *value = f32::from_le_bytes([
                bytes[index * 4],
                bytes[index * 4 + 1],
                bytes[index * 4 + 2],
                bytes[index * 4 + 3],
            ]);
        }
        FrameData { values, length }
    }
}

impl Deref for FrameData {
    type Target = [f32];

    fn deref(&self) -> &[f32] {
        &self.values[..self.length]
    }
}

#[derive(Clone, Copy, Debug, Default, PartialEq)]
pub struct TimedDataPair {
    pub base_value: FrameData,
    pub next_value: FrameData,
    pub base_time: f32,
    pub next_time: f32,
    pub ratio: f32,
}

#[derive(Clone, Debug, Default)]
pub struct ChannelArchetype {
    frames: u32,
    capture_rate: f32,
    r#type: ChannelDataType,
    data: Vec<u8>,
    frame_size: i32,
    duration: f32,
}

impl ChannelArchetype {
    pub fn new() -> ChannelArchetype {
        ChannelArchetype::default()
    }

    pub fn duration(&self) -> f32 {
        self.duration
    }

    pub fn data_type(&self) -> ChannelDataType {
        self.r#type
    }

    pub fn get_frame_size(data_type: ChannelDataType) -> i32 {
        match data_type {
            ChannelDataType::Float => 4,
            ChannelDataType::Vector => 12,
            ChannelDataType::Quaternion => 16,
            ChannelDataType::VectorAndQuaternion => 12 + 16,
            ChannelDataType::Event => 4,
            _ => 0,
        }
    }

    fn get_file_frame_size(file_type: u32) -> i32 {
        let mut result = Self::get_frame_size(ChannelDataType(file_type & !PACKED));
        if (file_type & QUATERNION_3S) != 0 {
            result += 3 * 2;
        }
        if (file_type & QUATERNION_3S_ANGLE) != 0 {
            result += 3 * 2;
        }
        if (file_type & QUATERNION_4S) != 0 {
            result += 4 * 2;
        }
        result
    }

    pub(crate) fn load(&mut self, directory: &UtfEntry) {
        let mut header = [0u8; HEADER_SIZE as usize];
        let Some(header_file) = directory.file("Header") else {
            return;
        };
        if header_file.read(&mut header, 0) != HEADER_SIZE {
            return;
        }

        self.frames = u32::from_le_bytes([header[0], header[1], header[2], header[3]]);
        self.capture_rate = f32::from_le_bytes([header[4], header[5], header[6], header[7]]);
        let file_type = u32::from_le_bytes([header[8], header[9], header[10], header[11]]);
        self.r#type = ChannelDataType(file_type);

        self.frame_size = Self::get_file_frame_size(file_type);

        if (self.capture_rate as f64) < 0.0 {
            self.frame_size += 4;
        }

        let Some(frames_file) = directory.file("Frames") else {
            return;
        };

        let size = frames_file.size();

        if self.r#type != ChannelDataType::Event
            && size as u64 != (self.frame_size as i64 as u64).wrapping_mul(self.frames as u64)
        {
            return;
        }

        self.data = Vec::new();

        let mut raw = vec![0u8; size as usize];
        let read = frames_file.read(&mut raw, 0) as i64 == size as i64;

        let packed = (file_type & PACKED) != 0;
        if !packed {
            self.data = raw;
            if !read {
                return;
            }
        } else if !read || !self.unpack(&raw, file_type) {
            return;
        }

        if self.capture_rate < 0.0 {
            self.duration = if self.frames != 0 {
                self.get_frame_time(self.frames - 1)
            } else {
                0.0
            };
        } else {
            self.duration = self.frames.wrapping_sub(1) as f32 * self.capture_rate;
        }
    }

    fn unpack(&mut self, packed: &[u8], file_type: u32) -> bool {
        if (file_type & (ChannelDataType::Float.0 | ChannelDataType::Event.0)) != 0 {
            Log::fatal("Cannot uncompress data other than vectors and quaternions");
            return false;
        }

        let timed = (self.capture_rate as f64) < 0.0;

        let vector_stored = (file_type & VECTOR_STORED) != 0;
        let vector_none = (file_type & VECTOR_NONE) != 0;
        let has_vector = vector_stored || vector_none;

        if vector_stored && vector_none {
            Log::fatal("Inconsistent specification for vector data");
            return false;
        }

        let quaternion_stored = (file_type & QUATERNION_STORED) != 0;
        let quaternion_none = (file_type & QUATERNION_NONE) != 0;
        let quaternion_3s = (file_type & QUATERNION_3S) != 0;
        let quaternion_3s_angle = (file_type & QUATERNION_3S_ANGLE) != 0;
        let quaternion_4s = (file_type & QUATERNION_4S) != 0;
        let has_quaternion = quaternion_stored
            || quaternion_none
            || quaternion_3s
            || quaternion_3s_angle
            || quaternion_4s;

        if quaternion_stored as i32
            + quaternion_none as i32
            + quaternion_3s as i32
            + quaternion_3s_angle as i32
            + quaternion_4s as i32
            > 1
        {
            Log::fatal("Inconsistent specification for quaternion data");
            return false;
        }

        let mut floats: i32 = if timed { 1 } else { 0 };
        if has_vector {
            floats += 3;
        }
        if has_quaternion {
            floats += 4;
        }

        let mut plain = vec![0.0f32; (self.frames as i64 * floats as i64) as usize];

        self.r#type = if has_vector && has_quaternion {
            ChannelDataType::VectorAndQuaternion
        } else if has_vector {
            ChannelDataType::Vector
        } else {
            ChannelDataType::Quaternion
        };

        self.frame_size = Self::get_frame_size(self.r#type);
        if timed {
            self.frame_size += 4;
        }

        let mut source = 0usize;
        let mut destination = 0usize;

        for _ in 0..self.frames {
            if timed {
                plain[destination] = next_float(packed, &mut source);
                destination += 1;
            }

            if vector_stored {
                for _ in 0..3 {
                    plain[destination] = next_float(packed, &mut source);
                    destination += 1;
                }
            } else if vector_none {
                for _ in 0..3 {
                    plain[destination] = 0.0;
                    destination += 1;
                }
            }

            let quaternion: Option<[f32; 4]> = if quaternion_stored {
                let w = next_float(packed, &mut source);
                let x = next_float(packed, &mut source);
                let y = next_float(packed, &mut source);
                let z = next_float(packed, &mut source);
                Some([w, x, y, z])
            } else if quaternion_none {
                Some([1.0, 0.0, 0.0, 0.0])
            } else if quaternion_3s {
                let x = next_fraction(packed, &mut source);
                let y = next_fraction(packed, &mut source);
                let z = next_fraction(packed, &mut source);

                let mut w = 0.0f32;
                let length_squared = z * z + y * y + x * x;

                if length_squared < 1.0 {
                    w = ((1.0 - length_squared) as f64).sqrt() as f32;
                }

                Some([w, x, y, z])
            } else if quaternion_3s_angle {
                let mut x = next_fraction(packed, &mut source);
                let mut y = next_fraction(packed, &mut source);
                let mut z = next_fraction(packed, &mut source);

                let w;
                let mut length = z * z + y * y + x * x;

                if length > 0.0 {
                    length = (length as f64).sqrt() as f32;

                    let sine = ((MathConstants::PI * length) as f64 * 0.5).sin() as f32;
                    let scale = sine / length;

                    w = (1.0 - (sine * sine) as f64).sqrt() as f32;

                    x *= scale;
                    y *= scale;
                    z *= scale;
                } else {
                    w = 1.0;
                }

                Some([w, x, y, z])
            } else if quaternion_4s {
                let w = next_fraction(packed, &mut source);
                let x = next_fraction(packed, &mut source);
                let y = next_fraction(packed, &mut source);
                let z = next_fraction(packed, &mut source);

                let scale = (3.0 - (z * z + y * y + x * x + w * w)) * 0.5;

                Some([scale * w, scale * x, scale * y, scale * z])
            } else {
                None
            };

            if let Some(quaternion) = quaternion {
                for value in quaternion {
                    plain[destination] = value;
                    destination += 1;
                }
            }
        }

        self.data = bytemuck::cast_slice(&plain).to_vec();
        true
    }

    fn get_frame_time(&self, frame: u32) -> f32 {
        if self.capture_rate >= 0.0 {
            return frame as f32 * self.capture_rate;
        }
        let offset = (self.frame_size as i64 * frame as i64) as i32 as usize;
        let bytes = &self.data[offset..];
        f32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]])
    }

    fn get_frame_data(&self, frame: u32) -> FrameData {
        let offset = ((self.frame_size as i64 * frame as i64) as i32).wrapping_add(
            if (self.capture_rate as f64) < 0.0 {
                4
            } else {
                0
            },
        );
        let length = Self::get_frame_size(self.r#type) as usize;
        let start = offset as usize;
        FrameData::new(&self.data[start..start + length])
    }

    fn find_frame(&self, time: f32) -> u32 {
        if self.capture_rate > 0.0 {
            let last = self.frames.wrapping_sub(1);
            let next = ((time / self.capture_rate) as u32).wrapping_add(1);
            return if next < last { next } else { last };
        }

        let mut low = 0u32;
        let mut high = self.frames.wrapping_sub(1);
        let mut middle = high / 2;

        while low < high {
            if self.get_frame_time(middle) <= time {
                low = middle + 1;
            } else {
                high = middle;
            }

            middle = (low + high) / 2;
        }
        middle
    }

    pub fn get_data_pair(&self, time: f32) -> Option<(FrameData, FrameData, f32)> {
        self.get_timed_data_pair(time)
            .map(|pair| (pair.base_value, pair.next_value, pair.ratio))
    }

    pub fn get_timed_data_pair(&self, time: f32) -> Option<TimedDataPair> {
        if !((time as f64) >= 0.0 && time <= self.duration) {
            return None;
        }

        let frame = self.find_frame(time);

        let frame_time = self.get_frame_time(frame);

        let mut pair = TimedDataPair::default();
        if frame_time.partial_cmp(&time) != Some(Ordering::Greater) {
            pair.base_value = self.get_frame_data(frame);
            pair.next_value = pair.base_value;
            pair.base_time = frame_time;
            pair.next_time = frame_time;
            pair.ratio = 0.0;
        } else {
            pair.base_time = self.get_frame_time(frame.wrapping_sub(1));
            pair.next_time = frame_time;

            pair.ratio = (time - pair.base_time) / (frame_time - pair.base_time);

            pair.base_value = self.get_frame_data(frame.wrapping_sub(1));
            pair.next_value = self.get_frame_data(frame);
        }
        Some(pair)
    }

    pub fn get_data_at_extreme(&self, end: bool) -> Option<FrameData> {
        let position = if end {
            (self.frames as i32).wrapping_sub(1)
        } else {
            0
        };
        if position < 0 {
            return None;
        }
        Some(self.get_frame_data(position as u32))
    }
}

fn next_float(packed: &[u8], source: &mut usize) -> f32 {
    let bytes = &packed[*source..];
    let value = f32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]]);
    *source += 4;
    value
}

fn next_fraction(packed: &[u8], source: &mut usize) -> f32 {
    let bytes = &packed[*source..];
    let value = i16::from_le_bytes([bytes[0], bytes[1]]);
    *source += 2;
    value as f32 * FRACTION16
}
