use super::mp3_tables;

pub(crate) const MAX_SAMPLES_PER_FRAME: i32 = 1152 * 2;

const MAX_FREE_FORMAT_FRAME_SIZE: i32 = 2304;
const MAX_FRAME_SYNC_MATCHES: i32 = 10;
const MAX_L3_FRAME_PAYLOAD_BYTES: i32 = MAX_FREE_FORMAT_FRAME_SIZE;
const MAX_BIT_RESERVOIR_BYTES: i32 = 511;
const SHORT_BLOCK_TYPE: i32 = 2;
const STOP_BLOCK_TYPE: i32 = 3;
const HEADER_SIZE: i32 = 4;

const MAX_SCALE_FACTOR_INDEX: i32 = 44;

const MAIN_DATA_SLACK: i32 = 2048;

#[derive(Clone, Copy, Default)]
pub(crate) struct FrameInfo {
    pub frame_bytes: i32,
    pub channels: i32,
    pub sample_rate: i32,
    pub layer: i32,
}

pub(crate) struct Mp3Decoder {
    mdct_overlap: [[f32; 9 * 32]; 2],
    qmf_state: Vec<f32>,
    reservoir: i32,
    free_format_bytes: i32,
    header: [u8; HEADER_SIZE as usize],
    reservoir_buffer: [u8; MAX_BIT_RESERVOIR_BYTES as usize],
    main_bits: BitReader,
    main_data: Vec<u8>,
    granules: [GranuleInfo; 4],
    granule_buffer: Vec<f32>,
    scale_factors: [f32; 40],
    synthesis: Vec<f32>,
    intensity_positions: [[u8; 39]; 2],
    scale_factor_sizes: [u8; 4],
    scale_factor_indices: [u8; 40],
    last_right_band_with_values: [i32; 3],
}

impl Mp3Decoder {
    pub fn new() -> Mp3Decoder {
        Mp3Decoder {
            mdct_overlap: [[0.0; 9 * 32]; 2],
            qmf_state: vec![0.0; 15 * 2 * 32],
            reservoir: 0,
            free_format_bytes: 0,
            header: [0; HEADER_SIZE as usize],
            reservoir_buffer: [0; MAX_BIT_RESERVOIR_BYTES as usize],
            main_bits: BitReader::default(),
            main_data: vec![
                0;
                (MAX_BIT_RESERVOIR_BYTES + MAX_L3_FRAME_PAYLOAD_BYTES + MAIN_DATA_SLACK)
                    as usize
            ],
            granules: [GranuleInfo::new(); 4],
            granule_buffer: vec![0.0; 2 * 576],
            scale_factors: [0.0; 40],
            synthesis: vec![0.0; (18 + 15) * 2 * 32],
            intensity_positions: [[0; 39]; 2],
            scale_factor_sizes: [0; 4],
            scale_factor_indices: [0; 40],
            last_right_band_with_values: [0; 3],
        }
    }

    pub fn reset(&mut self) {
        self.header[0] = 0;
    }

    pub fn decode_all(data: &[u8], channels: &mut i32, sample_rate: &mut i32) -> Option<Vec<i16>> {
        let mut data = Mp3Decoder::without_tag(data);
        let mut decoder = Mp3Decoder::new();
        let mut output: Vec<i16> = Vec::with_capacity(data.len() * 12);
        let mut frame = vec![0i16; MAX_SAMPLES_PER_FRAME as usize];
        *channels = 0;
        *sample_rate = 0;
        while !data.is_empty() {
            let mut info = FrameInfo::default();
            let samples = decoder.decode_frame(data, &mut frame, &mut info);
            if info.frame_bytes == 0 {
                break;
            }
            data = &data[info.frame_bytes as usize..];
            if samples == 0 {
                continue;
            }
            if *channels == 0 {
                *channels = info.channels;
                *sample_rate = info.sample_rate;
            }
            if info.channels == *channels {
                output.extend_from_slice(&frame[..(samples * *channels) as usize]);
            }
        }
        if *channels == 0 { None } else { Some(output) }
    }

    pub fn without_tag(data: &[u8]) -> &[u8] {
        let length = data.len();
        if length >= 128
            && data[length - 128] == b'T'
            && data[length - 127] == b'A'
            && data[length - 126] == b'G'
        {
            &data[..length - 128]
        } else {
            data
        }
    }

    pub fn decode_frame(&mut self, mp3: &[u8], pcm: &mut [i16], info: &mut FrameInfo) -> i32 {
        *info = FrameInfo::default();
        let mut offset = 0;
        let mut frame_size = 0;
        self.intensity_positions[0].fill(0);
        self.intensity_positions[1].fill(0);
        let length = mp3.len() as i32;

        if length > 4 && self.header[0] == 0xFF && header::compare(&self.header, mp3) {
            frame_size = header::frame_bytes(mp3, self.free_format_bytes) + header::padding(mp3);
            if frame_size != length
                && (frame_size + HEADER_SIZE > length
                    || !header::compare(mp3, &mp3[frame_size as usize..]))
            {
                frame_size = 0;
            }
        }
        if frame_size == 0 {
            self.reset_state();
            offset = Mp3Decoder::find_frame(mp3, &mut self.free_format_bytes, &mut frame_size);
            if frame_size == 0 || offset + frame_size > length {
                info.frame_bytes = offset;
                return 0;
            }
        }

        let frame_header = &mp3[offset as usize..(offset + HEADER_SIZE) as usize];
        self.header.copy_from_slice(frame_header);
        info.frame_bytes = offset + frame_size;
        info.channels = if header::is_mono(&self.header) { 1 } else { 2 };
        info.sample_rate = header::sample_rate(&self.header);
        info.layer = 4 - header::layer(&self.header);
        if info.layer != 3 {
            return 0;
        }

        let frame: Vec<u8> =
            mp3[(offset + HEADER_SIZE) as usize..(offset + frame_size) as usize].to_vec();
        let mut frame_bits = BitReader::new(frame.len() as i32);
        if header::has_crc(&self.header) {
            frame_bits.get_bits(&frame, 16);
        }

        let main_data_begin = self.read_side_info(&mut frame_bits, &frame);
        if main_data_begin < 0 || frame_bits.position > frame_bits.limit {
            self.reset();
            return 0;
        }
        let success = self.restore_reservoir(&frame_bits, &frame, main_data_begin);
        if success {
            let granule_count = if header::is_mpeg1(&self.header) { 2 } else { 1 };
            for granule in 0..granule_count {
                self.granule_buffer.fill(0.0);
                self.decode_granule(granule * info.channels, info.channels);
                self.synthesize_granule(
                    info.channels,
                    &mut pcm[(granule * 576 * info.channels) as usize..],
                );
            }
        }
        self.save_reservoir();
        if success {
            header::frame_samples(&self.header)
        } else {
            0
        }
    }

    fn reset_state(&mut self) {
        self.mdct_overlap[0].fill(0.0);
        self.mdct_overlap[1].fill(0.0);
        self.qmf_state.fill(0.0);
        self.reservoir = 0;
        self.free_format_bytes = 0;
        self.header.fill(0);
        self.reservoir_buffer.fill(0);
    }

