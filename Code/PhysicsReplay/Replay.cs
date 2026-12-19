using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Liberty.Engine.Mathematics;
using Liberty.Physics.World;

namespace Liberty.Physics.Replay;

internal sealed class Replay
{
	private const int GroupSize = 9;
	private const int BodyStateSize = 56;
	private const int DefaultX87ControlWord = 0x9001F;
	private const int DefaultMxcsr = 0x1F80;
	private const int MxcsrExceptionFlags = 0x3F;

	private static readonly string[] s_functionNames = Enum.GetNames<Function>();
	private static readonly string[] s_stateFields = ["position.x", "position.y", "position.z", "speed.x", "speed.y", "speed.z",
		"rotSpeed.x", "rotSpeed.y", "rotSpeed.z", "orientation.x", "orientation.y", "orientation.z", "orientation.w", "moving"];

	private readonly TraceReader _reader;
	private readonly Dictionary<uint, object> _objectsByHandleId = new();
	private readonly SortedDictionary<uint, (uint World, PhysicsBody Body)> _bodies = new();
	private readonly Dictionary<string, CollisionGroup> _groups = new() { [""] = CollisionGroup.None };
	private readonly List<string> _groupTexts = [""];
	private readonly ulong[] _callbacksMade = new ulong[(int)Callback.Count];
	private ulong _callCount;
	private int _maxMovingBodyCount;
	private uint _lastHandleId;
	private byte[] _replayed = new byte[256];
	private int _replayedLength;

	private Replay(TraceReader reader)
	{
		_reader = reader;
	}

	public static int Run(string path)
	{
		byte[] data;
		try
		{
			data = File.ReadAllBytes(path);
		}
		catch (Exception)
		{
			Console.WriteLine($"{path}: cannot be read");
			return 2;
		}
		if (data.Length < TraceReader.HeaderSize)
		{
			Console.WriteLine($"{path}: not a physics trace");
			return 2;
		}
		ReadOnlySpan<byte> header = data;
		if (!header[..8].SequenceEqual("PHYTRACE"u8) || TraceReader.IntAt(header, 8) != TraceReader.Version ||
			TraceReader.IntAt(header, 16) != (int)Function.Count || TraceReader.IntAt(header, 20) != (int)Callback.Count)
		{
			Console.WriteLine($"{path}: not a physics trace of this version");
			return 2;
		}
		int pointerBits = TraceReader.IntAt(header, 12);
		if (pointerBits != IntPtr.Size * 8)
		{
			Console.WriteLine($"{path}: recorded by the {pointerBits}-bit build; replay it with that build's PhysicsReplay");
			return 2;
		}
		if (TraceReader.IntAt(header, 28) != (IntPtr.Size == 4 ? DefaultX87ControlWord : 0) || ((TraceReader.IntAt(header, 32) | DefaultMxcsr) & ~MxcsrExceptionFlags) != DefaultMxcsr)
		{
			Console.WriteLine($"{path}: recorded with a floating point state that .NET does not run with");
			return 2;
		}
		PhysicsWorld.RandomSeed = TraceReader.IntAt(header, 24);

		Replay replay = new(new TraceReader(data[TraceReader.HeaderSize..]));
		TraceReader reader = replay._reader;
		while (!reader.AtEnd)
		{
			Record record = (Record)reader.ReadValue<byte>();
			reader.RecordCount++;
			if (record != Record.Call)
			{
				reader.Fail($"a {TraceReader.RecordName(record)} record outside any call");
			}
			replay.ReplayCall();
		}

		string made = "";
		for (int callbackIndex = 0; callbackIndex < (int)Callback.Count; callbackIndex++)
		{
			made += $"{(made.Length == 0 ? "" : ", ")}{(Callback)callbackIndex} {replay._callbacksMade[callbackIndex]}";
		}
		Console.WriteLine($"{path}: equal ({reader.RecordCount} records, {replay._callCount} calls, {reader.SimulationCount} WorldSimulate calls, " +
			$"up to {replay._maxMovingBodyCount} bodies moving, {replay._bodies.Count} bodies at the end; callbacks: {made})");
		return 0;
	}

	private int ReadInt() => _reader.ReadValue<int>();

	private float ReadFloat() => _reader.ReadValue<float>();

	private T ReadHandle<T>(int argument) where T : class => ReadHandle<T>(argument, out _);

	private T? ReadOptionalHandle<T>(int argument) where T : class => FindHandle<T>(argument, out _);

	private T ReadHandle<T>(int argument, out uint id) where T : class
	{
		T? handle = FindHandle<T>(argument, out id);
		if (handle == null)
		{
			_reader.Fail($"handle of argument {argument} is null");
		}
		return handle;
	}

