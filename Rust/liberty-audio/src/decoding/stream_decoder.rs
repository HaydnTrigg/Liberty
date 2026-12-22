use std::sync::Arc;

use super::mp3_decoder::{FrameInfo, MAX_SAMPLES_PER_FRAME, Mp3Decoder};
use super::wave_file::WaveFile;
use crate::SourcePcm;

pub(crate) struct StreamDecoder {
    file: Arc<[u8]>,
    wave: WaveFile,
    mp3_decoder: Option<Mp3Decoder>,
    frame: Vec<i16>,
    position: i32,
    data_end: i32,
    pending_offset: i32,
    pending_bytes: i32,
    skip_remaining: i32,
    pass_bytes: i64,
    bits_per_sample: i32,
    ended: bool,
}

impl StreamDecoder {
    fn new(file: Arc<[u8]>, wave: WaveFile) -> StreamDecoder {
        let (mp3_decoder, bits_per_sample, data_end) = if wave.format_tag == WaveFile::MP3_FORMAT {
            (
                Some(Mp3Decoder::new()),
                SourcePcm::SAMPLE_BITS,
                wave.data_offset + Mp3Decoder::without_tag(wave.data(&file)).len() as i32,
            )
        } else {
            (
                None,
                wave.bits_per_sample,
                wave.data_offset + wave.data_length,
            )
        };
        let mut decoder = StreamDecoder {
            file,
            wave,
            mp3_decoder,
            frame: vec![0; MAX_SAMPLES_PER_FRAME as usize],
            position: 0,
            data_end,
            pending_offset: 0,
            pending_bytes: 0,
            skip_remaining: 0,
            pass_bytes: 0,
            bits_per_sample,
            ended: false,
        };
        decoder.seek_to_start();
        decoder
    }

    pub fn channels(&self) -> i32 {
        self.wave.channels
    }

    pub fn samples_per_second(&self) -> i32 {
        self.wave.samples_per_second
    }

    pub fn bits_per_sample(&self) -> i32 {
        self.bits_per_sample
    }

    pub fn frame_bytes(&self) -> i32 {
        self.channels() * self.bits_per_sample() / 8
    }

    pub fn ended(&self) -> bool {
        self.ended
    }

    pub fn open(file: Arc<[u8]>, name: &str) -> Option<StreamDecoder> {
        let wave = WaveFile::open(&file, name)?;
        Some(StreamDecoder::new(file, wave))
    }

    pub fn read(&mut self, destination: &mut [u8]) -> i32 {
        self.ended = false;
        let limit: i64 = match self.wave.fact_samples {
            Some(samples) => samples as u32 as i64 * self.frame_bytes() as i64,
            None => i64::MAX,
        };
        let length = destination.len() as i32;
        let mut total = 0;
        while total < length {
            if self.pass_bytes >= limit {
                self.ended = true;
                break;
            }

            let mut bytes_read = self.read_decoded(&mut destination[total as usize..]);
            if self.skip_remaining > 0 {
                let skip = bytes_read.min(self.skip_remaining);
                let start = total as usize;
                destination.copy_within(start + skip as usize..start + bytes_read as usize, start);
                bytes_read -= skip;
                self.skip_remaining -= skip;
            }
            if bytes_read as i64 > limit - self.pass_bytes {
                bytes_read = (limit - self.pass_bytes) as i32;
            }
            self.pass_bytes += bytes_read as i64;
            total += bytes_read;
            if self.ended || self.pass_bytes >= limit {
                self.ended = true;
                break;
            }
        }
        total
    }

    pub fn seek_to_start(&mut self) {
        self.position = self.wave.data_offset;
        self.pending_offset = 0;
        self.pending_bytes = 0;
        self.pass_bytes = 0;
        self.skip_remaining = 0;
        if let Some(decoder) = &mut self.mp3_decoder {
            decoder.reset();
            self.skip_remaining = self.wave.trim_samples.unwrap_or(0)
                * (self.wave.channels * self.bits_per_sample / 8);
        }
    }

    fn read_decoded(&mut self, destination: &mut [u8]) -> i32 {
        let length = destination.len() as i32;
        let channels = self.channels();
        let Some(decoder) = &mut self.mp3_decoder else {
            let count = length.min(self.data_end - self.position);
            let start = self.position as usize;
            destination[..count as usize]
                .copy_from_slice(&self.file[start..start + count as usize]);
            self.position += count;
            self.ended = self.position >= self.data_end;
            return count;
        };

        let mut produced = 0;
        while produced < length {
            if self.pending_bytes > 0 {
                let count = (length - produced).min(self.pending_bytes);
                let offset = self.pending_offset as usize;
                for index in 0..count as usize {
                    let byte = offset + index;
                    destination[produced as usize + index] =
                        self.frame[byte / 2].to_le_bytes()[byte % 2];
                }
                self.pending_offset += count;
                self.pending_bytes -= count;
                produced += count;
                continue;
            }
            if self.position >= self.data_end {
                self.ended = true;
                break;
            }
            let mut info = FrameInfo::default();
            let samples = decoder.decode_frame(
                &self.file[self.position as usize..self.data_end as usize],
                &mut self.frame,
                &mut info,
            );
            if info.frame_bytes == 0 {
                self.position = self.data_end;
                continue;
            }
            self.position += info.frame_bytes;
            if samples != 0 && info.channels == channels {
                self.pending_offset = 0;
                self.pending_bytes = samples * channels * size_of::<i16>() as i32;
            }
        }
        produced
    }
}