    fn find_frame(mp3: &[u8], free_format: &mut i32, frame_bytes_out: &mut i32) -> i32 {
        let length = mp3.len() as i32;
        let mut index = 0;
        while index < length - HEADER_SIZE {
            let candidate = &mp3[index as usize..];
            if !header::is_valid(candidate) {
                index += 1;
                continue;
            }
            let mut frame_bytes = header::frame_bytes(candidate, *free_format);
            let mut frame_and_padding = frame_bytes + header::padding(candidate);

            let mut distance = HEADER_SIZE;
            while frame_bytes == 0
                && distance < MAX_FREE_FORMAT_FRAME_SIZE
                && index + 2 * distance < length - HEADER_SIZE
            {
                if header::compare(candidate, &candidate[distance as usize..]) {
                    let size = distance - header::padding(candidate);
                    let next_size = size + header::padding(&candidate[distance as usize..]);
                    if index + distance + next_size + HEADER_SIZE > length
                        || !header::compare(
                            candidate,
                            &candidate[(distance + next_size) as usize..],
                        )
                    {
                        distance += 1;
                        continue;
                    }
                    frame_and_padding = distance;
                    frame_bytes = size;
                    *free_format = size;
                }
                distance += 1;
            }
            if (frame_bytes != 0
                && index + frame_and_padding <= length
                && Mp3Decoder::match_frame(candidate, frame_bytes))
                || (index == 0 && frame_and_padding == length)
            {
                *frame_bytes_out = frame_and_padding;
                return index;
            }
            *free_format = 0;
            index += 1;
        }
        *frame_bytes_out = 0;
        length
    }

    fn match_frame(frame: &[u8], frame_bytes: i32) -> bool {
        let length = frame.len() as i32;
        let mut index = 0;
        for matches in 0..MAX_FRAME_SYNC_MATCHES {
            index += header::frame_bytes(&frame[index as usize..], frame_bytes)
                + header::padding(&frame[index as usize..]);
            if index + HEADER_SIZE > length {
                return matches > 0;
            }
            if header::is_null_or_tag(&frame[index as usize..]) {
                return matches > 0;
            }
            if !header::compare(frame, &frame[index as usize..]) {
                return false;
            }
        }
        true
    }

    fn read_side_info(&mut self, bits: &mut BitReader, buffer: &[u8]) -> i32 {
        let header = self.header;
        let mut scale_factor_selection: u32 = 0;
        let main_data_begin: i32;
        let mut part23_sum = 0;
        let mut granule_count = if header::is_mono(&header) { 1 } else { 2 };
        let mut sample_rate_index = header::combined_sample_rate_index(&header);
        sample_rate_index -= if sample_rate_index != 0 { 1 } else { 0 };
        let mpeg1 = header::is_mpeg1(&header);

        if mpeg1 {
            granule_count *= 2;
            main_data_begin = bits.get_bits(buffer, 9) as i32;
            scale_factor_selection = bits.get_bits(buffer, 7 + granule_count);
        } else {
            main_data_begin = (bits.get_bits(buffer, 8 + granule_count) >> granule_count) as i32;
        }

        let mut granule_index = 0;
        loop {
            let granule = &mut self.granules[granule_index];
            granule_index += 1;
            if header::is_mono(&header) {
                scale_factor_selection <<= 4;
            }
            granule.part23_length = bits.get_bits(buffer, 12) as i32;
            part23_sum += granule.part23_length;
            granule.big_values = bits.get_bits(buffer, 9) as i32;
            if granule.big_values > 288 {
                return -1;
            }
            granule.global_gain = bits.get_bits(buffer, 8) as i32;
            granule.scale_factor_compress = bits.get_bits(buffer, if mpeg1 { 4 } else { 9 }) as i32;
            granule.bands = &mp3_tables::SCALE_FACTOR_BANDS_LONG;
            granule.bands_offset = sample_rate_index * 23;
            granule.long_band_count = 22;
            granule.short_band_count = 0;
            let mut tables: u32;
            if bits.get_bits(buffer, 1) != 0 {
                granule.block_type = bits.get_bits(buffer, 2) as i32;
                if granule.block_type == 0 {
                    return -1;
                }
                granule.mixed_block = bits.get_bits(buffer, 1) != 0;
                granule.region_count[0] = 7;
                granule.region_count[1] = 255;
                if granule.block_type == SHORT_BLOCK_TYPE {
                    scale_factor_selection &= 0x0F0F;
                    if !granule.mixed_block {
                        granule.region_count[0] = 8;
                        granule.bands = &mp3_tables::SCALE_FACTOR_BANDS_SHORT;
                        granule.bands_offset = sample_rate_index * 40;
                        granule.long_band_count = 0;
                        granule.short_band_count = 39;
                    } else {
                        granule.bands = &mp3_tables::SCALE_FACTOR_BANDS_MIXED;
                        granule.bands_offset = sample_rate_index * 40;
                        granule.long_band_count = if mpeg1 { 8 } else { 6 };
                        granule.short_band_count = 30;
                    }
                }
                tables = bits.get_bits(buffer, 10);
                tables <<= 5;
                granule.subblock_gain[0] = bits.get_bits(buffer, 3) as i32;
                granule.subblock_gain[1] = bits.get_bits(buffer, 3) as i32;
                granule.subblock_gain[2] = bits.get_bits(buffer, 3) as i32;
            } else {
                granule.block_type = 0;
                granule.mixed_block = false;
                tables = bits.get_bits(buffer, 15);
                granule.region_count[0] = bits.get_bits(buffer, 4) as i32;
                granule.region_count[1] = bits.get_bits(buffer, 3) as i32;
                granule.region_count[2] = 255;
            }
            granule.table_select[0] = (tables >> 10) as i32;
            granule.table_select[1] = ((tables >> 5) & 31) as i32;
            granule.table_select[2] = (tables & 31) as i32;
            granule.preflag = if mpeg1 {
                bits.get_bits(buffer, 1) != 0
            } else {
                granule.scale_factor_compress >= 500
            };
            granule.scale_factor_scale = bits.get_bits(buffer, 1) as i32;
            granule.count1_table_b = bits.get_bits(buffer, 1) != 0;
            granule.scale_factor_selection = ((scale_factor_selection >> 12) & 15) as i32;
            scale_factor_selection <<= 4;
            granule_count -= 1;
            if granule_count == 0 {
                break;
            }
        }

        if part23_sum + bits.position > bits.limit + main_data_begin * 8 {
            return -1;
        }
        main_data_begin
    }

    fn restore_reservoir(
        &mut self,
        frame_bits: &BitReader,
        frame: &[u8],
        main_data_begin: i32,
    ) -> bool {
        let frame_bytes = (frame_bits.limit - frame_bits.position) / 8;
        let bytes_have = self.reservoir.min(main_data_begin);
        let source = 0.max(self.reservoir - main_data_begin) as usize;
        self.main_data[..bytes_have as usize]
            .copy_from_slice(&self.reservoir_buffer[source..source + bytes_have as usize]);
        let start = (frame_bits.position / 8) as usize;
        self.main_data[bytes_have as usize..(bytes_have + frame_bytes) as usize]
            .copy_from_slice(&frame[start..start + frame_bytes as usize]);
        self.main_bits = BitReader::new(bytes_have + frame_bytes);
        self.reservoir >= main_data_begin
    }

    fn save_reservoir(&mut self) {
        let mut position = (self.main_bits.position + 7) / 8;
        let mut remains = self.main_bits.limit / 8 - position;
        if remains > MAX_BIT_RESERVOIR_BYTES {
            position += remains - MAX_BIT_RESERVOIR_BYTES;
            remains = MAX_BIT_RESERVOIR_BYTES;
        }
        if remains > 0 {
            self.reservoir_buffer[..remains as usize]
                .copy_from_slice(&self.main_data[position as usize..(position + remains) as usize]);
        }
        self.reservoir = remains;
    }

