using System;
using Liberty.Physics.Simulation;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Collisions;

internal class MinDistanceBase : Collision, ISerialNumbered
{
	protected internal CollisionType NextEventType;
	private uint _synapseSortFlagBits;
	protected internal uint SynapseSortFlag
	{
		get => _synapseSortFlagBits;
		set => _synapseSortFlagBits = value & 0x3;
	}

	public bool IsInPhantomSet;
	public MinDistanceFunction Function;
	public MinDistanceRecalculationResult RecalculationResult;
	public bool DisableHalfspaceOptimization;
	public MinDistanceStatus Status;
	private uint _collisionDistanceSelectorBits;
	public uint CollisionDistanceSelector
	{
		get => _collisionDistanceSelectorBits;
		set => _collisionDistanceSelectorBits = value & 0xff;
	}

	public int SerialNumber;
	int ISerialNumbered.SerialNumber => SerialNumber;

	public readonly Synapse[] Synapses = { new RealSynapse(), new RealSynapse() };
	public float SumExtraRadius;

	public float Length;
	public float ContactDotCenterDifference;
	public float SumAngularHullTime;

	public FloatPoint ContactPlane;

	public Synapse GetMinDistanceSynapse(int synapseIndex) { return Synapses[synapseIndex]; }

	public float GetLength() { return Length; }

	public MinDistanceBase(ICollisionDelegator delegator) : base(delegator)
	{
		NextEventType = CollisionType.None;
		SynapseSortFlag = 0;
		RecalculationResult = MinDistanceRecalculationResult.Success;
		IsInPhantomSet = false;
		Status = MinDistanceStatus.Uninitialized;
		Function = MinDistanceFunction.Collision;
		CollisionDistanceSelector = MinDistanceSettings.MaxStepsForCollisionDistanceDecrease - 1;
		DisableHalfspaceOptimization = false;
		SumAngularHullTime = 0.0f;
		MinListIndex = MinList.Unused;
		SerialNumber = 0;
	}

	public override void GetObjects(Span<RealObject> objectsOut)
	{
		objectsOut[0] = GetMinDistanceSynapse(0).GetObject();
		objectsOut[1] = GetMinDistanceSynapse(1).GetObject();
	}

	public override void GetLedges(Span<CompactLedge> ledgesOut)
	{
		ledgesOut[0] = GetMinDistanceSynapse(0).Edge.GetCompactLedge();
		ledgesOut[1] = GetMinDistanceSynapse(1).Edge.GetCompactLedge();
	}
}
