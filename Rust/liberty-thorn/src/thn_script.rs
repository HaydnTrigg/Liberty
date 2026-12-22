use std::rc::Rc;

use liberty_files::profile::try_parse_double;

use crate::lua_constant_type::LuaConstantType;
use crate::thn_constants::ThnConstants;
use crate::{ThnKind, ThnTable, ThnValue};

struct OpCode;

impl OpCode {
    const END_CODE: u8 = 0;
    const RETURN_CODE: u8 = 1;
    const PUSH_NIL: u8 = 4;
    const POP: u8 = 5;
    const PUSH_NUMBER_W: u8 = 6;
    const PUSH_NUMBER: u8 = 7;
    const PUSH_NUMBER_NEGATIVE_W: u8 = 8;
    const PUSH_NUMBER_NEGATIVE: u8 = 9;
    const PUSH_CONSTANT_W: u8 = 10;
    const PUSH_CONSTANT: u8 = 11;
    const GET_GLOBAL_W: u8 = 14;
    const GET_GLOBAL: u8 = 15;
    const GET_DOTTED_W: u8 = 17;
    const PUSH_SELF_W: u8 = 19;
    const CREATE_ARRAY_W: u8 = 21;
    const CREATE_ARRAY: u8 = 22;
    const SET_GLOBAL_W: u8 = 24;
    const SET_GLOBAL: u8 = 25;
    const SET_LIST_W: u8 = 28;
    const SET_LIST: u8 = 29;
    const SET_MAP: u8 = 30;
    const ADD: u8 = 37;
    const ON_TRUE_JUMP_W: u8 = 45;
    const ON_FALSE_JUMP_W: u8 = 47;
    const JUMP_W: u8 = 49;
    const IF_FALSE_JUMP_W: u8 = 51;
    const IF_TRUE_UP_JUMP_W: u8 = 53;
    const IF_FALSE_UP_JUMP_W: u8 = 55;
    const CLOSURE_W: u8 = 57;
    const SET_LINE_W: u8 = 59;
    const LONG_ARGUMENT_W: u8 = 61;
    const LONG_ARGUMENT: u8 = 62;

    const NAMES: [&'static str; 64] = [
        "EndCode",
        "ReturnCode",
        "Call",
        "TailCall",
        "PushNil",
        "Pop",
        "PushNumberW",
        "PushNumber",
        "PushNumberNegativeW",
        "PushNumberNegative",
        "PushConstantW",
        "PushConstant",
        "PushUpValue",
        "PushLocal",
        "GetGlobalW",
        "GetGlobal",
        "GetTable",
        "GetDottedW",
        "GetDotted",
        "PushSelfW",
        "PushSelf",
        "CreateArrayW",
        "CreateArray",
        "SetLocal",
        "SetGlobalW",
        "SetGlobal",
        "SetTablePop",
        "SetTable",
        "SetListW",
        "SetList",
        "SetMap",
        "NotEqual",
        "Equal",
        "Less",
        "LessEqual",
        "Greater",
        "GreaterEqual",
        "Add",
        "Subtract",
        "Multiply",
        "Divide",
        "Power",
        "Concatenate",
        "Minus",
        "Not",
        "OnTrueJumpW",
        "OnTrueJump",
        "OnFalseJumpW",
        "OnFalseJump",
        "JumpW",
        "Jump",
        "IfFalseJumpW",
        "IfFalseJump",
        "IfTrueUpJumpW",
        "IfTrueUpJump",
        "IfFalseUpJumpW",
        "IfFalseUpJump",
        "ClosureW",
        "Closure",
        "SetLineW",
        "SetLine",
        "LongArgumentW",
        "LongArgument",
        "CheckStack",
    ];

    fn name(op_code: u8) -> String {
        match OpCode::NAMES.get(op_code as usize) {
            Some(name) => name.to_string(),
            None => op_code.to_string(),
        }
    }
}

const VERSION: u8 = 0x32;

const LIST_FIELDS_PER_FLUSH: i32 = 64;

const ARGUMENT_OUT_OF_RANGE: &str = "Specified argument was out of the range of valid values.";

const INDEX_OUT_OF_RANGE: &str = "Index was outside the bounds of the array.";

const LIST_INDEX_OUT_OF_RANGE: &str = "Index was out of range. Must be non-negative and less than the size of the collection. (Parameter 'index')";

const NEGATIVE_INDEX: &str = "Non-negative number required. (Parameter 'index')";

const INVALID_OFFSET_LENGTH: &str = "Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.";

pub struct ThnScript;