    fn decode_granule(&mut self, first_granule: i32, channels: i32) {
        for channel in 0..channels {
            let granule = self.granules[(first_granule + channel) as usize];
            let limit = self.main_bits.position + granule.part23_length;
            self.decode_scale_factors(channel as usize, &granule, channel);
            Mp3Decoder::huffman(
                &mut self.granule_buffer,
                channel * 576,
                &mut self.main_bits,
                &self.main_data,
                &granule,
                &self.scale_factors,
                limit,
            );
        }

        if header::is_intensity_stereo(&self.header) {
            self.intensity_stereo(first_granule);
        } else if header::is_mid_side_stereo(&self.header) {
            Mp3Decoder::mid_side_stereo(&mut self.granule_buffer, 0, 576);
        }

        for channel in 0..channels {
            let granule = self.granules[(first_granule + channel) as usize];
            let buffer_start = channel * 576;
            let mut antialias_bands = 31;
            let long_bands = (if granule.mixed_block { 2 } else { 0 })
                << (if header::combined_sample_rate_index(&self.header) == 2 {
                    1
                } else {
                    0
                });
            if granule.short_band_count != 0 {
                antialias_bands = long_bands - 1;
                Mp3Decoder::reorder(
                    &mut self.granule_buffer,
                    buffer_start + long_bands * 18,
                    &mut self.synthesis,
                    granule.bands,
                    granule.bands_offset + granule.long_band_count,
                );
            }
            Mp3Decoder::antialias(&mut self.granule_buffer, buffer_start, antialias_bands);
            Mp3Decoder::imdct_granule(
                &mut self.granule_buffer,
                buffer_start,
                &mut self.mdct_overlap[channel as usize],
                granule.block_type,
                long_bands,
            );
            Mp3Decoder::change_sign(&mut self.granule_buffer, buffer_start);
        }
    }

    fn decode_scale_factors(&mut self, intensity: usize, granule: &GranuleInfo, channel: i32) {
        let mut partition_offset = 28
            * ((if granule.short_band_count != 0 { 1 } else { 0 })
                + (if granule.long_band_count == 0 { 1 } else { 0 }));
        let scale_factor_shift = granule.scale_factor_scale + 1;
        let mut scale_factor_selection = granule.scale_factor_selection;
        let mut preflag = granule.preflag;

        if header::is_mpeg1(&self.header) {
            let part =
                mp3_tables::SCALE_FACTOR_COMPRESS[granule.scale_factor_compress as usize] as i32;
            self.scale_factor_sizes[0] = (part >> 2) as u8;
            self.scale_factor_sizes[1] = self.scale_factor_sizes[0];
            self.scale_factor_sizes[2] = (part & 3) as u8;
            self.scale_factor_sizes[3] = self.scale_factor_sizes[2];
        } else {
            let intensity_channel = if header::is_intensity_stereo(&self.header) && channel != 0 {
                1
            } else {
                0
            };
            let mut compress = granule.scale_factor_compress >> intensity_channel;
            let mut modulo: i32;
            let mut table = intensity_channel * 3 * 4;
            while compress >= 0 {
                modulo = 1;
                for index in (0..4).rev() {
                    let divisor =
                        mp3_tables::LSF_SCALE_FACTOR_MODULO[(table + index) as usize] as i32;
                    self.scale_factor_sizes[index as usize] = (compress / modulo % divisor) as u8;
                    modulo *= divisor;
                }
                compress -= modulo;
                table += 4;
            }
            partition_offset += table;
            scale_factor_selection = -16;
            if intensity_channel != 0 {
                preflag = false;
            }
        }
        let mut main_bits = self.main_bits;
        self.read_scale_factors(
            intensity,
            partition_offset,
            &mut main_bits,
            scale_factor_selection,
        );
        self.main_bits = main_bits;

        if granule.short_band_count != 0 {
            let shift = 3 - scale_factor_shift;
            let mut index = 0;
            while index < granule.short_band_count {
                let base = (granule.long_band_count + index) as usize;
                self.scale_factor_indices[base] = self.scale_factor_indices[base]
                    .wrapping_add((granule.subblock_gain[0] << shift) as u8);
                self.scale_factor_indices[base + 1] = self.scale_factor_indices[base + 1]
                    .wrapping_add((granule.subblock_gain[1] << shift) as u8);
                self.scale_factor_indices[base + 2] = self.scale_factor_indices[base + 2]
                    .wrapping_add((granule.subblock_gain[2] << shift) as u8);
                index += 3;
            }
        } else if preflag {
            for index in 0..10 {
                self.scale_factor_indices[11 + index] = self.scale_factor_indices[11 + index]
                    .wrapping_add(mp3_tables::PRE_AMPLIFICATION[index]);
            }
        }

        let gain_exponent = granule.global_gain
            - 4
            - 210
            - (if header::is_mid_side_stereo(&self.header) {
                2
            } else {
                0
            });
        let gain = Mp3Decoder::scale_by_quarter_powers_of_two(
            (1 << (MAX_SCALE_FACTOR_INDEX / 4)) as f32,
            MAX_SCALE_FACTOR_INDEX - gain_exponent,
        );
        let band_count = granule.long_band_count + granule.short_band_count;
        for index in 0..band_count as usize {
            self.scale_factors[index] = Mp3Decoder::scale_by_quarter_powers_of_two(
                gain,
                (self.scale_factor_indices[index] as i32) << scale_factor_shift,
            );
        }
    }

    fn read_scale_factors(
        &mut self,
        intensity: usize,
        partition_offset: i32,
        bits: &mut BitReader,
        mut scale_factor_selection: i32,
    ) {
        let mut position = 0usize;
        let partitions = &mp3_tables::SCALE_FACTOR_PARTITIONS;
        let mut part = 0;
        while part < 4 && partitions[(partition_offset + part) as usize] != 0 {
            let count = partitions[(partition_offset + part) as usize] as usize;
            if (scale_factor_selection & 8) != 0 {
                let (indices, positions) = (
                    &mut self.scale_factor_indices,
                    &self.intensity_positions[intensity],
                );
                indices[position..position + count]
                    .copy_from_slice(&positions[position..position + count]);
            } else {
                let bit_count = self.scale_factor_sizes[part as usize] as i32;
                if bit_count == 0 {
                    self.scale_factor_indices[position..position + count].fill(0);
                    self.intensity_positions[intensity][position..position + count]
                        .fill(if scale_factor_selection < 0 { 255 } else { 0 });
                } else {
                    let max_scale_factor = if scale_factor_selection < 0 {
                        (1 << bit_count) - 1
                    } else {
                        -1
                    };
                    for index in 0..count {
                        let value = bits.get_bits(&self.main_data, bit_count) as i32;
                        self.intensity_positions[intensity][position + index] =
                            if value == max_scale_factor {
                                -1i32 as u8
                            } else {
                                value as u8
                            };
                        self.scale_factor_indices[position + index] = value as u8;
                    }
                }
            }
            position += count;
            part += 1;
            scale_factor_selection = scale_factor_selection.wrapping_mul(2);
        }
        self.scale_factor_indices[position + 2] = 0;
        self.scale_factor_indices[position + 1] = 0;
        self.scale_factor_indices[position] = 0;
    }

    fn scale_by_quarter_powers_of_two(mut value: f32, mut exponent: i32) -> f32 {
        loop {
            let step = (30 * 4).min(exponent);
            value *= mp3_tables::EXPONENT_FRACTIONS[(step & 3) as usize]
                * ((1i32 << 30).wrapping_shr((step >> 2) as u32)) as f32;
            exponent -= step;
            if exponent <= 0 {
                break;
            }
        }
        value
    }

