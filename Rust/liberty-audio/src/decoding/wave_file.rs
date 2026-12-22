use liberty_platform::Log;

use crate::interop::WaveFormatEx;
use crate::{AudioStatistics, SourcePcm};

const PCM_WAVE_FORMAT_SIZE: i32 = 16;
const WAVE_FORMAT_EX_SIZE: i32 = 18;
const FORM_TYPE_OFFSET: i32 = 8;
const RIFF_HEADER_SIZE: i32 = 12;
const CHUNK_SIZE_OFFSET: i32 = 4;
const CHUNK_HEADER_SIZE: i32 = 8;
const CHANNELS_OFFSET: usize = 2;
const SAMPLES_PER_SECOND_OFFSET: usize = 4;
const BITS_PER_SAMPLE_OFFSET: usize = 14;
const EXTRA_SIZE_OFFSET: usize = 16;

#[derive(Clone, Debug)]
pub(crate) struct WaveFile {
    pub format_tag: i32,
    pub channels: i32,
    pub samples_per_second: i32,
    pub bits_per_sample: i32,
    pub data_offset: i32,
    pub data_length: i32,
    pub fact_samples: Option<i32>,
    pub trim_samples: Option<i32>,
}

impl WaveFile {
    pub const PCM_FORMAT: i32 = WaveFormatEx::PCM as i32;

    pub const MP3_FORMAT: i32 = 0x55;

    pub fn data<'a>(&self, file: &'a [u8]) -> &'a [u8] {
        &file[self.data_offset as usize..(self.data_offset + self.data_length) as usize]
    }

    pub fn open(file: &[u8], name: &str) -> Option<WaveFile> {
        let Some(wave) = WaveFile::parse(file) else {
            return WaveFile::failed(name, "not a wave file");
        };
        if wave.format_tag != WaveFile::PCM_FORMAT && wave.format_tag != WaveFile::MP3_FORMAT {
            return WaveFile::failed(
                name,
                &format!(
                    "format 0x{:X} is not PCM or MPEG Layer III",
                    wave.format_tag
                ),
            );
        }
        if wave.channels < 1
            || wave.channels > SourcePcm::MAX_CHANNELS
            || wave.samples_per_second <= 0
        {
            return WaveFile::failed(
                name,
                &format!(
                    "{} channels at {} Hz",
                    wave.channels, wave.samples_per_second
                ),
            );
        }
        Some(wave)
    }

    pub fn failed(name: &str, reason: &str) -> Option<WaveFile> {
        Log::warning(&format!("Couldn't read wave file <{name}>: {reason}."));
        AudioStatistics::add_decode_failure();
        None
    }

    fn parse(file: &[u8]) -> Option<WaveFile> {
        let length = file.len() as i32;
        if length < RIFF_HEADER_SIZE
            || !WaveFile::is_id(file, 0, b"RIFF")
            || !WaveFile::is_id(file, FORM_TYPE_OFFSET, b"WAVE")
        {
            return None;
        }

        let mut format_offset = -1;
        let mut data_offset = -1;
        let mut fact_offset = -1;
        let mut trim_offset = -1;
        let mut offset = RIFF_HEADER_SIZE;
        while length - offset >= CHUNK_HEADER_SIZE {
            if WaveFile::is_id(file, offset, b"fmt ") {
                format_offset = offset;
            } else if WaveFile::is_id(file, offset, b"data") {
                data_offset = offset;
            } else if WaveFile::is_id(file, offset, b"fact") {
                fact_offset = offset;
            } else if WaveFile::is_id(file, offset, b"trim") {
                trim_offset = offset;
            }

            let size = read_u32(file, offset + CHUNK_SIZE_OFFSET);
            if size >= (length - offset - CHUNK_HEADER_SIZE) as u32 {
                break;
            }
            offset += CHUNK_HEADER_SIZE + size as i32 + (size & 1) as i32;
        }
        if format_offset < 0 || data_offset < 0 {
            return None;
        }

        let format_chunk = WaveFile::chunk(file, format_offset);
        if (format_chunk.len() as i32) < PCM_WAVE_FORMAT_SIZE {
            return None;
        }
        let format_tag = u16::from_le_bytes([format_chunk[0], format_chunk[1]]) as i32;
        if format_tag != WaveFile::PCM_FORMAT
            && ((format_chunk.len() as i32) < WAVE_FORMAT_EX_SIZE
                || (format_chunk.len() as i32)
                    < WAVE_FORMAT_EX_SIZE
                        + u16::from_le_bytes([
                            format_chunk[EXTRA_SIZE_OFFSET],
                            format_chunk[EXTRA_SIZE_OFFSET + 1],
                        ]) as i32)
        {
            return None;
        }
        let mut fact_samples = None;
        if fact_offset >= 0 && WaveFile::chunk(file, fact_offset).len() >= size_of::<i32>() {
            fact_samples = Some(read_i32(WaveFile::chunk(file, fact_offset), 0));
        }
        let mut trim_samples = None;
        if trim_offset >= 0
            && read_u32(file, trim_offset + CHUNK_SIZE_OFFSET) == size_of::<i32>() as u32
            && WaveFile::chunk(file, trim_offset).len() == size_of::<i32>()
        {
            trim_samples = Some(read_i32(WaveFile::chunk(file, trim_offset), 0));
        }

        Some(WaveFile {
            format_tag,
            channels: u16::from_le_bytes([
                format_chunk[CHANNELS_OFFSET],
                format_chunk[CHANNELS_OFFSET + 1],
            ]) as i32,
            samples_per_second: read_i32(format_chunk, SAMPLES_PER_SECOND_OFFSET as i32),
            bits_per_sample: u16::from_le_bytes([
                format_chunk[BITS_PER_SAMPLE_OFFSET],
                format_chunk[BITS_PER_SAMPLE_OFFSET + 1],
            ]) as i32,
            data_offset: data_offset + CHUNK_HEADER_SIZE,
            data_length: WaveFile::chunk(file, data_offset).len() as i32,
            fact_samples,
            trim_samples,
        })
    }

    fn is_id(file: &[u8], offset: i32, id: &[u8; 4]) -> bool {
        let offset = offset as usize;
        file[offset] == id[0]
            && file[offset + 1] == id[1]
            && file[offset + 2] == id[2]
            && file[offset + 3] == id[3]
    }

    fn chunk(file: &[u8], offset: i32) -> &[u8] {
        let size = read_u32(file, offset + CHUNK_SIZE_OFFSET);
        let available = file.len() as i32 - offset - CHUNK_HEADER_SIZE;
        let start = (offset + CHUNK_HEADER_SIZE) as usize;
        let count = if size < available as u32 {
            size as usize
        } else {
            available as usize
        };
        &file[start..start + count]
    }
}

fn read_u32(file: &[u8], offset: i32) -> u32 {
    let offset = offset as usize;
    u32::from_le_bytes([
        file[offset],
        file[offset + 1],
        file[offset + 2],
        file[offset + 3],
    ])
}

fn read_i32(file: &[u8], offset: i32) -> i32 {
    read_u32(file, offset) as i32
}