impl ThnScript {
    pub fn load(bytes: &[u8]) -> Result<Rc<ThnTable>, String> {
        let mut reader = ChunkReader::new(bytes);
        if reader.read(4)? != b"\x1BLua"
            || reader.read_byte()? != VERSION
            || reader.read_byte()? != 0
        {
            return Err("not a Lua 3.2 binary chunk with its numbers as text".to_string());
        }
        reader.read_long()?;
        let size = reader.read_long()?;
        reader.read(size)?;
        let size = reader.read_long()?;
        let code = reader.read(size)?;
        if reader.read_long()? != 0 {
            return Err("local variables".to_string());
        }
        let mut constants: Vec<ThnValue> = Vec::new();
        let mut count = reader.read_long()?;
        while count > 0 {
            let value = match reader.read_byte()? {
                LuaConstantType::NUMBER => {
                    let size = reader.read_byte()?;
                    let text = String::from_utf8_lossy(reader.read(size as i32)?).into_owned();
                    match try_parse_double(&text) {
                        Some(number) => ThnValue::from(number),
                        None => {
                            return Err(format!(
                                "The input string '{text}' was not in a correct format."
                            ));
                        }
                    }
                }
                LuaConstantType::STRING => reader.read_string()?,
                LuaConstantType::NIL => ThnValue::default(),
                _ => return Err("a constant that is not a number, a string or nil".to_string()),
            };
            constants.push(value);
            count -= 1;
        }
        if !reader.is_at_end() {
            return Err("bytes after the chunk".to_string());
        }
        let at = |position: usize| -> Result<u8, String> {
            code.get(position)
                .copied()
                .ok_or_else(|| INDEX_OUT_OF_RANGE.to_string())
        };
        let mut stack: Vec<ThnValue> = Vec::new();
        let globals = Rc::new(ThnTable::new(0));
        let mut position: usize = 2;
        let mut argument: i32 = 0;
        loop {
            let mut op_code = at(position)?;
            position += 1;
            if is_word_variant(op_code) {
                argument = argument.wrapping_add((at(position)? as i32) << 8);
                position += 1;
                op_code += 1;
            }
            match op_code {
                OpCode::END_CODE | OpCode::RETURN_CODE => return Ok(globals),
                OpCode::PUSH_NIL => {
                    let mut count = at(position)? as i32 + 1;
                    position += 1;
                    while count > 0 {
                        stack.push(ThnValue::default());
                        count -= 1;
                    }
                }
                OpCode::POP => {
                    let count = at(position)? as i32;
                    let index = stack.len() as i32 - count;
                    remove_range(&mut stack, index, count)?;
                    position += 1;
                }
                OpCode::PUSH_NUMBER => {
                    let value = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    stack.push(ThnValue::from(value as f64));
                }
                OpCode::PUSH_NUMBER_NEGATIVE => {
                    let value = argument.wrapping_add(at(position)? as i32).wrapping_neg();
                    position += 1;
                    stack.push(ThnValue::from(value as f64));
                }
                OpCode::PUSH_CONSTANT => {
                    let index = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    stack.push(list_get(&constants, index)?.clone());
                }
                OpCode::GET_GLOBAL => {
                    let index = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    let name = constant_name(&constants, index)?;
                    stack.push(get_global(&globals, &name)?);
                }
                OpCode::CREATE_ARRAY => {
                    let capacity = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    stack.push(ThnValue::from(Rc::new(ThnTable::new(capacity))));
                }
                OpCode::SET_GLOBAL => {
                    let index = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    let name = constant_name(&constants, index)?;
                    let value = pop(&mut stack)?;
                    globals.set(ThnValue::from(name), value);
                }
                OpCode::SET_LIST => {
                    let block = argument.wrapping_add(at(position)? as i32);
                    position += 1;
                    let count = at(position)? as i32;
                    position += 1;
                    let first = stack.len() as i32 - count;
                    let table = table_at(&stack, first - 1)?;
                    for index in 0..count {
                        let key = (block
                            .wrapping_mul(LIST_FIELDS_PER_FLUSH)
                            .wrapping_add(index)
                            .wrapping_add(1)) as f64;
                        table.set(
                            ThnValue::from(key),
                            list_get(&stack, first + index)?.clone(),
                        );
                    }
                    remove_range(&mut stack, first, count)?;
                }
                OpCode::SET_MAP => {
                    let first = stack.len() as i32 - 2 * (at(position)? as i32 + 1);
                    position += 1;
                    let table = table_at(&stack, first - 1)?;
                    let mut index = first;
                    while index < stack.len() as i32 {
                        let key = list_get(&stack, index)?.clone();
                        if key.is_nil() {
                            return Err("a nil key".to_string());
                        }
                        table.set(key, list_get(&stack, index + 1)?.clone());
                        index += 2;
                    }
                    let count = stack.len() as i32 - first;
                    remove_range(&mut stack, first, count)?;
                }
                OpCode::ADD => {
                    let right = pop(&mut stack)?;
                    let left = pop(&mut stack)?;
                    if left.kind() != ThnKind::Number || right.kind() != ThnKind::Number {
                        return Err("'+' of something that is not a number".to_string());
                    }
                    stack.push(ThnValue::from(left.number() + right.number()));
                }
                OpCode::LONG_ARGUMENT => {
                    argument = argument.wrapping_add(at(position)? as i32).wrapping_shl(16);
                    position += 1;
                    continue;
                }
                _ => {
                    return Err(format!(
                        "the instruction {}, which data does not use",
                        OpCode::name(op_code)
                    ));
                }
            }
            argument = 0;
        }
    }
}