	private T? FindHandle<T>(int argument, out uint id) where T : class
	{
		id = _reader.ReadValue<uint>();
		if (id == 0)
		{
			return null;
		}
		if (!_objectsByHandleId.TryGetValue(id, out object? handle))
		{
			_reader.Fail($"handle {id} of argument {argument} was never made");
		}
		return (T)handle;
	}

	private ReplayUser ReadRequiredUser() => new(this, unchecked((nint)_reader.ReadValue<ulong>()));

	private ReplayUser? ReadUser()
	{
		ReplayUser user = ReadRequiredUser();
		return user.Address != 0 ? user : null;
	}

	private string? ReadText()
	{
		int count = _reader.ReadValue<int>();
		return count >= 0 ? TraceReader.DecodeText(_reader.ReadBytes(count)) : null;
	}

	private string ReadRequiredText()
	{
		string? text = ReadText();
		if (text == null)
		{
			_reader.Fail("a text argument is null");
		}
		return text;
	}

	private ReadOnlySpan<byte> ReadStructure(int size)
	{
		if (_reader.ReadValue<byte>() == 0)
		{
			_reader.Fail("a structure argument is null");
		}
		return _reader.ReadBytes(size);
	}

	private Vector ReadVector() => TraceReader.VectorAt(ReadStructure(12), 0);

	private Quaternion ReadQuaternion() => TraceReader.QuaternionAt(ReadStructure(16), 0);

	private PhysicsWorldParameters ReadWorldParameters()
	{
		ReadOnlySpan<byte> bytes = ReadStructure(80);
		PhysicsWorldParameters parameters = new()
		{
			SimulationRate = TraceReader.FloatAt(bytes, 0),
			MaxSpawnedMinDistances = TraceReader.IntAt(bytes, 4),
			MaxVelocity = TraceReader.FloatAt(bytes, 8),
			MaxAngularVelocityPerPsi = TraceReader.FloatAt(bytes, 12),
			Friction = MemoryMarshal.Read<double>(bytes[16..]),
			Elasticity = MemoryMarshal.Read<double>(bytes[24..]),
			MinTimeBetweenCollisions = MemoryMarshal.Read<double>(bytes[32..]),
		};
		for (int lookAheadIndex = 0; lookAheadIndex < 5; lookAheadIndex++)
		{
			parameters.LookAheadWorld[lookAheadIndex] = TraceReader.FloatAt(bytes, 40 + lookAheadIndex * 4);
			parameters.LookAheadIntra[lookAheadIndex] = TraceReader.FloatAt(bytes, 60 + lookAheadIndex * 4);
		}
		return parameters;
	}

	private PhysicsBodyParameters ReadBodyParameters()
	{
		ReadOnlySpan<byte> bytes = ReadStructure(56);
		return new PhysicsBodyParameters
		{
			Mass = TraceReader.FloatAt(bytes, 0),
			LinearDamping = TraceReader.FloatAt(bytes, 4),
			AngularDamping = TraceReader.VectorAt(bytes, 8),
			Unmovable = TraceReader.IntAt(bytes, 20) != 0,
			Group = GroupOf(TraceReader.DecodeText(bytes.Slice(24, GroupSize))),
			HasInertia = TraceReader.IntAt(bytes, 36) != 0,
			Inertia = TraceReader.VectorAt(bytes, 40),
			MassCenterAtOrigin = TraceReader.IntAt(bytes, 52) != 0,
		};
	}

	private PhysicsPhantomParameters ReadPhantomParameters()
	{
		ReadOnlySpan<byte> bytes = ReadStructure(48);
		return new PhysicsPhantomParameters
		{
			Position = TraceReader.VectorAt(bytes, 0),
			Orientation = TraceReader.QuaternionAt(bytes, 12),
			Group = GroupOf(TraceReader.DecodeText(bytes.Slice(28, GroupSize))),
			Unmovable = TraceReader.IntAt(bytes, 40) != 0,
			FullCollision = TraceReader.IntAt(bytes, 44) != 0,
		};
	}

	private PhysicsGolemParameters ReadGolemParameters()
	{
		ReadOnlySpan<byte> bytes = ReadStructure(44);
		return new PhysicsGolemParameters
		{
			ForceFactor = TraceReader.FloatAt(bytes, 0),
			DampFactor = TraceReader.FloatAt(bytes, 4),
			TorqueFactor = TraceReader.FloatAt(bytes, 8),
			AngularDampFactor = TraceReader.FloatAt(bytes, 12),
			MaxForce = TraceReader.VectorAt(bytes, 16),
			MaxTorque = TraceReader.FloatAt(bytes, 28),
			MaxDeltaPosition = TraceReader.FloatAt(bytes, 32),
			MaxDeltaOrientation = TraceReader.FloatAt(bytes, 36),
			Remote = TraceReader.IntAt(bytes, 40) != 0,
		};
	}

