using System.Diagnostics;
using System;
using Liberty.Physics.Collisions;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class LongTermImpactSolver : ContactSituation
{
	public short IndexInFrictionSystem;
	public short ImpactsWhileSystem;
	public bool CollisionTimeIsValid;
	public bool FrictionIsBroken;

	public struct ImpactData
	{
		public float RescueSpeedAddon;
		public float DistanceReachedInTime;
		public float PercentEnergyConservation;
	}
	public ImpactData Impact;

	public struct FrictionData
	{
		public FixedArray2<FrictionInfoForCore> FrictionInfos;
		public int HasNegativePullSince;
		public float GapLength;
	}
	public FrictionData Friction;

	public float VirtualMass;
	public float InverseVirtualMass;

	public FixedArray2<Core?> ContactCores;

	public FixedArray2<FloatPoint> FrictionSpanVectors;

	public FixedArray2<FloatPoint> ContactPointCoreSpace;
	public FixedArray2<FloatPoint> ContactCrossNormalCoreSpace;

	public void InitializeTemporaryContactInfo() { ImpactsWhileSystem = 0; CollisionTimeIsValid = false; FrictionIsBroken = false; }

	public LongTermImpactSolver() { InitializeTemporaryContactInfo(); }

	public float GetClosingSpeed()
	{
		float result = 0.0f;
		Core? firstCore;
		if ((firstCore = this.ContactCores[0]) != null)
		{
			result = (firstCore.Speed.DotProduct(in this.SurfaceNormal) +
				firstCore.RotationSpeed.DotProduct(in this.ContactCrossNormalCoreSpace[0]));
		}

		Core? secondCore;
		if ((secondCore = this.ContactCores[1]) != null)
		{
			result -= secondCore.Speed.DotProduct(in this.SurfaceNormal) +
				secondCore.RotationSpeed.DotProduct(in this.ContactCrossNormalCoreSpace[1]);
		}
		return result;
	}

	public static void DoImpactOfTwoObjects(MinDistance mindist, RealObject firstObject, RealObject secondObject)
	{
		FrictionSystem? affectedFrictionSystem = null;
		bool hasNewContact = false;

		Core firstCore = firstObject.GetCore();
		Core secondCore = secondObject.GetCore();
		SimulationUnit survivingSimulationUnit;
		if (firstObject.GetMovementState() >= MovementType.NotSimulated)
		{
			survivingSimulationUnit = firstCore.SimulationUnitOfCore;
		}
		else
		{
			survivingSimulationUnit = secondCore.SimulationUnitOfCore;
		}

		ContactPoint? contactPoint = mindist.TryToGenerateManagedFriction(ref affectedFrictionSystem, ref hasNewContact, survivingSimulationUnit, true);
		Debug.Assert(contactPoint != null && affectedFrictionSystem != null);
		LongTermImpactSolver longTermSolver = contactPoint.GetContactInfo();

		PhysicsTime nowTime = default, lastTime = default;
		FrictionCorePair? corePair = affectedFrictionSystem.FindPairOfCores(firstCore, secondCore);
		Debug.Assert(corePair != null);
		nowTime = mindist.GetEnvironment().GetCurrentTime();
		lastTime = corePair.LastImpactTime;
		corePair.LastImpactTime = nowTime;
		PhysicsEnvironment environment = mindist.GetEnvironment();

		Core?[] pushedCores = new Core?[2];

		float rescueSpeedAddon = contactPoint.GetRescueSpeedImpact(firstObject.GetEnvironment());

		longTermSolver.DoImpactLongTerm(pushedCores, rescueSpeedAddon, contactPoint);

		FloatPoint speedForCallback = default;
		speedForCallback.Set(in longTermSolver.Speed);
		if (secondCore.PhysicallyUnmovable)
		{
			speedForCallback.Multiply(-1.0f);
		}

		{
			ImpactSystem impactSystem = new ImpactSystem(corePair.Cores[0].Environment, affectedFrictionSystem);
			impactSystem.InitializeAndSolveImpactSystem(mindist, corePair, contactPoint);
		}

		CollisionEvent collisionEvent = new CollisionEvent { ContactSituation = longTermSolver };
		collisionEvent.TimeSinceLastCollision = nowTime - lastTime;

		longTermSolver.Speed.Set(in speedForCallback);
		environment.FireEventPostCollision(collisionEvent);
	}

	public void DoImpactLongTerm(Span<Core?> pushedCores, float rescueSpeedAddon, ContactPoint contactPoint)
	{
		scoped ImpactSolver impactSolver = default;
		FloatPoint flippedSurfaceNormal = default;
		Core? firstContactCore = ContactCores[0];
		Core? secondContactCore = ContactCores[1];
		if (secondContactCore == null)
		{
			Debug.Assert(firstContactCore != null);
			impactSolver.Cores[0] = Objects[1].GetCore();
			impactSolver.Cores[1] = firstContactCore;

			impactSolver.FirstObjectPoint = ref ContactPointCoreSpace[1];
			impactSolver.SecondObjectPoint = ref ContactPointCoreSpace[0];
			flippedSurfaceNormal.SetNegative(in SurfaceNormal);
			impactSolver.SurfaceNormal = ref flippedSurfaceNormal;
		}
		else
		{
			impactSolver.Cores[0] = firstContactCore ?? Objects[0].GetCore();
			impactSolver.Cores[1] = secondContactCore;
			impactSolver.FirstObjectPoint = ref ContactPointCoreSpace[0];
			impactSolver.SecondObjectPoint = ref ContactPointCoreSpace[1];
			impactSolver.SurfaceNormal = ref SurfaceNormal;
		}
		impactSolver.Speed = ref Speed;
		impactSolver.PercentEnergyConservation = this.Impact.PercentEnergyConservation;

		impactSolver.GetCosSinForImpact(contactPoint._realFrictionFactor, this.Impact.PercentEnergyConservation, ref impactSolver.CosFriction, ref impactSolver.SinFriction);
		impactSolver.DoImpact(pushedCores, true, ImpactsWhileSystem, rescueSpeedAddon);
	}
}