    fn power_four_thirds(mut quantized: i32) -> f32 {
        let mut multiplier = 256;
        if quantized < 129 {
            return mp3_tables::POWER_FOUR_THIRDS[(16 + quantized) as usize];
        }
        if quantized < 1024 {
            multiplier = 16;
            quantized <<= 3;
        }
        let sign = (2 * quantized) & 64;
        let fraction = ((quantized & 63) - sign) as f32 / ((quantized & !63) + sign) as f32;
        mp3_tables::POWER_FOUR_THIRDS[(16 + ((quantized + sign) >> 6)) as usize]
            * (1.0f32 + fraction * (4.0f32 / 3.0 + fraction * (2.0f32 / 9.0)))
            * multiplier as f32
    }

    fn huffman(
        destination: &mut [f32],
        mut destination_index: i32,
        bits: &mut BitReader,
        buffer: &[u8],
        granule: &GranuleInfo,
        scale: &[f32],
        limit: i32,
    ) {
        let mut band_scale: f32 = 0.0;
        let mut region = 0usize;
        let mut big_values = granule.big_values;
        let bands = granule.bands;
        let mut band = granule.bands_offset as usize;
        let mut scale_index = 0usize;
        let mut next = (bits.position / 8) as usize;
        let mut cache: u32 = (((buffer[next] as u32 * 256 + buffer[next + 1] as u32) * 256
            + buffer[next + 2] as u32)
            * 256
            + buffer[next + 3] as u32)
            .wrapping_shl((bits.position & 7) as u32);
        let mut shift: i32 = (bits.position & 7) - 8;
        next += 4;
        let mut pairs: i32;
        let tables = &mp3_tables::HUFFMAN_TABLES;

        while big_values > 0 {
            let table_number = granule.table_select[region] as usize;
            let mut region_bands = granule.region_count[region];
            region += 1;
            let codebook = mp3_tables::HUFFMAN_TABLE_INDEX[table_number] as i32;
            let linear_bits = mp3_tables::LINEAR_BITS[table_number] as i32;
            loop {
                let pair_count = bands[band] as i32 / 2;
                band += 1;
                pairs = big_values.min(pair_count);
                band_scale = scale[scale_index];
                scale_index += 1;
                loop {
                    let mut width: i32 = 5;
                    let mut leaf = tables
                        [(codebook + cache.wrapping_shr((32 - width) as u32) as i32) as usize]
                        as i32;
                    while leaf < 0 {
                        cache = cache.wrapping_shl(width as u32);
                        shift += width;
                        width = leaf & 7;
                        leaf = tables[(codebook + cache.wrapping_shr((32 - width) as u32) as i32
                            - (leaf >> 3)) as usize] as i32;
                    }
                    cache = cache.wrapping_shl((leaf >> 8) as u32);
                    shift += leaf >> 8;

                    for _ in 0..2 {
                        let mut value = leaf & 0x0F;
                        if linear_bits != 0 && value == 15 {
                            value += cache.wrapping_shr((32 - linear_bits) as u32) as i32;
                            cache = cache.wrapping_shl(linear_bits as u32);
                            shift += linear_bits;
                            while shift >= 0 {
                                cache |= (buffer[next] as u32).wrapping_shl(shift as u32);
                                next += 1;
                                shift -= 8;
                            }
                            destination[destination_index as usize] = band_scale
                                * Mp3Decoder::power_four_thirds(value)
                                * (if (cache as i32) < 0 { -1.0 } else { 1.0 });
                        } else {
                            destination[destination_index as usize] = mp3_tables::POWER_FOUR_THIRDS
                                [(16 + value - 16 * (cache >> 31) as i32) as usize]
                                * band_scale;
                        }
                        let sign_bit = if value != 0 { 1 } else { 0 };
                        cache = cache.wrapping_shl(sign_bit as u32);
                        shift += sign_bit;
                        destination_index += 1;
                        leaf >>= 4;
                    }
                    while shift >= 0 {
                        cache |= (buffer[next] as u32).wrapping_shl(shift as u32);
                        next += 1;
                        shift -= 8;
                    }
                    pairs -= 1;
                    if pairs == 0 {
                        break;
                    }
                }
                big_values -= pair_count;
                if !(big_values > 0 && {
                    region_bands -= 1;
                    region_bands >= 0
                }) {
                    break;
                }
            }
        }

        let count1: &[u8] = if granule.count1_table_b {
            &mp3_tables::COUNT1_TABLE_B
        } else {
            &mp3_tables::COUNT1_TABLE_A
        };
        let mut remaining = 1 - big_values;
        loop {
            let mut leaf = count1[(cache >> 28) as usize] as i32;
            if (leaf & 8) == 0 {
                leaf = count1[((leaf >> 3)
                    + cache.wrapping_shl(4).wrapping_shr((32 - (leaf & 3)) as u32) as i32)
                    as usize] as i32;
            }
            cache = cache.wrapping_shl((leaf & 7) as u32);
            shift += leaf & 7;
            if next as i32 * 8 - 24 + shift > limit {
                break;
            }
            remaining -= 1;
            if remaining == 0 {
                remaining = bands[band] as i32 / 2;
                band += 1;
                if remaining == 0 {
                    break;
                }
                band_scale = scale[scale_index];
                scale_index += 1;
            }
            Mp3Decoder::count1_value(
                destination,
                destination_index,
                leaf,
                0,
                band_scale,
                &mut cache,
                &mut shift,
            );
            Mp3Decoder::count1_value(
                destination,
                destination_index + 1,
                leaf,
                1,
                band_scale,
                &mut cache,
                &mut shift,
            );
            remaining -= 1;
            if remaining == 0 {
                remaining = bands[band] as i32 / 2;
                band += 1;
                if remaining == 0 {
                    break;
                }
                band_scale = scale[scale_index];
                scale_index += 1;
            }
            Mp3Decoder::count1_value(
                destination,
                destination_index + 2,
                leaf,
                2,
                band_scale,
                &mut cache,
                &mut shift,
            );
            Mp3Decoder::count1_value(
                destination,
                destination_index + 3,
                leaf,
                3,
                band_scale,
                &mut cache,
                &mut shift,
            );
            while shift >= 0 {
                cache |= (buffer[next] as u32).wrapping_shl(shift as u32);
                next += 1;
                shift -= 8;
            }
            destination_index += 4;
        }

        bits.position = limit;
    }

    fn count1_value(
        destination: &mut [f32],
        index: i32,
        leaf: i32,
        which: i32,
        band_scale: f32,
        cache: &mut u32,
        shift: &mut i32,
    ) {
        if (leaf & (128 >> which)) != 0 {
            destination[index as usize] = if (*cache as i32) < 0 {
                -band_scale
            } else {
                band_scale
            };
            *cache = cache.wrapping_shl(1);
            *shift += 1;
        }
    }

    fn mid_side_stereo(buffer: &mut [f32], left: i32, count: i32) {
        for index in 0..count {
            let mid = buffer[(left + index) as usize];
            let side = buffer[(left + 576 + index) as usize];
            buffer[(left + index) as usize] = mid + side;
            buffer[(left + 576 + index) as usize] = mid - side;
        }
    }