fn is_word_variant(op_code: u8) -> bool {
    matches!(
        op_code,
        OpCode::PUSH_NUMBER_W
            | OpCode::PUSH_NUMBER_NEGATIVE_W
            | OpCode::PUSH_CONSTANT_W
            | OpCode::GET_GLOBAL_W
            | OpCode::GET_DOTTED_W
            | OpCode::PUSH_SELF_W
            | OpCode::CREATE_ARRAY_W
            | OpCode::SET_GLOBAL_W
            | OpCode::SET_LIST_W
            | OpCode::ON_TRUE_JUMP_W
            | OpCode::ON_FALSE_JUMP_W
            | OpCode::JUMP_W
            | OpCode::IF_FALSE_JUMP_W
            | OpCode::IF_TRUE_UP_JUMP_W
            | OpCode::IF_FALSE_UP_JUMP_W
            | OpCode::CLOSURE_W
            | OpCode::SET_LINE_W
            | OpCode::LONG_ARGUMENT_W
    )
}

fn list_get(list: &[ThnValue], index: i32) -> Result<&ThnValue, String> {
    if index < 0 {
        return Err(LIST_INDEX_OUT_OF_RANGE.to_string());
    }
    list.get(index as usize)
        .ok_or_else(|| LIST_INDEX_OUT_OF_RANGE.to_string())
}

fn remove_range(list: &mut Vec<ThnValue>, index: i32, count: i32) -> Result<(), String> {
    if index < 0 {
        return Err(NEGATIVE_INDEX.to_string());
    }
    if list.len() as i32 - index < count {
        panic!("{INVALID_OFFSET_LENGTH}");
    }
    list.drain(index as usize..(index + count) as usize);
    Ok(())
}

fn pop(stack: &mut Vec<ThnValue>) -> Result<ThnValue, String> {
    let value = list_get(stack, stack.len() as i32 - 1)?.clone();
    stack.pop();
    Ok(value)
}

fn table_at(stack: &[ThnValue], index: i32) -> Result<Rc<ThnTable>, String> {
    match list_get(stack, index)?.table() {
        Some(table) => Ok(table.clone()),
        None => Err("a list or map into something that is not a table".to_string()),
    }
}

fn constant_name(constants: &[ThnValue], index: i32) -> Result<String, String> {
    match list_get(constants, index)?.string() {
        Some(name) => Ok(name.to_string()),
        None => Err("a global named by a constant that is no string".to_string()),
    }
}

fn get_global(globals: &ThnTable, name: &str) -> Result<ThnValue, String> {
    let global = globals.get(&ThnValue::from(name));
    if !global.is_nil() {
        return Ok(global);
    }
    match ThnConstants::values().get(name) {
        Some(&value) => Ok(ThnValue::from(value)),
        None => Err(format!(
            "the global {name}, which is not one of the game's constants"
        )),
    }
}

struct ChunkReader<'a> {
    rest: &'a [u8],
}

impl<'a> ChunkReader<'a> {
    fn new(bytes: &'a [u8]) -> ChunkReader<'a> {
        ChunkReader { rest: bytes }
    }

    fn is_at_end(&self) -> bool {
        self.rest.is_empty()
    }

    fn read(&mut self, size: i32) -> Result<&'a [u8], String> {
        if size < 0 || size as usize > self.rest.len() {
            return Err(ARGUMENT_OUT_OF_RANGE.to_string());
        }
        let (block, rest) = self.rest.split_at(size as usize);
        self.rest = rest;
        Ok(block)
    }

    fn read_byte(&mut self) -> Result<u8, String> {
        Ok(self.read(1)?[0])
    }

    fn read_long(&mut self) -> Result<i32, String> {
        let bytes = self.read(4)?;
        let value = u32::from_be_bytes([bytes[0], bytes[1], bytes[2], bytes[3]]);
        if value > i32::MAX as u32 {
            panic!("Arithmetic operation resulted in an overflow.");
        }
        Ok(value as i32)
    }

    fn read_string(&mut self) -> Result<ThnValue, String> {
        let size = self.read_long()?;
        if size == 0 {
            return Ok(ThnValue::default());
        }
        let bytes = self.read(size)?;
        Ok(ThnValue::from(
            bytes[..bytes.len() - 1]
                .iter()
                .map(|&byte| byte as char)
                .collect::<String>(),
        ))
    }
}
