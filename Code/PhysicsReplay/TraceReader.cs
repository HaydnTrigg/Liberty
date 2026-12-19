using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Engine.Mathematics;

namespace Liberty.Physics.Replay;

internal sealed class TraceReader(byte[] data)
{
	public const int HeaderSize = 36;
	public const int Version = 1;

	private readonly List<(int Position, int Size)> _surfaceRanges = new();
	private int _position;

	public ulong RecordCount;

	public ulong SimulationCount;

	public string Context = "the trace";

	public bool AtEnd => _position >= data.Length;

	public ReadOnlySpan<byte> ReadBytes(long size)
	{
		if ((ulong)size > (ulong)(data.Length - _position))
		{
			Truncated();
		}
		ReadOnlySpan<byte> bytes = data.AsSpan(_position, (int)size);
		_position += (int)size;
		return bytes;
	}

	public T ReadValue<T>() where T : unmanaged => MemoryMarshal.Read<T>(ReadBytes(Unsafe.SizeOf<T>()));

	public Vector ReadVector() => VectorAt(ReadBytes(12), 0);

	public Quaternion ReadQuaternion() => QuaternionAt(ReadBytes(16), 0);

	public static float FloatAt(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadSingleLittleEndian(bytes[offset..]);

	public static int IntAt(ReadOnlySpan<byte> bytes, int offset) => BinaryPrimitives.ReadInt32LittleEndian(bytes[offset..]);

	public static Vector VectorAt(ReadOnlySpan<byte> bytes, int offset) =>
		new(FloatAt(bytes, offset), FloatAt(bytes, offset + 4), FloatAt(bytes, offset + 8));

	public static Quaternion QuaternionAt(ReadOnlySpan<byte> bytes, int offset) =>
		new(FloatAt(bytes, offset + 12), FloatAt(bytes, offset), FloatAt(bytes, offset + 4), FloatAt(bytes, offset + 8));

	public static string DecodeText(ReadOnlySpan<byte> bytes)
	{
		int length = bytes.IndexOf((byte)0);
		return Encoding.Latin1.GetString(length >= 0 ? bytes[..length] : bytes);
	}

	public void Expect(Record record, string where)
	{
		Record foundRecord = (Record)ReadValue<byte>();
		RecordCount++;
		if (foundRecord != record)
		{
			Fail($"{where}: the recording has a {RecordName(foundRecord)} record here, the replay a {RecordName(record)}");
		}
	}

	public ReadOnlySpan<byte> SurfaceBytes(uint index)
	{
		if (index == _surfaceRanges.Count)
		{
			int size = ReadValue<int>();
			_surfaceRanges.Add((_position, size));
			return ReadBytes(size);
		}
		if (index > _surfaceRanges.Count)
		{
			Fail($"surface {index} is not in the trace");
		}
		return data.AsSpan(_surfaceRanges[(int)index].Position, _surfaceRanges[(int)index].Size);
	}

	public void Compare(ReadOnlySpan<byte> recorded, ReadOnlySpan<byte> replayed, string what)
	{
		if (recorded.SequenceEqual(replayed))
		{
			return;
		}
		int offset = 0;
		while (offset + 4 <= recorded.Length && recorded.Slice(offset, 4).SequenceEqual(replayed.Slice(offset, 4)))
		{
			offset += 4;
		}
		Fail($"{what} differs at byte {offset} of {recorded.Length}: recorded {Word(recorded[offset..]):x8}, replayed {Word(replayed[offset..]):x8}");
	}

	private static uint Word(ReadOnlySpan<byte> bytes)
	{
		uint word = 0;
		for (int byteIndex = Math.Min(bytes.Length, 4) - 1; byteIndex >= 0; byteIndex--)
		{
			word = word << 8 | bytes[byteIndex];
		}
		return word;
	}

	[DoesNotReturn]
	public void Fail(string text)
	{
		End($"DIVERGENCE (managed) at record {RecordCount} (byte {_position}, after {SimulationCount} WorldSimulate calls), in {Context}: {text}", 1);
	}

	[DoesNotReturn]
	private void Truncated()
	{
		End($"The trace ends inside a record (the process stopped while it was written): {RecordCount} records replayed, " +
			$"{SimulationCount} WorldSimulate calls; equal up to there", 0);
	}

	[DoesNotReturn]
	private static void End(string text, int exitCode)
	{
		Console.WriteLine(text);
		Console.Out.Flush();
		Environment.Exit(exitCode);
		throw new UnreachableException();
	}

	public static string RecordName(Record record) => record is >= Record.Call and <= Record.Snapshot ? record.ToString().ToUpperInvariant() : "unknown";
}