    fn intensity_stereo(&mut self, first_granule: i32) {
        let granule = self.granules[first_granule as usize];
        let band_count = granule.long_band_count + granule.short_band_count;
        let max_blocks = if granule.short_band_count != 0 { 3 } else { 1 };
        let bands = granule.bands;
        let bands_offset = granule.bands_offset;
        let intensity = 1usize;

        self.last_right_band_with_values = [-1; 3];
        let mut right = 576;
        for band_index in 0..band_count {
            let width = bands[(bands_offset + band_index) as usize] as i32;
            let mut index = 0;
            while index < width {
                if self.granule_buffer[(right + index) as usize] != 0.0
                    || self.granule_buffer[(right + index + 1) as usize] != 0.0
                {
                    self.last_right_band_with_values[(band_index % 3) as usize] = band_index;
                    break;
                }
                index += 2;
            }
            right += width;
        }
        if granule.long_band_count != 0 {
            let maximum = self.last_right_band_with_values[0]
                .max(self.last_right_band_with_values[1])
                .max(self.last_right_band_with_values[2]);
            self.last_right_band_with_values = [maximum; 3];
        }
        for block in 0..max_blocks {
            let default_position = if header::is_mpeg1(&self.header) { 3 } else { 0 };
            let top = band_count - max_blocks + block;
            let previous = top - max_blocks;
            self.intensity_positions[intensity][top as usize] = if !header::is_mpeg1(&self.header)
                || self.last_right_band_with_values[block as usize] >= previous
            {
                default_position as u8
            } else {
                self.intensity_positions[intensity][previous as usize]
            };
        }

        let mpeg2_shift = self.granules[(first_granule + 1) as usize].scale_factor_compress & 1;
        let mpeg1 = header::is_mpeg1(&self.header);
        let mid_side_stereo = header::is_mid_side_stereo(&self.header);
        let max_position: u32 = if mpeg1 { 7 } else { 64 };
        let mut left = 0;
        let mut band_index = 0;
        while bands[(bands_offset + band_index) as usize] != 0 {
            let width = bands[(bands_offset + band_index) as usize] as i32;
            let position = self.intensity_positions[intensity][band_index as usize] as u32;
            if band_index > self.last_right_band_with_values[(band_index % 3) as usize]
                && position < max_position
            {
                let mut left_gain: f32;
                let mut right_gain: f32;
                let scale: f32 = if mid_side_stereo {
                    std::f32::consts::SQRT_2
                } else {
                    1.0
                };
                if mpeg1 {
                    left_gain = mp3_tables::INTENSITY_PAN[(2 * position) as usize];
                    right_gain = mp3_tables::INTENSITY_PAN[(2 * position + 1) as usize];
                } else {
                    left_gain = 1.0;
                    right_gain = Mp3Decoder::scale_by_quarter_powers_of_two(
                        1.0,
                        ((position + 1) >> 1).wrapping_shl(mpeg2_shift as u32) as i32,
                    );
                    if (position & 1) != 0 {
                        left_gain = right_gain;
                        right_gain = 1.0;
                    }
                }
                left_gain *= scale;
                right_gain *= scale;
                for index in 0..width {
                    let sample = self.granule_buffer[(left + index) as usize];
                    self.granule_buffer[(left + index + 576) as usize] = sample * right_gain;
                    self.granule_buffer[(left + index) as usize] = sample * left_gain;
                }
            } else if mid_side_stereo {
                Mp3Decoder::mid_side_stereo(&mut self.granule_buffer, left, width);
            }
            left += width;
            band_index += 1;
        }
    }

    fn reorder(buffer: &mut [f32], start: i32, scratch: &mut [f32], bands: &[u8], mut band: i32) {
        let mut source = start as usize;
        let mut destination = 0usize;
        loop {
            let width = bands[band as usize] as usize;
            if width == 0 {
                break;
            }
            for _ in 0..width {
                scratch[destination] = buffer[source];
                destination += 1;
                scratch[destination] = buffer[source + width];
                destination += 1;
                scratch[destination] = buffer[source + 2 * width];
                destination += 1;
                source += 1;
            }
            band += 3;
            source += 2 * width;
        }
        buffer[start as usize..start as usize + destination]
            .copy_from_slice(&scratch[..destination]);
    }

    fn antialias(buffer: &mut [f32], mut start: i32, mut band_count: i32) {
        let antialias = &mp3_tables::ANTIALIAS;
        while band_count > 0 {
            for index in 0..8 {
                let upper_index = (start + 18 + index) as usize;
                let lower_index = (start + 17 - index) as usize;
                let upper = buffer[upper_index];
                let lower = buffer[lower_index];
                buffer[upper_index] =
                    upper * antialias[index as usize] - lower * antialias[(8 + index) as usize];
                buffer[lower_index] =
                    upper * antialias[(8 + index) as usize] + lower * antialias[index as usize];
            }
            band_count -= 1;
            start += 18;
        }
    }

    fn dct3x9(values: &mut [f32; 9]) {
        let mut s0 = values[0];
        let mut s2 = values[2];
        let mut s4 = values[4];
        let mut s6 = values[6];
        let mut s8 = values[8];
        let mut t0 = s0 + s6 * 0.5;
        s0 -= s6;
        let mut t4 = (s4 + s2) * 0.939_692_6;
        let mut t2 = (s8 + s2) * 0.76604444;
        s6 = (s4 - s8) * 0.17364818;
        s4 += s8 - s2;

        s2 = s0 - s4 * 0.5;
        values[4] = s4 + s0;
        s8 = t0 - t2 + s6;
        s0 = t0 - t4 + t2;
        s4 = t0 + t4 - s6;

        let mut s1 = values[1];
        let mut s3 = values[3];
        let mut s5 = values[5];
        let mut s7 = values[7];

        s3 *= 0.866_025_4;
        t0 = (s5 + s1) * 0.984_807_7;
        t4 = (s5 - s7) * 0.34202014;
        t2 = (s1 + s7) * 0.64278761;
        s1 = (s1 - s5 - s7) * 0.866_025_4;

        s5 = t0 - s3 - t2;
        s7 = t4 - s3 - t0;
        s3 = t4 + s3 - t2;

        values[0] = s4 - s7;
        values[1] = s2 + s1;
        values[2] = s0 - s3;
        values[3] = s8 + s5;
        values[5] = s8 - s5;
        values[6] = s0 + s3;
        values[7] = s2 - s1;
        values[8] = s4 + s7;
    }

    fn imdct36(
        buffer: &mut [f32],
        start: i32,
        overlap: &mut [f32],
        overlap_start: i32,
        window: &[f32],
        window_start: i32,
        band_count: i32,
    ) {
        let twiddle = &mp3_tables::TWIDDLE9;
        let mut cosines = [0.0f32; 9];
        let mut sines = [0.0f32; 9];
        let mut start = start as usize;
        let mut overlap_start = overlap_start as usize;
        let window_start = window_start as usize;
        for _ in 0..band_count {
            cosines[0] = -buffer[start];
            sines[0] = buffer[start + 17];
            for index in 0..4 {
                sines[8 - 2 * index] =
                    buffer[start + 4 * index + 1] - buffer[start + 4 * index + 2];
                cosines[1 + 2 * index] =
                    buffer[start + 4 * index + 1] + buffer[start + 4 * index + 2];
                sines[7 - 2 * index] =
                    buffer[start + 4 * index + 4] - buffer[start + 4 * index + 3];
                cosines[2 + 2 * index] =
                    -(buffer[start + 4 * index + 3] + buffer[start + 4 * index + 4]);
            }
            Mp3Decoder::dct3x9(&mut cosines);
            Mp3Decoder::dct3x9(&mut sines);

            sines[1] = -sines[1];
            sines[3] = -sines[3];
            sines[5] = -sines[5];
            sines[7] = -sines[7];

            for index in 0..9 {
                let previous = overlap[overlap_start + index];
                let sum = cosines[index] * twiddle[9 + index] + sines[index] * twiddle[index];
                overlap[overlap_start + index] =
                    cosines[index] * twiddle[index] - sines[index] * twiddle[9 + index];
                buffer[start + index] = previous * window[window_start + index]
                    - sum * window[window_start + 9 + index];
                buffer[start + 17 - index] = previous * window[window_start + 9 + index]
                    + sum * window[window_start + index];
            }
            start += 18;
            overlap_start += 9;
        }
    }