	private void Put<T>(T value) where T : unmanaged
	{
		if (_replayedLength + Unsafe.SizeOf<T>() > _replayed.Length)
		{
			Array.Resize(ref _replayed, _replayed.Length * 2);
		}
		MemoryMarshal.Write(_replayed.AsSpan(_replayedLength), in value);
		_replayedLength += Unsafe.SizeOf<T>();
	}

	private void PutVector(in Vector vector)
	{
		Put(vector.X);
		Put(vector.Y);
		Put(vector.Z);
	}

	private void PutQuaternion(in Quaternion quaternion)
	{
		Put(quaternion.X);
		Put(quaternion.Y);
		Put(quaternion.Z);
		Put(quaternion.W);
	}

	private void PutUser(IPhysicsObjectUser? user) => Put(AddressOf(user));

	private static nint AddressOf(IPhysicsObjectUser? user) => user is ReplayUser replayUser ? replayUser.Address : 0;

	private void Align()
	{
		while (_replayedLength % IntPtr.Size != 0)
		{
			Put((byte)0);
		}
	}

	private void Check(string what)
	{
		int size = _replayedLength;
		_replayedLength = 0;
		_reader.Compare(_reader.ReadBytes(size), _replayed.AsSpan(0, size), what);
	}

	private void Result<T>(T result) where T : unmanaged
	{
		Put(result);
		Check("the result");
	}

	private void Output<T>(T output) where T : unmanaged
	{
		Put(output);
		Check("an output");
	}

	private void OutputVector(in Vector output)
	{
		PutVector(output);
		Check("an output");
	}

	private void OutputQuaternion(in Quaternion output)
	{
		PutQuaternion(output);
		Check("an output");
	}

	private void RegisterHandle(object made)
	{
		uint id = _reader.ReadValue<uint>();
		if (id == 0)
		{
			_reader.Fail($"the recorded handle is {id}, the replayed one {made}");
		}
		_objectsByHandleId[id] = made;
		_lastHandleId = id;
	}

	private CollisionGroup GroupOf(string? text)
	{
		text ??= "";
		if (!_groups.TryGetValue(text, out CollisionGroup group))
		{
			group = new CollisionGroup((uint)_groupTexts.Count);
			_groups.Add(text, group);
			_groupTexts.Add(text);
		}
		return group;
	}

	private void GroupResult(CollisionGroup result)
	{
		string group = _groupTexts[(int)result.Value];
		int count = _reader.ReadValue<int>();
		string recorded = count > 0 ? Encoding.Latin1.GetString(_reader.ReadBytes(count)) : "";
		string actual = TraceReader.DecodeText(Encoding.Latin1.GetBytes(group[..Math.Min(group.Length, GroupSize - 1)]));
		if (count < 0 || recorded != actual)
		{
			_reader.Fail($"the result is \"{actual}\", recorded \"{recorded}\"");
		}
	}

	private static int WrittenCount(int count, int maxCount) => count < 0 ? 0 : count < maxCount ? count : maxCount;

	private void RayHits(PhysicsRayHit[] hits, int count, int maxCount)
	{
		for (int hitIndex = 0; hitIndex < WrittenCount(count, maxCount); hitIndex++)
		{
			PutUser(hits[hitIndex].User);
			Put(hits[hitIndex].Distance);
			PutVector(hits[hitIndex].NormalObjectSpace);
			Put(hits[hitIndex].Part);
			Align();
		}
		Check("an array output");
	}

	private void Users(IPhysicsObjectUser?[] users, int count, int maxCount)
	{
		for (int userIndex = 0; userIndex < WrittenCount(count, maxCount); userIndex++)
		{
			PutUser(users[userIndex]);
		}
		Check("an array output");
	}

	private void PutState(in PhysicsBodyState state)
	{
		PutVector(state.Position);
		PutVector(state.Speed);
		PutVector(state.RotationSpeedCoreSpace);
		PutQuaternion(state.Orientation);
		Put(state.Moving ? 1 : 0);
	}

	private void ReplayCall()
	{
		Function function = (Function)_reader.ReadValue<ushort>();
		if (function >= Function.Count)
		{
			_reader.Fail($"function {(ushort)function} is not one of the physics'");
		}
		string outer = _reader.Context;
		Call(function);
		_reader.Context = outer;
	}

	private void Begin(Function function)
	{
		_reader.Context = $"{s_functionNames[(int)function]} (call {++_callCount})";
	}

	private void End()
	{
		_reader.Expect(Record.Result, "the call's end");
	}

