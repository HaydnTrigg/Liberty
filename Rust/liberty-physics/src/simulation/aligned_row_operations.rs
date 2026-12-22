pub struct AlignedRowOperations;

impl AlignedRowOperations {
    pub const BLOCK_SIZE: i32 = 4;
    pub const BLOCK_MASK: u32 = 0xfffffffc;

    pub fn add_multiple_row(
        values: &mut [f32],
        mut target_index: i32,
        mut source_index: i32,
        factor: f32,
        mut size: i32,
        address_aligned: bool,
    ) {
        if !address_aligned {
            let aligned_source_index = source_index & !(Self::BLOCK_SIZE - 1);
            target_index &= !(Self::BLOCK_SIZE - 1);
            size += source_index - aligned_source_index;
            source_index = aligned_source_index;
        }

        let mut remaining = size;
        while remaining > 0 {
            let source = source_index as usize;
            let target = target_index as usize;
            let mut first_value = values[source] * factor;
            let mut second_value = values[source + 1] * factor;
            let mut third_value = values[source + 2] * factor;
            let mut fourth_value = values[source + 3] * factor;
            first_value += values[target];
            second_value += values[target + 1];
            third_value += values[target + 2];
            fourth_value += values[target + 3];
            values[target] = first_value;
            values[target + 1] = second_value;
            values[target + 2] = third_value;
            values[target + 3] = fourth_value;
            target_index += Self::BLOCK_SIZE;
            source_index += Self::BLOCK_SIZE;
            remaining -= Self::BLOCK_SIZE;
        }
    }

    pub fn large_dot_product(
        first_vector: &[f32],
        mut first_index: i32,
        second_vector: &[f32],
        mut second_index: i32,
        mut size: i32,
        address_aligned: bool,
    ) -> f32 {
        if !address_aligned {
            let aligned_first_index = first_index & !(Self::BLOCK_SIZE - 1);
            second_index &= !(Self::BLOCK_SIZE - 1);
            size += first_index - aligned_first_index;
            first_index = aligned_first_index;
        }
        let mut sum = 0.0f32;
        let mut element_index = size - 1;
        while element_index >= 0 {
            sum += first_vector[(first_index + element_index) as usize]
                * second_vector[(second_index + element_index) as usize];
            element_index -= 1;
        }
        sum
    }

    pub fn multiply_row(
        target: &mut [f32],
        mut target_index: i32,
        factor: f32,
        mut size: i32,
        address_aligned: bool,
    ) {
        if !address_aligned {
            let aligned_index = target_index & !(Self::BLOCK_SIZE - 1);
            size += target_index - aligned_index;
            target_index = aligned_index;
        }
        let mut remaining = size;
        while remaining > 0 {
            let index = target_index as usize;
            let first_value = target[index] * factor;
            let second_value = target[index + 1] * factor;
            let third_value = target[index + 2] * factor;
            let fourth_value = target[index + 3] * factor;
            target[index] = first_value;
            target[index + 1] = second_value;
            target[index + 2] = third_value;
            target[index + 3] = fourth_value;
            target_index += Self::BLOCK_SIZE;
            remaining -= Self::BLOCK_SIZE;
        }
    }

    pub fn exchange_rows(
        values: &mut [f32],
        mut first_target_index: i32,
        mut second_target_index: i32,
        mut size: i32,
        address_aligned: bool,
    ) {
        if !address_aligned {
            let aligned_index = first_target_index & !(Self::BLOCK_SIZE - 1);
            size += first_target_index - aligned_index;
            first_target_index = aligned_index;
            second_target_index &= !(Self::BLOCK_SIZE - 1);
        }
        let mut remaining = size;
        while remaining > 0 {
            for lane in 0..Self::BLOCK_SIZE {
                let first = (first_target_index + lane) as usize;
                let second = (second_target_index + lane) as usize;
                values.swap(first, second);
            }
            first_target_index += Self::BLOCK_SIZE;
            second_target_index += Self::BLOCK_SIZE;
            remaining -= Self::BLOCK_SIZE;
        }
    }

    pub fn copy_row(
        target: &mut [f32],
        mut target_index: i32,
        source: &[f32],
        mut source_index: i32,
        mut size: i32,
        address_aligned: bool,
    ) {
        if !address_aligned {
            let aligned_source_index = source_index & !(Self::BLOCK_SIZE - 1);
            size += source_index - aligned_source_index;
            source_index = aligned_source_index;
            target_index &= !(Self::BLOCK_SIZE - 1);
        }
        let mut remaining = size - 1;
        while remaining >= 0 {
            for lane in 0..Self::BLOCK_SIZE {
                target[(target_index + lane) as usize] = source[(source_index + lane) as usize];
            }
            target_index += Self::BLOCK_SIZE;
            source_index += Self::BLOCK_SIZE;
            remaining -= Self::BLOCK_SIZE;
        }
    }

    pub fn set_row_to_zero(
        target: &mut [f32],
        mut target_index: i32,
        mut size: i32,
        address_aligned: bool,
    ) {
        if !address_aligned {
            let aligned_index = target_index & !(Self::BLOCK_SIZE - 1);
            size += target_index - aligned_index;
            target_index = aligned_index;
        }
        let mut remaining = size - 1;
        while remaining >= 0 {
            for lane in 0..Self::BLOCK_SIZE {
                target[(target_index + lane) as usize] = 0.0;
            }
            target_index += Self::BLOCK_SIZE;
            remaining -= Self::BLOCK_SIZE;
        }
    }
}