    fn idct3(x0: f32, x1: f32, x2: f32, destination: &mut [f32; 3]) {
        let odd_term = x1 * 0.866_025_4;
        let even_term = x0 - x2 * 0.5;
        destination[1] = x0 + x2;
        destination[0] = even_term + odd_term;
        destination[2] = even_term - odd_term;
    }

    fn imdct12(source: &[f32], destination: &mut [f32], overlap: &mut [f32]) {
        let twiddle = &mp3_tables::TWIDDLE3;
        let mut cosines = [0.0f32; 3];
        let mut sines = [0.0f32; 3];

        Mp3Decoder::idct3(
            -source[0],
            source[6] + source[3],
            source[12] + source[9],
            &mut cosines,
        );
        Mp3Decoder::idct3(
            source[15],
            source[12] - source[9],
            source[6] - source[3],
            &mut sines,
        );
        sines[1] = -sines[1];

        for index in 0..3 {
            let previous = overlap[index];
            let sum = cosines[index] * twiddle[3 + index] + sines[index] * twiddle[index];
            overlap[index] = cosines[index] * twiddle[index] - sines[index] * twiddle[3 + index];
            destination[index] = previous * twiddle[2 - index] - sum * twiddle[5 - index];
            destination[5 - index] = previous * twiddle[5 - index] + sum * twiddle[2 - index];
        }
    }

    fn imdct_short(
        buffer: &mut [f32],
        start: i32,
        overlap: &mut [f32],
        overlap_start: i32,
        mut band_count: i32,
    ) {
        let mut copy = [0.0f32; 18];
        let mut start = start as usize;
        let mut overlap_start = overlap_start as usize;
        while band_count > 0 {
            copy.copy_from_slice(&buffer[start..start + 18]);
            buffer[start..start + 6].copy_from_slice(&overlap[overlap_start..overlap_start + 6]);
            Mp3Decoder::imdct12(
                &copy,
                &mut buffer[start + 6..],
                &mut overlap[overlap_start + 6..],
            );
            Mp3Decoder::imdct12(
                &copy[1..],
                &mut buffer[start + 12..],
                &mut overlap[overlap_start + 6..],
            );
            let (destination, rest) = overlap[overlap_start..].split_at_mut(6);
            Mp3Decoder::imdct12(&copy[2..], destination, rest);
            band_count -= 1;
            overlap_start += 9;
            start += 18;
        }
    }

    fn change_sign(buffer: &mut [f32], start: i32) {
        let mut start = (start + 18) as usize;
        let mut band = 0;
        while band < 32 {
            let mut index = 1;
            while index < 18 {
                buffer[start + index] = -buffer[start + index];
                index += 2;
            }
            band += 2;
            start += 36;
        }
    }

    fn imdct_granule(
        buffer: &mut [f32],
        mut start: i32,
        overlap: &mut [f32],
        block_type: i32,
        long_bands: i32,
    ) {
        let mut overlap_start = 0;
        if long_bands != 0 {
            Mp3Decoder::imdct36(
                buffer,
                start,
                overlap,
                0,
                &mp3_tables::MDCT_WINDOW,
                0,
                long_bands,
            );
            start += 18 * long_bands;
            overlap_start += 9 * long_bands;
        }
        if block_type == SHORT_BLOCK_TYPE {
            Mp3Decoder::imdct_short(buffer, start, overlap, overlap_start, 32 - long_bands);
        } else {
            Mp3Decoder::imdct36(
                buffer,
                start,
                overlap,
                overlap_start,
                &mp3_tables::MDCT_WINDOW,
                if block_type == STOP_BLOCK_TYPE { 18 } else { 0 },
                32 - long_bands,
            );
        }
    }

    fn dct_ii(buffer: &mut [f32], start: i32, count: i32) {
        let secants = &mp3_tables::DCT_SECANTS;
        let mut stage = [0.0f32; 4 * 8];
        for column in 0..count {
            let mut position = (start + column) as usize;
            for index in 0..8 {
                let x0 = buffer[position + index * 18];
                let x1 = buffer[position + (15 - index) * 18];
                let x2 = buffer[position + (16 + index) * 18];
                let x3 = buffer[position + (31 - index) * 18];
                let t0 = x0 + x3;
                let t1 = x1 + x2;
                let t2 = (x1 - x2) * secants[3 * index];
                let t3 = (x0 - x3) * secants[3 * index + 1];
                stage[index] = t0 + t1;
                stage[8 + index] = (t0 - t1) * secants[3 * index + 2];
                stage[16 + index] = t3 + t2;
                stage[24 + index] = (t3 - t2) * secants[3 * index + 2];
            }
            let mut row = 0;
            while row < 32 {
                let mut x0 = stage[row];
                let mut x1 = stage[row + 1];
                let mut x2 = stage[row + 2];
                let mut x3 = stage[row + 3];
                let mut x4 = stage[row + 4];
                let mut x5 = stage[row + 5];
                let mut x6 = stage[row + 6];
                let mut x7 = stage[row + 7];
                let mut xt = x0 - x7;
                x0 += x7;
                x7 = x1 - x6;
                x1 += x6;
                x6 = x2 - x5;
                x2 += x5;
                x5 = x3 - x4;
                x3 += x4;
                x4 = x0 - x3;
                x0 += x3;
                x3 = x1 - x2;
                x1 += x2;
                stage[row] = x0 + x1;
                stage[row + 4] = (x0 - x1) * 0.70710677;
                x5 += x6;
                x6 = (x6 + x7) * 0.70710677;
                x7 += xt;
                x3 = (x3 + x4) * 0.70710677;
                x5 -= x7 * 0.198_912_37;
                x7 += x5 * 0.382_683_43;
                x5 -= x7 * 0.198_912_37;
                x0 = xt - x6;
                xt += x6;
                stage[row + 1] = (xt + x7) * 0.509_795_6;
                stage[row + 2] = (x4 + x3) * 0.541_196_1;
                stage[row + 3] = (x0 - x5) * 0.601_344_9;
                stage[row + 5] = (x0 + x5) * 0.899_976_2;
                stage[row + 6] = (x4 - x3) * 1.306_563;
                stage[row + 7] = (xt - x7) * 2.562_915_6;
                row += 8;
            }
            for index in 0..7 {
                let sum = stage[24 + index] + stage[24 + index + 1];
                buffer[position] = stage[index];
                buffer[position + 18] = stage[16 + index] + sum;
                buffer[position + 2 * 18] = stage[8 + index] + stage[8 + index + 1];
                buffer[position + 3 * 18] = stage[16 + index + 1] + sum;
                position += 4 * 18;
            }
            buffer[position] = stage[7];
            buffer[position + 18] = stage[16 + 7] + stage[24 + 7];
            buffer[position + 2 * 18] = stage[8 + 7];
            buffer[position + 3 * 18] = stage[24 + 7];
        }
    }

    fn scale_pcm(sample: f32) -> i16 {
        if sample >= 32766.5 {
            return 32767;
        }
        if sample <= -32767.5 {
            return -32768;
        }
        let value = (sample + 0.5f32) as i32 as i16;
        (value as i32 - (if value < 0 { 1 } else { 0 })) as i16
    }