	private void Call(Function function)
	{
		switch (function)
		{
			case Function.SetCallbacks:
			{
				Begin(function);
				End();
				break;
			}
			case Function.GetRandomSeed:
			{
				Begin(function);
				int seed = PhysicsWorld.RandomSeed;
				End();
				Result(seed);
				break;
			}
			case Function.SetRandomSeed:
			{
				int seed = ReadInt();
				Begin(function);
				PhysicsWorld.RandomSeed = seed;
				End();
				break;
			}
			case Function.WorldCreate:
			{
				PhysicsWorldParameters parameters = ReadWorldParameters();
				ReplayUser user = ReadRequiredUser();
				Begin(function);
				PhysicsWorld world = PhysicsWorld.Create(parameters, user);
				End();
				RegisterHandle(world);
				break;
			}
			case Function.WorldDestroy:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0, out uint id);
				Begin(function);
				world.Dispose();
				End();
				foreach (uint body in new List<uint>(_bodies.Keys))
				{
					if (_bodies[body].World == id)
					{
						_bodies.Remove(body);
					}
				}
				break;
			}
			case Function.WorldSimulate:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0, out uint id);
				float deltaTime = ReadFloat();
				Begin(function);
				world.Simulate(deltaTime);
				End();
				_reader.SimulationCount++;
				CheckSnapshot(id, world);
				break;
			}
			case Function.WorldTime:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				Begin(function);
				double time = world.Time;
				End();
				Result(time);
				break;
			}
			case Function.WorldRayHits:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				Vector start = ReadVector();
				Vector direction = ReadVector();
				float rayLength = ReadFloat();
				int maxCount = ReadInt();
				Begin(function);
				PhysicsRayHit[] hits = new PhysicsRayHit[Math.Max(maxCount, 0)];
				int count = world.RayHits(start, direction, rayLength, hits);
				End();
				Result(count);
				RayHits(hits, count, maxCount);
				break;
			}
			case Function.WorldBeamHit:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				Vector start = ReadVector();
				Vector direction = ReadVector();
				float beamLength = ReadFloat();
				CollisionGroup group = GroupOf(ReadRequiredText());
				Begin(function);
				bool found = world.BeamHit(start, direction, beamLength, group, out PhysicsBeamHit hit);
				End();
				Result(found ? 1 : 0);
				PutUser(hit.User);
				Put(hit.Part);
				Put(hit.Distance);
				PutVector(hit.NormalWorldSpace);
				PutVector(hit.SurfaceSpeedWorldSpace);
				Check("an output");
				break;
			}
			case Function.WorldGetObjectsInSphere:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				Vector center = ReadVector();
				float radius = ReadFloat();
				int maxCount = ReadInt();
				Begin(function);
				IPhysicsObjectUser?[] users = new IPhysicsObjectUser?[Math.Max(maxCount, 0)];
				int count = world.GetObjectsInSphere(center, radius, users);
				End();
				Result(count);
				Users(users, count, maxCount);
				break;
			}
			case Function.SurfaceFromBytes:
			{
				ReadOnlySpan<byte> bytes = _reader.SurfaceBytes(_reader.ReadValue<uint>());
				int size = ReadInt();
				Begin(function);
				PhysicsSurface surface = PhysicsSurface.FromBytes(bytes[..size]);
				End();
				RegisterHandle(surface);
				break;
			}
			case Function.SurfaceAddReference:
			{
				ReadHandle<PhysicsSurface>(0);
				Begin(function);
				End();
				break;
			}
			case Function.SurfaceRelease:
			{
				ReadHandle<PhysicsSurface>(0);
				Begin(function);
				End();
				break;
			}
			case Function.ShapeCreate:
			{
				PhysicsSurface surface = ReadHandle<PhysicsSurface>(0);
				ReplayUser user = ReadRequiredUser();
				Begin(function);
				PhysicsShape shape = new(surface, user);
				End();
				RegisterHandle(shape);
				break;
			}
			case Function.ShapeDestroy:
			{
				ReadHandle<PhysicsShape>(0);
				Begin(function);
				End();
				break;
			}
			case Function.BodyCreatePolygon:
			case Function.BodyCreateBall:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0, out uint id);
				PhysicsShape? shape = function == Function.BodyCreatePolygon ? ReadHandle<PhysicsShape>(1) : null;
				float radius = function == Function.BodyCreateBall ? ReadFloat() : 0.0f;
				PhysicsBodyParameters parameters = ReadBodyParameters();
				Vector position = ReadVector();
				Quaternion orientation = ReadQuaternion();
				ReplayUser? user = ReadUser();
				Begin(function);
				PhysicsBody body = shape != null ? PhysicsBody.CreatePolygon(world, shape, parameters, position, orientation, user)
					: PhysicsBody.CreateBall(world, radius, parameters, position, orientation, user);
				End();
				RegisterHandle(body);
				_bodies[_lastHandleId] = (id, body);
				break;
			}
			case Function.BodyDestroy:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0, out uint id);
				Begin(function);
				body.Dispose();
				End();
				_bodies.Remove(id);
				break;
			}
			case Function.BodyGetTransform:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				body.GetTransform(out Vector position, out Quaternion orientation);
				End();
				OutputVector(position);
				OutputQuaternion(orientation);
				break;
			}
			case Function.BodyBeam:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector position = ReadVector();
				Quaternion orientation = ReadQuaternion();
				int optimize = ReadInt();
				Begin(function);
				body.Beam(position, orientation, optimize != 0);
				End();
				break;
			}
			case Function.BodyGetMass:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				float mass = body.Mass;
				End();
				Result(mass);
				break;
			}
			case Function.BodySetMass:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				float mass = ReadFloat();
				Begin(function);
				body.Mass = mass;
				End();
				break;
			}
			case Function.BodyGetInertia:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				Vector inertia = body.Inertia;
				End();
				OutputVector(inertia);
				break;
			}
			case Function.BodySetInertia:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector inertia = ReadVector();
				Begin(function);
				body.Inertia = inertia;
				End();
				break;
			}
			case Function.BodyGetDamping:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				body.GetDamping(out float linear, out Vector angular);
				End();
				Output(linear);
				OutputVector(angular);
				break;
			}
			case Function.BodySetDamping:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				float linear = ReadFloat();
				Vector angular = ReadVector();
				Begin(function);
				body.SetDamping(linear, angular);
				End();
				break;
			}
			case Function.BodyGetGroup:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				CollisionGroup group = body.Group;
				End();
				GroupResult(group);
				break;
			}
			case Function.BodySetGroup:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				string text = ReadRequiredText();
				CollisionGroup group = GroupOf(text[..Math.Min(text.Length, GroupSize - 2)]);
				Begin(function);
				body.Group = group;
				End();
				break;
			}
			case Function.BodyGeometryRadius:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				float radius = body.GeometryRadius();
				End();
				Result(radius);
				break;
			}
			case Function.BodyOwnRadius:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				PhysicsShape? shape = ReadOptionalHandle<PhysicsShape>(1);
				Begin(function);
				bool hasOwnRadius = body.OwnRadius(shape, out float radius);
				End();
				Result(hasOwnRadius ? 1 : 0);
				Output(radius);
				break;
			}
			case Function.BodyRayHits:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector start = ReadVector();
				Vector direction = ReadVector();
				float rayLength = ReadFloat();
				int maxCount = ReadInt();
				Begin(function);
				PhysicsRayHit[] hits = new PhysicsRayHit[Math.Max(maxCount, 0)];
				int count = body.RayHits(start, direction, rayLength, hits);
				End();
				Result(count);
				RayHits(hits, count, maxCount);
				break;
			}
			case Function.BodyCenterOfMass:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				PhysicsShape? shape = ReadOptionalHandle<PhysicsShape>(1);
				Begin(function);
				Vector center = body.CenterOfMass(shape);
				End();
				OutputVector(center);
				break;
			}
			case Function.BodyGetVelocity:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				Vector velocity = body.Velocity;
				End();
				OutputVector(velocity);
				break;
			}
			case Function.BodyGetRotationSpeedCoreSpace:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				Vector rotationSpeed = body.RotationSpeedCoreSpace;
				End();
				OutputVector(rotationSpeed);
				break;
			}
			case Function.BodyAddCoreVelocity:
			case Function.BodyAddVelocity:
			case Function.BodyAddRotationSpeedCoreSpace:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector velocity = ReadVector();
				Begin(function);
				if (function == Function.BodyAddCoreVelocity)
				{
					body.AddCoreVelocity(velocity);
				}
				else if (function == Function.BodyAddVelocity)
				{
					body.AddVelocity(velocity);
				}
				else
				{
					body.AddRotationSpeedCoreSpace(velocity);
				}
				End();
				break;
			}
			case Function.BodyPushAtPoint:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector impulse = ReadVector();
				Vector point = ReadVector();
				Begin(function);
				body.PushAtPoint(impulse, point);
				End();
				break;
			}
			case Function.BodyCenterPush:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector impulse = ReadVector();
				float factor = ReadFloat();
				Begin(function);
				body.CenterPush(impulse, factor);
				End();
				break;
			}
			case Function.BodyRotationPush:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector impulse = ReadVector();
				float factor = ReadFloat();
				int coreSpace = ReadInt();
				Begin(function);
				body.RotationPush(impulse, factor, coreSpace != 0);
				End();
				break;
			}
			case Function.BodyEnsureInSimulation:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				body.EnsureInSimulation();
				End();
				break;
			}
			case Function.BodyDisableSimulation:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				body.DisableSimulation();
				End();
				break;
			}
			case Function.BodyAttach:
			{
				PhysicsBody root = ReadHandle<PhysicsBody>(0);
				PhysicsBody child = ReadHandle<PhysicsBody>(1);
				float distance = ReadFloat();
				int copyGroup = ReadInt();
				Begin(function);
				root.Attach(child, distance, copyGroup != 0);
				End();
				break;
			}
			case Function.BodyDetach:
			{
				PhysicsBody child = ReadHandle<PhysicsBody>(0);
				PhysicsBodyParameters parameters = ReadBodyParameters();
				Begin(function);
				child.Detach(parameters);
				End();
				break;
			}
			case Function.BodyRepositionAttached:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Vector position = ReadVector();
				Quaternion orientation = ReadQuaternion();
				Begin(function);
				body.RepositionAttached(position, orientation);
				End();
				break;
			}
			case Function.BodyDebugState:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				Begin(function);
				PhysicsBodyState state = body.DebugState();
				End();
				PutState(state);
				Check("an output");
				break;
			}
			case Function.CollisionStateCreate:
			{
				int phantomPhysics = ReadInt();
				Begin(function);
				PhysicsCollisionState state = new(phantomPhysics != 0);
				End();
				RegisterHandle(state);
				break;
			}
			case Function.CollisionStateDestroy:
			{
				PhysicsCollisionState state = ReadHandle<PhysicsCollisionState>(0);
				PhysicsBody? body = ReadOptionalHandle<PhysicsBody>(1);
				Begin(function);
				state.Destroy(body);
				End();
				break;
			}
			case Function.CollisionStateEnable:
			{
				PhysicsCollisionState state = ReadHandle<PhysicsCollisionState>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				int enable = ReadInt();
				int force = ReadInt();
				Begin(function);
				state.Enable(body, enable != 0, force != 0);
				End();
				break;
			}
			case Function.CollisionStateIsDesired:
			case Function.CollisionStateIsActual:
			{
				PhysicsCollisionState state = ReadHandle<PhysicsCollisionState>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				Begin(function);
				bool result = function == Function.CollisionStateIsDesired ? state.IsDesired(body) : state.IsActual(body);
				End();
				Result(result ? 1 : 0);
				break;
			}
			case Function.CollisionStateUpdate:
			{
				PhysicsCollisionState state = ReadHandle<PhysicsCollisionState>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				ReadFloat();
				Begin(function);
				state.Update(body);
				End();
				break;
			}
			case Function.CollisionStateGetIntruderUsers:
			{
				PhysicsCollisionState state = ReadHandle<PhysicsCollisionState>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				int maxCount = ReadInt();
				Begin(function);
				IPhysicsObjectUser?[] users = new IPhysicsObjectUser?[Math.Max(maxCount, 0)];
				int count = state.GetIntruderUsers(body, users);
				End();
				Result(count);
				Users(users, count, maxCount);
				break;
			}
			case Function.PhantomCreateBall:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				PhysicsPhantomParameters parameters = ReadPhantomParameters();
				float radius = ReadFloat();
				ReplayUser? user = ReadUser();
				Begin(function);
				PhysicsPhantom phantom = PhysicsPhantom.CreateBall(world, parameters, radius, user);
				End();
				RegisterHandle(phantom);
				break;
			}
			case Function.PhantomCreateShape:
			{
				PhysicsWorld world = ReadHandle<PhysicsWorld>(0);
				PhysicsPhantomParameters parameters = ReadPhantomParameters();
				PhysicsSurface surface = ReadHandle<PhysicsSurface>(2);
				ReplayUser? user = ReadUser();
				Begin(function);
				PhysicsPhantom phantom = PhysicsPhantom.CreateShape(world, parameters, surface, user);
				End();
				RegisterHandle(phantom);
				break;
			}
			case Function.PhantomDestroy:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				Begin(function);
				phantom.Dispose();
				End();
				break;
			}
			case Function.PhantomAttach:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				float distance = ReadFloat();
				Begin(function);
				phantom.Attach(body, distance);
				End();
				break;
			}
			case Function.PhantomDetach:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				CollisionGroup group = GroupOf(ReadText());
				Begin(function);
				phantom.Detach(group);
				End();
				break;
			}
			case Function.PhantomGetPosition:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				Begin(function);
				Vector position = phantom.Position;
				End();
				OutputVector(position);
				break;
			}
			case Function.PhantomSetPosition:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				Vector position = ReadVector();
				Begin(function);
				phantom.Position = position;
				End();
				break;
			}
			case Function.PhantomGetCollision:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				Begin(function);
				bool collision = phantom.CollisionEnabled;
				End();
				Result(collision ? 1 : 0);
				break;
			}
			case Function.PhantomSetCollision:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				int enable = ReadInt();
				Begin(function);
				phantom.CollisionEnabled = enable != 0;
				End();
				break;
			}
			case Function.PhantomGetIntruders:
			{
				PhysicsPhantom phantom = ReadHandle<PhysicsPhantom>(0);
				int maxCount = ReadInt();
				Begin(function);
				PhysicsIntruder[] intruders = new PhysicsIntruder[Math.Max(maxCount, 0)];
				int count = phantom.GetIntruders(intruders);
				End();
				Result(count);
				for (int intruderIndex = 0; intruderIndex < WrittenCount(count, maxCount); intruderIndex++)
				{
					PutUser(intruders[intruderIndex].User);
					PutVector(intruders[intruderIndex].ClosestPoint);
					Put(intruders[intruderIndex].SquaredDistance);
				}
				Check("an array output");
				break;
			}
			case Function.ControllerCreate:
			{
				ReplayUser user = ReadRequiredUser();
				Begin(function);
				PhysicsController controller = new(user);
				End();
				RegisterHandle(controller);
				break;
			}
			case Function.ControllerDestroy:
			case Function.ControllerUnregister:
			case Function.ControllerWakeup:
			{
				PhysicsController controller = ReadHandle<PhysicsController>(0);
				Begin(function);
				if (function == Function.ControllerDestroy)
				{
					controller.Dispose();
				}
				else if (function == Function.ControllerUnregister)
				{
					controller.Unregister();
				}
				else
				{
					controller.Wakeup();
				}
				End();
				break;
			}
			case Function.ControllerRegister:
			{
				PhysicsController controller = ReadHandle<PhysicsController>(0);
				PhysicsBody body = ReadHandle<PhysicsBody>(1);
				Begin(function);
				controller.Register(body);
				End();
				break;
			}
			case Function.ControllerPush:
			case Function.ControllerRotate:
			{
				PhysicsController controller = ReadHandle<PhysicsController>(0);
				Vector forceOrTorque = ReadVector();
				float time = ReadFloat();
				Begin(function);
				if (function == Function.ControllerPush)
				{
					controller.Push(forceOrTorque, time);
				}
				else
				{
					controller.Rotate(forceOrTorque, time);
				}
				End();
				break;
			}
			case Function.GolemCreate:
			{
				PhysicsBody body = ReadHandle<PhysicsBody>(0);
				PhysicsGolemParameters parameters = ReadGolemParameters();
				ReplayUser? user = ReadUser();
				Begin(function);
				PhysicsGolem golem = body.AddGolem(parameters, user);
				End();
				RegisterHandle(golem);
				break;
			}
			case Function.GolemDestroy:
			case Function.GolemWake:
			{
				PhysicsGolem golem = ReadHandle<PhysicsGolem>(0);
				Begin(function);
				if (function == Function.GolemDestroy)
				{
					golem.Dispose();
				}
				else
				{
					golem.Wake();
				}
				End();
				break;
			}
			case Function.GolemSetTarget:
			{
				PhysicsGolem golem = ReadHandle<PhysicsGolem>(0);
				Vector position = ReadVector();
				Vector velocity = ReadVector();
				Quaternion orientation = ReadQuaternion();
				Begin(function);
				golem.SetTarget(position, velocity, orientation);
				End();
				break;
			}
			default:
				_reader.Fail($"{function} is not supported");
				break;
		}
	}

	private void CheckSnapshot(uint worldId, PhysicsWorld physicsWorld)
	{
		_reader.Expect(Record.Snapshot, "after WorldSimulate");
		uint recordedWorld = _reader.ReadValue<uint>();
		if (recordedWorld != worldId)
		{
			_reader.Fail($"the snapshot is of world {recordedWorld}, the replay's of world {worldId}");
		}
		Put(physicsWorld.Time);
		Check("the world's time");

		uint count = _reader.ReadValue<uint>();
		ReadOnlySpan<byte> recorded = _reader.ReadBytes((4L + BodyStateSize) * count);
		List<(uint Id, PhysicsBodyState State)> snapshot = new();
		foreach ((uint id, (uint World, PhysicsBody Body) liveBody) in _bodies)
		{
			if (liveBody.World == worldId)
			{
				PhysicsBodyState state = liveBody.Body.DebugState();
				if (state.Moving)
				{
					snapshot.Add((id, state));
				}
			}
		}
		_maxMovingBodyCount = Math.Max(_maxMovingBodyCount, snapshot.Count);
		for (int snapshotIndex = 0; snapshotIndex < count || snapshotIndex < snapshot.Count; snapshotIndex++)
		{
			ReadOnlySpan<byte> recordedBody = snapshotIndex < count ? recorded.Slice(snapshotIndex * (4 + BodyStateSize), 4 + BodyStateSize) : default;
			uint id = snapshotIndex < count ? (uint)TraceReader.IntAt(recordedBody, 0) : 0;
			if (snapshotIndex >= count || snapshotIndex >= snapshot.Count || id != snapshot[snapshotIndex].Id)
			{
				_reader.Fail($"the moving bodies differ: recorded body {(snapshotIndex < count ? (int)id : -1)}, replayed body " +
					$"{(snapshotIndex < snapshot.Count ? (int)snapshot[snapshotIndex].Id : -1)} ({count} recorded, {snapshot.Count} replayed)");
			}
			PutState(snapshot[snapshotIndex].State);
			_replayedLength = 0;
			for (int fieldIndex = 0; fieldIndex < BodyStateSize / 4; fieldIndex++)
			{
				uint recordedWord = (uint)TraceReader.IntAt(recordedBody, 4 + fieldIndex * 4);
				uint replayedWord = (uint)TraceReader.IntAt(_replayed, fieldIndex * 4);
				if (recordedWord != replayedWord)
				{
					_reader.Fail($"body {id}'s {s_stateFields[fieldIndex]}: recorded {recordedWord:x8}, replayed {replayedWord:x8}");
				}
			}
		}
	}

	private string BeginCallback(Callback callback)
	{
		_reader.Expect(Record.Callback, $"the physics' callback {callback}");
		Callback recorded = (Callback)_reader.ReadValue<byte>();
		if (recorded != callback)
		{
			_reader.Fail($"the recording has callback {(recorded < Callback.Count ? recorded.ToString() : "?")} here, " +
				$"the replay {callback}");
		}
		_callbacksMade[(int)callback]++;
		string outer = _reader.Context;
		_reader.Context = $"{outer} > {callback}";
		return outer;
	}

	private void ReplayCallsUntilAnswer()
	{
		for (;;)
		{
			Record record = (Record)_reader.ReadValue<byte>();
			_reader.RecordCount++;
			if (record == Record.Call)
			{
				ReplayCall();
			}
			else if (record == Record.Answer)
			{
				break;
			}
			else
			{
				_reader.Fail($"a {TraceReader.RecordName(record)} record before the callback's answer");
			}
		}
	}

	private void CheckUser(nint address)
	{
		Put((ulong)(nuint)address);
		Check("a user");
	}

	private void CheckArgument<T>(T argument) where T : unmanaged
	{
		Put(argument);
		Check("an argument");
	}

	public bool CanCollide(IPhysicsObjectUser? firstUser, IPhysicsObjectUser? secondUser)
	{
		string outer = BeginCallback(Callback.Filter);
		CheckUser(AddressOf(firstUser));
		CheckUser(AddressOf(secondUser));
		ReplayCallsUntilAnswer();
		bool result = ReadInt() != 0;
		_reader.Context = outer;
		return result;
	}

	public void ObjectChanged(ReplayUser worldUser, IPhysicsObjectUser? user, PhysicsObjectEvent objectEvent)
	{
		string outer = BeginCallback(Callback.ObjectEvent);
		CheckUser(worldUser.Address);
		CheckUser(AddressOf(user));
		CheckArgument((int)objectEvent);
		ReplayCallsUntilAnswer();
		_reader.Context = outer;
	}

	public void Collided(ReplayUser worldUser, in PhysicsCollision collision)
	{
		string outer = BeginCallback(Callback.Collision);
		CheckUser(worldUser.Address);
		Put((byte)1);
		Check("a structure's presence");
		PutUser(collision.FirstUser);
		PutUser(collision.SecondUser);
		Put(collision.FirstPart);
		Put(collision.SecondPart);
		PutVector(collision.Position);
		PutVector(collision.Normal);
		PutVector(collision.Speed);
		Align();
		Check("a structure argument");
		ReplayCallsUntilAnswer();
		_reader.Context = outer;
	}

	public void PhantomCrossed(ReplayUser phantomUser, IPhysicsObjectUser objectUser, bool entered)
	{
		string outer = BeginCallback(Callback.PhantomEvent);
		CheckUser(phantomUser.Address);
		CheckUser(AddressOf(objectUser));
		CheckArgument(entered ? 1 : 0);
		ReplayCallsUntilAnswer();
		_reader.Context = outer;
	}

	public bool HasPart(ReplayUser shapeUser, uint part)
	{
		string outer = BeginCallback(Callback.PartPresent);
		CheckUser(shapeUser.Address);
		CheckArgument(part);
		ReplayCallsUntilAnswer();
		bool result = ReadInt() != 0;
		_reader.Context = outer;
		return result;
	}

	public void Simulate(ReplayUser controllerUser, float deltaTime)
	{
		string outer = BeginCallback(Callback.ControllerStep);
		CheckUser(controllerUser.Address);
		CheckArgument(deltaTime);
		ReplayCallsUntilAnswer();
		_reader.Context = outer;
	}

	public void Predict(ReplayUser golemUser, float deltaTime, out Vector position, out Vector velocity, out Quaternion orientation)
	{
		string outer = BeginCallback(Callback.RemotePredict);
		CheckUser(golemUser.Address);
		CheckArgument(deltaTime);
		ReplayCallsUntilAnswer();
		position = _reader.ReadVector();
		velocity = _reader.ReadVector();
		orientation = _reader.ReadQuaternion();
		_reader.Context = outer;
	}
}
