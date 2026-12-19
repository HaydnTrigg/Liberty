using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Liberty.Engine.Thorn;

public static class ThnScript
{
    private enum OpCode : byte
    {
        EndCode, ReturnCode, Call, TailCall, PushNil, Pop, PushNumberW, PushNumber, PushNumberNegativeW,
        PushNumberNegative, PushConstantW, PushConstant, PushUpValue, PushLocal, GetGlobalW, GetGlobal, GetTable,
        GetDottedW, GetDotted, PushSelfW, PushSelf, CreateArrayW, CreateArray, SetLocal, SetGlobalW, SetGlobal,
        SetTablePop, SetTable, SetListW, SetList, SetMap, NotEqual, Equal, Less, LessEqual, Greater, GreaterEqual, Add,
        Subtract, Multiply, Divide, Power, Concatenate, Minus, Not, OnTrueJumpW, OnTrueJump, OnFalseJumpW,
        OnFalseJump, JumpW, Jump, IfFalseJumpW, IfFalseJump, IfTrueUpJumpW, IfTrueUpJump, IfFalseUpJumpW,
        IfFalseUpJump, ClosureW, Closure, SetLineW, SetLine, LongArgumentW, LongArgument, CheckStack,
    }

    private const int Version = 0x32;

    private const int ListFieldsPerFlush = 64;

    public static ThnTable Load(ReadOnlySpan<byte> bytes)
    {
        ChunkReader reader = new(bytes);
        if (!reader.Read(4).SequenceEqual("\x1BLua"u8) || reader.ReadByte() != Version || reader.ReadByte() != 0)
        {
            throw new FormatException("not a Lua 3.2 binary chunk with its numbers as text");
        }
        reader.ReadLong();
        reader.Read(reader.ReadLong());
        ReadOnlySpan<byte> code = reader.Read(reader.ReadLong());
        if (reader.ReadLong() != 0)
        {
            throw new FormatException("local variables");
        }
        List<ThnValue> constants = [];
        for (int count = reader.ReadLong(); count > 0; count--)
        {
            constants.Add((LuaConstantType)reader.ReadByte() switch
            {
                LuaConstantType.Number => double.Parse(reader.Read(reader.ReadByte()), NumberStyles.Float, CultureInfo.InvariantCulture),
                LuaConstantType.String => reader.ReadString(),
                LuaConstantType.Nil => default,
                _ => throw new FormatException("a constant that is not a number, a string or nil"),
            });
        }
        if (!reader.IsAtEnd)
        {
            throw new FormatException("bytes after the chunk");
        }
        List<ThnValue> stack = [];
        ThnTable globals = new(0);
        int position = 2;
        int argument = 0;
        for (;;)
        {
            OpCode opCode = (OpCode)code[position++];
            if (IsWordVariant(opCode))
            {
                argument += code[position++] << 8;
                opCode++;
            }
            switch (opCode)
            {
                case OpCode.EndCode:
                case OpCode.ReturnCode:
                    return globals;
                case OpCode.PushNil:
                    for (int count = code[position++] + 1; count > 0; count--)
                    {
                        stack.Add(default);
                    }
                    break;
                case OpCode.Pop:
                    stack.RemoveRange(stack.Count - code[position], code[position]);
                    position++;
                    break;
                case OpCode.PushNumber:
                    stack.Add(argument + code[position++]);
                    break;
                case OpCode.PushNumberNegative:
                    stack.Add(-(argument + code[position++]));
                    break;
                case OpCode.PushConstant:
                    stack.Add(constants[argument + code[position++]]);
                    break;
                case OpCode.GetGlobal:
                    stack.Add(GetGlobal(globals, ConstantName(constants, argument + code[position++])));
                    break;
                case OpCode.CreateArray:
                    stack.Add(new ThnTable(argument + code[position++]));
                    break;
                case OpCode.SetGlobal:
                    globals.Set(ConstantName(constants, argument + code[position++]), Pop(stack));
                    break;
                case OpCode.SetList:
                {
                    int block = argument + code[position++];
                    int count = code[position++];
                    int first = stack.Count - count;
                    ThnTable table = TableAt(stack, first - 1);
                    for (int index = 0; index < count; index++)
                    {
                        table.Set(block * ListFieldsPerFlush + index + 1, stack[first + index]);
                    }
                    stack.RemoveRange(first, count);
                    break;
                }
                case OpCode.SetMap:
                {
                    int first = stack.Count - 2 * (code[position++] + 1);
                    ThnTable table = TableAt(stack, first - 1);
                    for (int index = first; index < stack.Count; index += 2)
                    {
                        table.Set(stack[index].IsNil ? throw new FormatException("a nil key") : stack[index], stack[index + 1]);
                    }
                    stack.RemoveRange(first, stack.Count - first);
                    break;
                }
                case OpCode.Add:
                {
                    ThnValue right = Pop(stack);
                    ThnValue left = Pop(stack);
                    if (left.Kind != ThnKind.Number || right.Kind != ThnKind.Number)
                    {
                        throw new FormatException("'+' of something that is not a number");
                    }
                    stack.Add(left.Number + right.Number);
                    break;
                }
                case OpCode.LongArgument:
                    argument = (argument + code[position++]) << 16;
                    continue;
                default:
                    throw new FormatException($"the instruction {opCode}, which data does not use");
            }
            argument = 0;
        }
    }

    private static bool IsWordVariant(OpCode opCode) => opCode is OpCode.PushNumberW or OpCode.PushNumberNegativeW
        or OpCode.PushConstantW or OpCode.GetGlobalW or OpCode.GetDottedW or OpCode.PushSelfW or OpCode.CreateArrayW
        or OpCode.SetGlobalW or OpCode.SetListW or OpCode.OnTrueJumpW or OpCode.OnFalseJumpW or OpCode.JumpW
        or OpCode.IfFalseJumpW or OpCode.IfTrueUpJumpW or OpCode.IfFalseUpJumpW or OpCode.ClosureW
        or OpCode.SetLineW or OpCode.LongArgumentW;

    private static ThnValue Pop(List<ThnValue> stack)
    {
        ThnValue value = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        return value;
    }

    private static ThnTable TableAt(List<ThnValue> stack, int index) =>
        stack[index].Table ?? throw new FormatException("a list or map into something that is not a table");

    private static string ConstantName(List<ThnValue> constants, int index) =>
        constants[index].String ?? throw new FormatException("a global named by a constant that is no string");

    private static ThnValue GetGlobal(ThnTable globals, string name)
    {
        ThnValue global = globals[name];
        return !global.IsNil ? global
            : ThnConstants.Values.TryGetValue(name, out double value) ? value
            : throw new FormatException($"the global {name}, which is not one of the game's constants");
    }

    private ref struct ChunkReader(ReadOnlySpan<byte> bytes)
    {
        private ReadOnlySpan<byte> _rest = bytes;

        public readonly bool IsAtEnd => _rest.IsEmpty;

        public ReadOnlySpan<byte> Read(int size)
        {
            ReadOnlySpan<byte> block = _rest[..size];
            _rest = _rest[size..];
            return block;
        }

        public byte ReadByte() => Read(1)[0];

        public int ReadLong() => checked((int)BinaryPrimitives.ReadUInt32BigEndian(Read(4)));

        public ThnValue ReadString()
        {
            int size = ReadLong();
            return size == 0 ? default : (ThnValue)Encoding.Latin1.GetString(Read(size)[..^1]);
        }
    }
}