    fn round_pcm(mut sample: f32) -> i16 {
        sample = if sample < 32767.0 { sample } else { 32767.0 };
        sample = if sample > -32768.0 { sample } else { -32768.0 };
        sample.round_ties_even() as i16
    }

    fn synthesize_pair(
        pcm: &mut [i16],
        index: usize,
        channels: usize,
        synthesis: &[f32],
        mut synthesis_index: usize,
    ) {
        let mut sample: f32;
        sample = (synthesis[synthesis_index + 14 * 64] - synthesis[synthesis_index]) * 29.0;
        sample += (synthesis[synthesis_index + 64] + synthesis[synthesis_index + 13 * 64]) * 213.0;
        sample +=
            (synthesis[synthesis_index + 12 * 64] - synthesis[synthesis_index + 2 * 64]) * 459.0;
        sample +=
            (synthesis[synthesis_index + 3 * 64] + synthesis[synthesis_index + 11 * 64]) * 2037.0;
        sample +=
            (synthesis[synthesis_index + 10 * 64] - synthesis[synthesis_index + 4 * 64]) * 5153.0;
        sample +=
            (synthesis[synthesis_index + 5 * 64] + synthesis[synthesis_index + 9 * 64]) * 6574.0;
        sample +=
            (synthesis[synthesis_index + 8 * 64] - synthesis[synthesis_index + 6 * 64]) * 37489.0;
        sample += synthesis[synthesis_index + 7 * 64] * 75038.0;
        pcm[index] = Mp3Decoder::scale_pcm(sample);

        synthesis_index += 2;
        sample = synthesis[synthesis_index + 14 * 64] * 104.0;
        sample += synthesis[synthesis_index + 12 * 64] * 1567.0;
        sample += synthesis[synthesis_index + 10 * 64] * 9727.0;
        sample += synthesis[synthesis_index + 8 * 64] * 64019.0;
        sample += synthesis[synthesis_index + 6 * 64] * -9975.0;
        sample += synthesis[synthesis_index + 4 * 64] * -45.0;
        sample += synthesis[synthesis_index + 2 * 64] * 146.0;
        sample += synthesis[synthesis_index] * -5.0;
        pcm[index + 16 * channels] = Mp3Decoder::scale_pcm(sample);
    }

    fn synthesize(
        buffer: &[f32],
        left: usize,
        pcm: &mut [i16],
        pcm_left: usize,
        channels: usize,
        synthesis: &mut [f32],
        synthesis_start: usize,
    ) {
        let right = left + 576 * (channels - 1);
        let pcm_right = pcm_left + (channels - 1);
        let input_start = synthesis_start + 15 * 64;
        let window = &mp3_tables::SYNTHESIS_WINDOW;
        let mut window_index = 0usize;

        synthesis[input_start + 4 * 15] = buffer[left + 18 * 16];
        synthesis[input_start + 4 * 15 + 1] = buffer[right + 18 * 16];
        synthesis[input_start + 4 * 15 + 2] = buffer[left];
        synthesis[input_start + 4 * 15 + 3] = buffer[right];

        synthesis[input_start + 4 * 31] = buffer[left + 1 + 18 * 16];
        synthesis[input_start + 4 * 31 + 1] = buffer[right + 1 + 18 * 16];
        synthesis[input_start + 4 * 31 + 2] = buffer[left + 1];
        synthesis[input_start + 4 * 31 + 3] = buffer[right + 1];

        Mp3Decoder::synthesize_pair(
            pcm,
            pcm_right,
            channels,
            synthesis,
            synthesis_start + 4 * 15 + 1,
        );
        Mp3Decoder::synthesize_pair(
            pcm,
            pcm_right + 32 * channels,
            channels,
            synthesis,
            synthesis_start + 4 * 15 + 64 + 1,
        );
        Mp3Decoder::synthesize_pair(pcm, pcm_left, channels, synthesis, synthesis_start + 4 * 15);
        Mp3Decoder::synthesize_pair(
            pcm,
            pcm_left + 32 * channels,
            channels,
            synthesis,
            synthesis_start + 4 * 15 + 64,
        );

        let mut differences = [0.0f32; 4];
        let mut sums = [0.0f32; 4];
        for pair_index in (0..15usize).rev() {
            synthesis[input_start + 4 * pair_index] = buffer[left + 18 * (31 - pair_index)];
            synthesis[input_start + 4 * pair_index + 1] = buffer[right + 18 * (31 - pair_index)];
            synthesis[input_start + 4 * pair_index + 2] = buffer[left + 1 + 18 * (31 - pair_index)];
            synthesis[input_start + 4 * pair_index + 3] =
                buffer[right + 1 + 18 * (31 - pair_index)];
            synthesis[input_start + 4 * (pair_index + 16)] =
                buffer[left + 1 + 18 * (1 + pair_index)];
            synthesis[input_start + 4 * (pair_index + 16) + 1] =
                buffer[right + 1 + 18 * (1 + pair_index)];
            synthesis[input_start + 4 * pair_index - 64 + 2] = buffer[left + 18 * (1 + pair_index)];
            synthesis[input_start + 4 * pair_index - 64 + 3] =
                buffer[right + 18 * (1 + pair_index)];

            for tap in 0..8usize {
                let first_weight = window[window_index];
                window_index += 1;
                let second_weight = window[window_index];
                window_index += 1;
                let near_row = input_start + 4 * pair_index - tap * 64;
                let far_row = input_start + 4 * pair_index - (15 - tap) * 64;
                for lane in 0..4 {
                    let sum_b = synthesis[near_row + lane] * second_weight
                        + synthesis[far_row + lane] * first_weight;
                    if tap == 0 {
                        sums[lane] = sum_b;
                        differences[lane] = synthesis[near_row + lane] * first_weight
                            - synthesis[far_row + lane] * second_weight;
                    } else if (tap & 1) == 0 {
                        sums[lane] += sum_b;
                        differences[lane] += synthesis[near_row + lane] * first_weight
                            - synthesis[far_row + lane] * second_weight;
                    } else {
                        sums[lane] += sum_b;
                        differences[lane] += synthesis[far_row + lane] * second_weight
                            - synthesis[near_row + lane] * first_weight;
                    }
                }
            }

            pcm[pcm_right + (15 - pair_index) * channels] = Mp3Decoder::round_pcm(differences[1]);
            pcm[pcm_right + (17 + pair_index) * channels] = Mp3Decoder::round_pcm(sums[1]);
            pcm[pcm_left + (15 - pair_index) * channels] = Mp3Decoder::round_pcm(differences[0]);
            pcm[pcm_left + (17 + pair_index) * channels] = Mp3Decoder::round_pcm(sums[0]);
            pcm[pcm_right + (47 - pair_index) * channels] = Mp3Decoder::round_pcm(differences[3]);
            pcm[pcm_right + (49 + pair_index) * channels] = Mp3Decoder::round_pcm(sums[3]);
            pcm[pcm_left + (47 - pair_index) * channels] = Mp3Decoder::round_pcm(differences[2]);
            pcm[pcm_left + (49 + pair_index) * channels] = Mp3Decoder::round_pcm(sums[2]);
        }
    }

