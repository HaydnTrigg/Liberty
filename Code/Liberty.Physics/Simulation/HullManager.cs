using Liberty.Physics.Utility;
using Liberty.Platform;

namespace Liberty.Physics.Simulation;

internal class HullManager : HullManagerBase
{
	public bool AreEventsInHull()
	{
		if (SortedSynapses.FindMinValue() - HullValueNextPsi < 0.0f)
		{
			return true;
		}
		else
		{
			return false;
		}
	}

	public void CheckHullSynapses()
	{
		float excessValue;
		int remainingEvents = 100;
		while ((excessValue = SortedSynapses.FindMinValue() - HullValueNextPsi) < 0.0f)
		{
			HullListener listener = (HullListener)SortedSynapses.FindMinElement();
			listener.HullLimitExceededEvent(excessValue);
			if (remainingEvents-- < 0) break;
		}
	}

	public void IncreaseHull(PhysicsTime currentTime, float deltaTime, float gradient, float centerGradient)
	{
		float elapsedTime = currentTime - LastUpdateTime;
		HullValueAtLastUpdate += Gradient * elapsedTime;
		HullCenterValueAtLastUpdate += CenterGradient * elapsedTime;
		LastUpdateTime = currentTime;
		Gradient = gradient * GradientFactor;
		CenterGradient = centerGradient;

		float delta = deltaTime * Gradient;
		HullValueNextPsi = HullValueAtLastUpdate + delta;
	}

	public const float MaxTimeWithoutReset = 10.0f;
	public const float GradientFactor = 1.00001f;

	public void CheckForReset()
	{
		if (LastUpdateTime.Seconds > TimeOfNextReset)
		{
			ResetTimes();
			TimeOfNextReset = FloatConversion.FloatToInt(LastUpdateTime.Seconds + MaxTimeWithoutReset);
		}
	}

	public float InsertSynapse(HullListener synapse, PhysicsTime currentTime, float deltaValidHullTime)
	{
		float timeSinceLastUpdate = currentTime - LastUpdateTime;
		float hullValue = HullValueAtLastUpdate + Gradient * timeSinceLastUpdate;
		synapse._minListIndex = SortedSynapses.Add(synapse, hullValue + deltaValidHullTime);
		return (HullValueAtLastUpdate - HullCenterValueAtLastUpdate) + (Gradient - CenterGradient) * timeSinceLastUpdate;
	}

	public float InsertLazySynapse(HullListener synapse, float deltaValidHullTime)
	{
		float hullValue = HullValueNextPsi;
		synapse._minListIndex = SortedSynapses.Add(synapse, hullValue + deltaValidHullTime);
		return HullCenterValueAtLastUpdate;
	}

	public void RemoveSynapse(HullListener synapse) => SortedSynapses.RemoveElement(synapse._minListIndex);

	public void UpdateSynapse(HullListener synapse, PhysicsTime currentTime, float deltaValidHullTime)
	{
		SortedSynapses.RemoveElement(synapse._minListIndex);
		float timeSinceLastUpdate = currentTime - this.LastUpdateTime;
		float hullValue = HullValueAtLastUpdate + Gradient * timeSinceLastUpdate;
		synapse._minListIndex = SortedSynapses.Add(synapse, hullValue + deltaValidHullTime);
	}

	public float GetAngularHullTime(PhysicsTime currentTime) =>
		(currentTime - LastUpdateTime) * (Gradient - CenterGradient) + (HullValueAtLastUpdate - HullCenterValueAtLastUpdate);

	public void InitializeHullForSimulation()
	{
	}

	public void ExitHullForSimulation(PhysicsTime currentTime)
	{
		HullValueAtLastUpdate += Gradient * (currentTime - LastUpdateTime);
		HullCenterValueAtLastUpdate += CenterGradient * (currentTime - LastUpdateTime);
		Gradient = 0.0f;
		CenterGradient = 0.0f;
		ResetTimes();
	}

	public void JumpAddHull(float deltaHullValue, float deltaCenterValue)
	{
		HullValueAtLastUpdate = HullValueNextPsi = HullValueNextPsi + deltaHullValue;
		HullCenterValueAtLastUpdate += deltaCenterValue;
		Gradient = 0.0f;
		CenterGradient = 0.0f;
	}

	internal HullManager() { }

	public void DeleteHullManager()
	{
		while (SortedSynapses.HasElements())
		{
			HullListener listener = (HullListener)SortedSynapses.FindMinElement();
			listener.HullManagerIsGoingToBeDeletedEvent();
		}
	}

	private void ResetTimes()
	{
		float valueShift = -HullValueAtLastUpdate;
		float centerValueShift = -HullCenterValueAtLastUpdate;
		MinListEnumerator listenerEnumerator = new MinListEnumerator(SortedSynapses);

		while (listenerEnumerator.HasNextElement())
		{
			ref MinListElement listElement = ref listenerEnumerator.GetNextElementHeader();
			HullListener listener = (HullListener)listElement.Element;
			listElement.Value += valueShift;
			listener.HullManagerIsReset(valueShift, centerValueShift);
		}
		SortedSynapses.MinValue += valueShift;
		HullValueAtLastUpdate = 0.0f;
		HullCenterValueAtLastUpdate = 0.0f;
		HullValueNextPsi += valueShift;
	}
}
