using System;
using System.Collections.Generic;

namespace Liberty.ThnGenerator;

internal static class ChunkRunner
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

    private const int ListFieldsPerFlush = 64;

    public static List<(string Name, object? Value)> Run(LuaChunk chunk)
    {
        byte[] code = chunk.Code;
        List<object?> stack = [];
        List<(string Name, object? Value)> globals = [];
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
                        stack.Add(null);
                    }
                    break;
                case OpCode.Pop:
                    stack.RemoveRange(stack.Count - code[position], code[position]);
                    position++;
                    break;
                case OpCode.PushNumber:
                    stack.Add((double)(argument + code[position++]));
                    break;
                case OpCode.PushNumberNegative:
                    stack.Add((double)-(argument + code[position++]));
                    break;
                case OpCode.PushConstant:
                    stack.Add(chunk.Constants[argument + code[position++]]);
                    break;
                case OpCode.GetGlobal:
                    stack.Add(GetGlobal(globals, ConstantName(chunk, argument + code[position++])));
                    break;
                case OpCode.CreateArray:
                    stack.Add(new LuaTable(argument + code[position++]));
                    break;
                case OpCode.SetGlobal:
                    SetGlobal(globals, ConstantName(chunk, argument + code[position++]), Pop(stack));
                    break;
                case OpCode.SetList:
                {
                    int block = argument + code[position++];
                    int count = code[position++];
                    LuaTable table = TableAt(stack, stack.Count - count - 1);
                    for (; count > 0; count--)
                    {
                        table.Set((double)(count + block * ListFieldsPerFlush), Pop(stack));
                    }
                    break;
                }
                case OpCode.SetMap:
                {
                    int count = code[position++];
                    LuaTable table = TableAt(stack, stack.Count - 2 * count - 3);
                    do
                    {
                        object? value = Pop(stack);
                        object key = Pop(stack) ?? throw new FormatException("a nil key");
                        table.Set(key, value);
                    }
                    while (count-- > 0);
                    break;
                }
                case OpCode.Add:
                {
                    object? right = Pop(stack);
                    object? left = Pop(stack);
                    if (left is not double leftNumber || right is not double rightNumber)
                    {
                        throw new FormatException("'+' of something that is not a number");
                    }
                    stack.Add(leftNumber + rightNumber);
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

    private static object? Pop(List<object?> stack)
    {
        object? value = stack[^1];
        stack.RemoveAt(stack.Count - 1);
        return value;
    }

    private static LuaTable TableAt(List<object?> stack, int index) =>
        stack[index] as LuaTable ?? throw new FormatException("a list or map into something that is not a table");

    private static string ConstantName(LuaChunk chunk, int index) =>
        chunk.Constants[index] as string ?? throw new FormatException("a global named by a constant that is no string");

    private static object GetGlobal(List<(string Name, object? Value)> globals, string name)
    {
        foreach ((string Name, object? Value) global in globals)
        {
            if (global.Name == name)
            {
                return global.Value ?? throw new FormatException($"the global {name} read after it was set to nil");
            }
        }
        return ThnConstants.Values.TryGetValue(name, out double value)
            ? value
            : throw new FormatException($"the global {name}, which is not one of the game's constants");
    }

    private static void SetGlobal(List<(string Name, object? Value)> globals, string name, object? value)
    {
        int index = globals.FindIndex(global => global.Name == name);
        if (index >= 0)
        {
            globals[index] = (name, value);
        }
        else
        {
            globals.Add((name, value));
        }
    }
}