    fn synthesize_granule(&mut self, channels: i32, pcm: &mut [i16]) {
        const BAND_COUNT: usize = 18;
        for channel in 0..channels {
            Mp3Decoder::dct_ii(&mut self.granule_buffer, 576 * channel, BAND_COUNT as i32);
        }

        self.synthesis[..15 * 64].copy_from_slice(&self.qmf_state[..15 * 64]);
        self.synthesis[15 * 64..15 * 64 + 64 * BAND_COUNT].fill(0.0);

        let channels = channels as usize;
        let mut band = 0;
        while band < BAND_COUNT {
            Mp3Decoder::synthesize(
                &self.granule_buffer,
                band,
                pcm,
                32 * channels * band,
                channels,
                &mut self.synthesis,
                band * 64,
            );
            band += 2;
        }
        if channels == 1 {
            let mut index = 0;
            while index < 15 * 64 {
                self.qmf_state[index] = self.synthesis[BAND_COUNT * 64 + index];
                index += 2;
            }
        } else {
            self.qmf_state[..15 * 64]
                .copy_from_slice(&self.synthesis[BAND_COUNT * 64..BAND_COUNT * 64 + 15 * 64]);
        }
    }
}

#[derive(Clone, Copy)]
struct GranuleInfo {
    bands: &'static [u8],
    bands_offset: i32,
    part23_length: i32,
    big_values: i32,
    scale_factor_compress: i32,
    global_gain: i32,
    block_type: i32,
    mixed_block: bool,
    long_band_count: i32,
    short_band_count: i32,
    table_select: [i32; 3],
    region_count: [i32; 3],
    subblock_gain: [i32; 3],
    preflag: bool,
    scale_factor_scale: i32,
    count1_table_b: bool,
    scale_factor_selection: i32,
}

impl GranuleInfo {
    const fn new() -> GranuleInfo {
        GranuleInfo {
            bands: &mp3_tables::SCALE_FACTOR_BANDS_LONG,
            bands_offset: 0,
            part23_length: 0,
            big_values: 0,
            scale_factor_compress: 0,
            global_gain: 0,
            block_type: 0,
            mixed_block: false,
            long_band_count: 0,
            short_band_count: 0,
            table_select: [0; 3],
            region_count: [0; 3],
            subblock_gain: [0; 3],
            preflag: false,
            scale_factor_scale: 0,
            count1_table_b: false,
            scale_factor_selection: 0,
        }
    }
}

#[derive(Clone, Copy, Default)]
struct BitReader {
    position: i32,
    limit: i32,
}

impl BitReader {
    fn new(bytes: i32) -> BitReader {
        BitReader {
            position: 0,
            limit: bytes * 8,
        }
    }

    fn get_bits(&mut self, buffer: &[u8], count: i32) -> u32 {
        let mut cache: u32 = 0;
        let skip = self.position & 7;
        let mut shift = count + skip;
        let mut index = (self.position >> 3) as usize;
        self.position += count;
        if self.position > self.limit {
            return 0;
        }
        let mut next = (buffer[index] & (255u32.wrapping_shr(skip as u32) as u8)) as u32;
        index += 1;
        loop {
            shift -= 8;
            if shift <= 0 {
                break;
            }
            cache |= next.wrapping_shl(shift as u32);
            next = buffer[index] as u32;
            index += 1;
        }
        cache | next.wrapping_shr((-shift) as u32)
    }
}

mod header {
    pub fn is_mono(header: &[u8]) -> bool {
        (header[3] & 0xC0) == 0xC0
    }

    pub fn is_mid_side_stereo(header: &[u8]) -> bool {
        (header[3] & 0xE0) == 0x60
    }

    pub fn is_free_format(header: &[u8]) -> bool {
        (header[2] & 0xF0) == 0
    }

    pub fn has_crc(header: &[u8]) -> bool {
        (header[1] & 1) == 0
    }

    pub fn has_padding(header: &[u8]) -> bool {
        (header[2] & 0x2) != 0
    }

    pub fn is_mpeg1(header: &[u8]) -> bool {
        (header[1] & 0x8) != 0
    }

    pub fn is_not_mpeg25(header: &[u8]) -> bool {
        (header[1] & 0x10) != 0
    }

    pub fn is_intensity_stereo(header: &[u8]) -> bool {
        (header[3] & 0x10) != 0
    }

    pub fn layer(header: &[u8]) -> i32 {
        ((header[1] >> 1) & 3) as i32
    }

    pub fn bitrate_index(header: &[u8]) -> i32 {
        (header[2] >> 4) as i32
    }

    pub fn sample_rate_index(header: &[u8]) -> i32 {
        ((header[2] >> 2) & 3) as i32
    }

    pub fn combined_sample_rate_index(header: &[u8]) -> i32 {
        sample_rate_index(header)
            + (((header[1] >> 3) & 1) as i32 + ((header[1] >> 4) & 1) as i32) * 3
    }

    pub fn is_frame576(header: &[u8]) -> bool {
        (header[1] & 14) == 2
    }

    pub fn is_layer1(header: &[u8]) -> bool {
        (header[1] & 6) == 6
    }

    static HALF_RATES: [u8; 90] = [
        0, 4, 8, 12, 16, 20, 24, 28, 32, 40, 48, 56, 64, 72, 80, 0, 4, 8, 12, 16, 20, 24, 28, 32,
        40, 48, 56, 64, 72, 80, 0, 16, 24, 28, 32, 40, 48, 56, 64, 72, 80, 88, 96, 112, 128, 0, 16,
        20, 24, 28, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 0, 16, 24, 28, 32, 40, 48, 56, 64,
        80, 96, 112, 128, 160, 192, 0, 16, 32, 48, 64, 80, 96, 112, 128, 144, 160, 176, 192, 208,
        224,
    ];

    static RATES: [i32; 3] = [44100, 48000, 32000];

    pub fn is_valid(header: &[u8]) -> bool {
        header[0] == 0xFF
            && ((header[1] & 0xF0) == 0xF0 || (header[1] & 0xFE) == 0xE2)
            && layer(header) != 0
            && bitrate_index(header) != 15
            && sample_rate_index(header) != 3
    }

    pub fn compare(header: &[u8], other: &[u8]) -> bool {
        is_valid(other)
            && ((header[1] ^ other[1]) & 0xFE) == 0
            && ((header[2] ^ other[2]) & 0x0C) == 0
            && is_free_format(header) == is_free_format(other)
    }

    pub fn bitrate_kbps(header: &[u8]) -> i32 {
        2 * HALF_RATES[(((if is_mpeg1(header) { 1 } else { 0 }) * 3 + layer(header) - 1) * 15
            + bitrate_index(header)) as usize] as i32
    }

    pub fn sample_rate(header: &[u8]) -> i32 {
        RATES[sample_rate_index(header) as usize]
            >> (if is_mpeg1(header) { 0 } else { 1 })
            >> (if is_not_mpeg25(header) { 0 } else { 1 })
    }

    pub fn frame_samples(header: &[u8]) -> i32 {
        if is_layer1(header) {
            384
        } else {
            1152 >> (if is_frame576(header) { 1 } else { 0 })
        }
    }

    pub fn frame_bytes(header: &[u8], free_format_size: i32) -> i32 {
        let mut frame_bytes =
            frame_samples(header) * bitrate_kbps(header) * 125 / sample_rate(header);
        if is_layer1(header) {
            frame_bytes &= !3;
        }
        if frame_bytes != 0 {
            frame_bytes
        } else {
            free_format_size
        }
    }

    pub fn padding(header: &[u8]) -> i32 {
        if has_padding(header) {
            if is_layer1(header) { 4 } else { 1 }
        } else {
            0
        }
    }

    pub fn is_null_or_tag(header: &[u8]) -> bool {
        (header[0] == 0 && header[1] == 0 && header[2] == 0 && header[3] == 0)
            || (header.len() == 128 && header[0] == b'T' && header[1] == b'A' && header[2] == b'G')
    }
}
