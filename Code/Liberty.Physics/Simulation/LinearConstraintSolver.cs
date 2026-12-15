using System;
using Liberty.Physics.Utility;

namespace Liberty.Physics.Simulation;

internal class LinearConstraintSolver
{
	internal float _solverEpsilon;
	internal float _gaussEpsilon;
	internal float _testEpsilon;
	internal float _maxStepLength;
	internal float[] _fullMatrix = [];
	internal float[] _fullDesiredVector = [];
	internal float[] _residual = [];
	internal float[] _fullResultVector = [];
	internal float[] _deltaResult = [];
	internal float[] _acceleration = [];
	internal float[] _deltaAcceleration = [];
	internal float[] _resetResult = [];
	internal float[] _resetAcceleration = [];
	internal int[] _activesInactivesIgnored = [];
	internal int _variableCount;
	internal int _alignedSize;
	internal int _activeCount;
	internal int _firstIgnoredIndex;
	internal int _firstPermuteIndex;
	internal int _secondPermuteIndex;
	internal int _firstPermuteIgnored;
	internal int _secondPermuteIgnored;
	internal SubSolverStatus _subSolverStatus;
	internal IncrementalLuMatrix _luSubSolver = new IncrementalLuMatrix();
	internal GreatMatrixManyZero _subSolverMatrix = new GreatMatrixManyZero();
	internal GreatMatrixManyZero _fullSolverMatrix = new GreatMatrixManyZero();
	internal GreatMatrixManyZero _inverseMatrix = new GreatMatrixManyZero();

	public const int MaxSteps = 250;
	public const int NumericTestInterval = 7;

	private void CalculateNonActiveDeltaAcceleration()
	{
		int variableIndex, activeIndex;
		for (variableIndex = _activeCount; variableIndex < _variableCount; variableIndex++)
		{
			float sum = 0.0f;
			int fullRow = _activesInactivesIgnored[variableIndex];
			float[] matrixValues = _fullSolverMatrix.MatrixValues;
			int rowStart = fullRow * _alignedSize;
			int fullIndex;
			for (activeIndex = 0; activeIndex < _activeCount; activeIndex++)
			{
				fullIndex = _activesInactivesIgnored[activeIndex];
				sum += _deltaResult[fullIndex] * matrixValues[rowStart + fullIndex];
			}
			fullIndex = _activesInactivesIgnored[_firstIgnoredIndex];
			sum += matrixValues[rowStart + fullIndex] * 1.0f;
			_deltaAcceleration[fullRow] = sum;
		}
	}

	private void CalculateResidual()
	{
		for (int row = 0; row < _variableCount; row++)
		{
			float sum = AlignedRowOperations.LargeDotProduct(_fullMatrix, row * _alignedSize, _fullResultVector, 0, _variableCount, true);
			_residual[row] = sum - _fullDesiredVector[row];
		}
	}

	private bool NumericalStabilityOk()
	{
		CalculateResidual();
		int subIndex;
		float error;
		for (subIndex = 0; subIndex < _activeCount; subIndex++)
		{
			error = MathF.Abs(_residual[_activesInactivesIgnored[subIndex]]);
			if (error > _testEpsilon)
			{
				return false;
			}
		}
		for (subIndex = _activeCount; subIndex < _variableCount; subIndex++)
		{
			error = MathF.Abs(_residual[_activesInactivesIgnored[subIndex]] - _acceleration[_activesInactivesIgnored[subIndex]]);
			if (error > _testEpsilon)
			{
				return false;
			}
		}
		return true;
	}

	private void AllocateMemory()
	{
		_activesInactivesIgnored = new int[_alignedSize];

		_acceleration = new float[_alignedSize];
		_deltaAcceleration = new float[_alignedSize];
		_deltaResult = new float[_alignedSize];
		_resetResult = new float[_alignedSize];
		_resetAcceleration = new float[_alignedSize];

		_luSubSolver.LMatrix = new float[_alignedSize * _variableCount];
		_luSubSolver.UMatrix = new float[_alignedSize * _variableCount];
		_luSubSolver.InputVector = new float[_alignedSize];
		_luSubSolver.OutputVector = new float[_alignedSize];
		_luSubSolver.TemporaryVector = new float[_alignedSize];
		_luSubSolver.MultiplicandVector = new float[_alignedSize];

		_subSolverMatrix.MatrixValues = new float[_alignedSize * _variableCount];
		_subSolverMatrix.DesiredVector = new float[_alignedSize];
		_subSolverMatrix.ResultVector = new float[_alignedSize];

		_inverseMatrix.MatrixValues = new float[_alignedSize * _variableCount];
		_inverseMatrix.DesiredVector = new float[_alignedSize];
		_inverseMatrix.ResultVector = new float[_alignedSize];
	}

	public ResultCode InitializeAndSolve(float[] matrix, float[] desiredVector, float[] resultVector, int variableCount, int initialActiveCount)
	{
		_variableCount = variableCount;
		_alignedSize = (int)((uint)(_variableCount + AlignedRowOperations.BlockSize - 1) & AlignedRowOperations.BlockMask);

		AllocateMemory();

		_activeCount = 0;
		_firstIgnoredIndex = 0;
		_solverEpsilon = 1E-7f;
		_gaussEpsilon = _solverEpsilon;
		_testEpsilon = _solverEpsilon * 1000.0f;
		_subSolverStatus = SubSolverStatus.Usable;
		_maxStepLength = 10000;

		_luSubSolver.AlignedRowLength = _alignedSize;
		_luSubSolver.SubSize = 0;
		_luSubSolver.MatrixEpsilon = _solverEpsilon * 10;

		_residual = _luSubSolver.TemporaryVector;

		_subSolverMatrix.MatrixEpsilon = _gaussEpsilon;

		_inverseMatrix.MatrixEpsilon = _solverEpsilon;

		_fullSolverMatrix.Columns = variableCount;
		_fullSolverMatrix.AlignedRowLength = _alignedSize;
		_fullSolverMatrix.MatrixValues = matrix;
		_fullSolverMatrix.DesiredVector = _deltaResult;
		_fullSolverMatrix.ResultVector = _deltaAcceleration;
		_fullSolverMatrix.MatrixEpsilon = _solverEpsilon;

		int variableIndex;
		for (variableIndex = 0; variableIndex < _alignedSize; variableIndex++)
		{
			_activesInactivesIgnored[variableIndex] = variableIndex;
			resultVector[variableIndex] = 0.0f;
			_acceleration[variableIndex] = -desiredVector[variableIndex];
		}

		_fullMatrix = matrix;
		_fullDesiredVector = desiredVector;
		_fullResultVector = resultVector;

		_firstPermuteIndex = 0;
		_secondPermuteIndex = 0;
		_firstPermuteIgnored = 0;
		_secondPermuteIgnored = 0;

		StartupSetup(initialActiveCount);
		ResultCode result = Solve();

		return result;
	}

	private void DecrementSubSolver(int subIndex)
	{
		if (_subSolverStatus == SubSolverStatus.Usable)
		{
			if (_luSubSolver.DecrementLU(subIndex) != ResultCode.Success)
			{
				_subSolverStatus = SubSolverStatus.JustFailed;
			}
		}
		else
		{
			_luSubSolver.SubSize--;
		}
	}

	private void IncrementSubSolver()
	{
		int activeIndex;
		int newVariableFullIndex = _activesInactivesIgnored[_activeCount - 1];
		if (_subSolverStatus == SubSolverStatus.Usable)
		{
			for (activeIndex = 0; activeIndex < _activeCount; activeIndex++)
			{
				_luSubSolver.UMatrix[_luSubSolver.SubSize * _luSubSolver.AlignedRowLength + activeIndex] = _fullMatrix[newVariableFullIndex * _alignedSize + _activesInactivesIgnored[activeIndex]];
			}
			for (activeIndex = 0; activeIndex < _activeCount - 1; activeIndex++)
			{
				_luSubSolver.InputVector[activeIndex] = _fullMatrix[_alignedSize * _activesInactivesIgnored[activeIndex] + newVariableFullIndex];
			}
			if (_luSubSolver.IncrementLU() != ResultCode.Success)
			{
				_subSolverStatus = SubSolverStatus.JustFailed;
			}
		}
		else
		{
			_luSubSolver.SubSize++;
		}
	}

	private void DoALittleRandomPermutation()
	{
		if (_activeCount < 2)
		{
			return;
		}

		_firstPermuteIndex += 1;
		_secondPermuteIndex += 2;

		while (_firstPermuteIndex >= _activeCount)
		{
			_firstPermuteIndex -= _activeCount;
		}
		while (_secondPermuteIndex >= _activeCount)
		{
			_secondPermuteIndex -= _activeCount;
		}
		SwapVariables(_firstPermuteIndex, _secondPermuteIndex);

		_firstPermuteIgnored += 1;
		_secondPermuteIgnored += 2;

		int freeSpace = _variableCount - _firstIgnoredIndex - 1;
		if (freeSpace < 2)
		{
			return;
		}
		while (_firstPermuteIgnored >= freeSpace)
		{
			_firstPermuteIgnored -= freeSpace;
		}
		while (_secondPermuteIgnored >= freeSpace)
		{
			_secondPermuteIgnored -= freeSpace;
		}
		SwapVariables(_firstPermuteIgnored + _firstIgnoredIndex + 1, _secondPermuteIgnored + _firstIgnoredIndex + 1);
	}

	private void MoveNotNecessaryActivesToInactives()
	{
		int activeIndex;
		for (activeIndex = 0; activeIndex < _activeCount; activeIndex++)
		{
			if (_fullResultVector[_activesInactivesIgnored[activeIndex]] < _solverEpsilon)
			{
				_fullResultVector[_activesInactivesIgnored[activeIndex]] = 0.0f;
				SwapVariables(activeIndex, _activeCount - 1);
				_activeCount--;
				DecrementSubSolver(activeIndex);
				activeIndex--;
			}
		}
	}

	private void IncreaseStepCount(ref int stepCount)
	{
		(stepCount)++;
	}

	private enum SolverStep
	{
		PerformFullSetup,
		StabilityTested,
		MoveIgnoredToActive,
		MoveIgnoredToInactive,
		NextStep,
	}

	private ResultCode Solve()
	{
		int fullIndex;
		int stepCount = 0;
		int zeroStepCount = 0;
		bool didRealStep = false;
		int stepsToStabilityTest = NumericTestInterval;

		float solverEpsilon = _solverEpsilon;

		while (true)
		{
			if (didRealStep)
			{
				IncreaseStepCount(ref stepCount);
			}
			if (stepCount > MaxSteps)
			{
				return ResultCode.Fault;
			}
			int limitingVariable = 0;

			SolverStep step;
			if (stepsToStabilityTest == 0)
			{
				if ((!NumericalStabilityOk()))
				{
					step = SolverStep.PerformFullSetup;
				}
				else
				{
					stepsToStabilityTest = NumericTestInterval;
					step = SolverStep.StabilityTested;
				}
			}
			else
			{
				stepsToStabilityTest--;
				step = SolverStep.StabilityTested;
			}

			while (step == SolverStep.PerformFullSetup || step == SolverStep.StabilityTested)
			{
				if (step == SolverStep.PerformFullSetup)
				{
					IncreaseStepCount(ref stepCount);
					if (stepCount > MaxSteps)
					{
						return ResultCode.Fault;
					}
					zeroStepCount = 0;
					if (FullSetup() == ResultCode.Fault)
					{
						return ResultCode.Fault;
					}
					stepsToStabilityTest = NumericTestInterval;
				}

				if (_firstIgnoredIndex >= _variableCount)
				{
					return ResultCode.Success;
				}

				int ignoredFullIndex = _activesInactivesIgnored[_firstIgnoredIndex];

				if ((_subSolverStatus > SubSolverStatus.Usable))
				{
					if ((_subSolverStatus == SubSolverStatus.Unusable) && didRealStep)
					{
						DoALittleRandomPermutation();
						if (SetupLUSolver() == ResultCode.Success)
						{
							_subSolverStatus = SubSolverStatus.Usable;
						}
					}
					else
					{
						_subSolverStatus = SubSolverStatus.Unusable;
					}
				}

				if (MathF.Abs(_acceleration[ignoredFullIndex]) < solverEpsilon)
				{
					limitingVariable = _firstIgnoredIndex;
					if (MathF.Abs(_fullResultVector[ignoredFullIndex]) < solverEpsilon)
					{
						step = SolverStep.MoveIgnoredToInactive;
					}
					else
					{
						step = SolverStep.MoveIgnoredToActive;
					}
					continue;
				}

				if (_acceleration[ignoredFullIndex] < 0.0f)
				{
					float smallestStep;

					if (CalculateStepDirection() == ResultCode.Fault)
					{
						step = SolverStep.PerformFullSetup;
						continue;
					}
					_deltaResult[ignoredFullIndex] = 1.0f;

					CalculateNonActiveDeltaAcceleration();

					int subIndex;
					for (subIndex = 0; subIndex < _activeCount; subIndex++)
					{
						int activeFullIndex = _activesInactivesIgnored[subIndex];
						_deltaAcceleration[activeFullIndex] = 0.0f;
					}

					if (-_acceleration[ignoredFullIndex] < _deltaAcceleration[ignoredFullIndex] * _maxStepLength)
					{
						smallestStep = -_acceleration[ignoredFullIndex] / _deltaAcceleration[ignoredFullIndex];
						limitingVariable = _firstIgnoredIndex;
					}
					else
					{
						limitingVariable = -1;
						smallestStep = NumericLimits.DoubleMax;
					}

					bool limitingVariableFound = false;
					for (subIndex = 0; subIndex < _activeCount; subIndex++)
					{
						fullIndex = _activesInactivesIgnored[subIndex];
						float deltaResult = _deltaResult[fullIndex];
						if (deltaResult < -solverEpsilon)
						{
							float localStep = -_fullResultVector[fullIndex] / deltaResult;
							if ((MathF.Abs(localStep) < solverEpsilon) && (_fullResultVector[fullIndex] < solverEpsilon))
							{
								limitingVariable = subIndex;
								smallestStep = localStep;
								limitingVariableFound = true;
								break;
							}
							if (localStep < smallestStep + solverEpsilon)
							{
								smallestStep = localStep;
								limitingVariable = subIndex;
							}
						}
					}

					if (!limitingVariableFound)
					{
						for (subIndex = _activeCount; subIndex < _firstIgnoredIndex; subIndex++)
						{
							fullIndex = _activesInactivesIgnored[subIndex];
							float deltaAcceleration = _deltaAcceleration[fullIndex];
							if (deltaAcceleration < -_solverEpsilon)
							{
								float localStep = -_acceleration[fullIndex] / deltaAcceleration;
								if (localStep < smallestStep - solverEpsilon)
								{
									smallestStep = localStep;
									limitingVariable = subIndex;
								}
							}
						}

						if (smallestStep < 0.0f)
						{
							smallestStep = 0.0f;
						}

						if (limitingVariable < 0)
						{
							return ResultCode.Fault;
						}
					}

					if (smallestStep > _maxStepLength)
					{
						step = SolverStep.PerformFullSetup;
						continue;
					}
					if (smallestStep < _solverEpsilon)
					{
						zeroStepCount++;
						if (zeroStepCount > (_variableCount >> 1) + 2)
						{
							step = SolverStep.PerformFullSetup;
							continue;
						}
					}
					else
					{
						zeroStepCount = 0;
					}
					didRealStep = true;
					UpdateStepValues(smallestStep);

					if (limitingVariable < _activeCount)
					{
						int limitingFullIndex = _activesInactivesIgnored[limitingVariable];
						_fullResultVector[limitingFullIndex] = 0.0f;
						_activeCount--;
						SwapVariables(_activeCount, limitingVariable);
						DecrementSubSolver(limitingVariable);
						step = SolverStep.NextStep;
						continue;
					}
					if (limitingVariable < _firstIgnoredIndex)
					{
						if (smallestStep > _solverEpsilon)
						{
							MoveNotNecessaryActivesToInactives();
						}

						int limitingFullIndex = _activesInactivesIgnored[limitingVariable];
						_acceleration[limitingFullIndex] = 0.0f;
						SwapVariables(_activeCount, limitingVariable);
						_activeCount++;
						IncrementSubSolver();
						step = SolverStep.NextStep;
						continue;
					}
					step = SolverStep.MoveIgnoredToActive;
					continue;
				}
				step = SolverStep.MoveIgnoredToInactive;
			}

			if (step == SolverStep.MoveIgnoredToActive)
			{
				MoveNotNecessaryActivesToInactives();
				int limitingFullIndex = _activesInactivesIgnored[limitingVariable];
				_acceleration[limitingFullIndex] = 0.0f;
				if (_fullResultVector[limitingFullIndex] < 0.0f)
				{
					_fullResultVector[limitingFullIndex] = 0.0f;
				}
				SwapVariables(_activeCount, limitingVariable);
				_firstIgnoredIndex++;
				_activeCount++;
				if (_firstIgnoredIndex < _variableCount)
				{
					IncrementSubSolver();
				}
				else
				{
					stepsToStabilityTest = 0;
				}
			}
			else if (step == SolverStep.MoveIgnoredToInactive)
			{
				didRealStep = false;
				int ignoredIndex = _activesInactivesIgnored[_firstIgnoredIndex];

				_fullResultVector[ignoredIndex] = 0.0f;
				if (_acceleration[ignoredIndex] < 0.0f)
				{
					_acceleration[ignoredIndex] = 0.0f;
				}
				_firstIgnoredIndex++;
				if (_firstIgnoredIndex >= _variableCount)
				{
					stepsToStabilityTest = 0;
				}
			}
		}
	}

	private void SwapVariables(int firstSubIndex, int secondSubIndex)
	{
		int secondFullIndex, firstFullIndex;
		secondFullIndex = _activesInactivesIgnored[secondSubIndex];
		firstFullIndex = _activesInactivesIgnored[firstSubIndex];
		_activesInactivesIgnored[firstSubIndex] = secondFullIndex;
		_activesInactivesIgnored[secondSubIndex] = firstFullIndex;
	}

	private void UpdateStepValues(float stepSize)
	{
		int variableIndex;
		for (variableIndex = 0; variableIndex < _variableCount; variableIndex++)
		{
			_acceleration[variableIndex] = _acceleration[variableIndex] + stepSize * _deltaAcceleration[variableIndex];
			_fullResultVector[variableIndex] = _fullResultVector[variableIndex] + stepSize * _deltaResult[variableIndex];
		}

		for (variableIndex = _activeCount; variableIndex < _firstIgnoredIndex; variableIndex++)
		{
			if (_acceleration[_activesInactivesIgnored[variableIndex]] < 0.0f)
			{
				_acceleration[_activesInactivesIgnored[variableIndex]] = 0.0f;
			}
		}
		for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
		{
			if (_fullResultVector[_activesInactivesIgnored[variableIndex]] < 0.0f)
			{
				_fullResultVector[_activesInactivesIgnored[variableIndex]] = 0.0f;
			}
		}
	}

	private ResultCode CalculateStepDirection()
	{
		int subIndex, activeIndex;
		for (subIndex = 0; subIndex < _alignedSize; subIndex++)
		{
			_deltaResult[subIndex] = 0.0f;
		}

		if (_activeCount == 0)
		{
			return ResultCode.Success;
		}

		ResultCode result = ResultCode.Fault;

		if (_subSolverStatus == SubSolverStatus.Usable)
		{
			int ignoredIndex = _activesInactivesIgnored[_firstIgnoredIndex];

			for (activeIndex = 0; activeIndex < _activeCount; activeIndex++)
			{
				int fullIndex = _activesInactivesIgnored[activeIndex];
				_luSubSolver.InputVector[activeIndex] = -_fullMatrix[fullIndex * _alignedSize + ignoredIndex];
			}
			_luSubSolver.SolveLinearEquation();
			result = ResultCode.Success;
		}
		else
		{
			_subSolverMatrix.Columns = _activeCount;
			_subSolverMatrix.CalculateAlignedRowLength();
			int ignoredIndex = _activesInactivesIgnored[_firstIgnoredIndex];

			for (subIndex = 0; subIndex < _activeCount; subIndex++)
			{
				int fullIndex = _activesInactivesIgnored[subIndex];
				_subSolverMatrix.DesiredVector[subIndex] = -_fullMatrix[fullIndex * _alignedSize + ignoredIndex];

				int column;
				for (column = 0; column < _activeCount; column++)
				{
					int columnFullIndex = _activesInactivesIgnored[column];
					_subSolverMatrix.MatrixValues[subIndex * _subSolverMatrix.AlignedRowLength + column] = _fullMatrix[fullIndex * _alignedSize + columnFullIndex];
				}
			}
			result = _subSolverMatrix.Solve();
			for (subIndex = 0; subIndex < _activeCount; subIndex++)
			{
				_luSubSolver.OutputVector[subIndex] = _subSolverMatrix.ResultVector[subIndex];
			}
		}

		for (subIndex = 0; subIndex < _activeCount; subIndex++)
		{
			_deltaResult[_activesInactivesIgnored[subIndex]] = _luSubSolver.OutputVector[subIndex];
		}

		_deltaResult[_activesInactivesIgnored[_firstIgnoredIndex]] = 1.0f;

		return result;
	}

	private ResultCode SetupLUSolver()
	{
		int activeIndex;
		for (activeIndex = 0; activeIndex < _activeCount; activeIndex++)
		{
			int fullIndex = _activesInactivesIgnored[activeIndex];
			_luSubSolver.InputVector[activeIndex] = _fullDesiredVector[fullIndex];
			int sourceStart = fullIndex * _alignedSize;
			int targetStart = activeIndex * _luSubSolver.AlignedRowLength;
			for (int column = 0; column < _activeCount; column++)
			{
				int columnFullIndex = _activesInactivesIgnored[column];
				_luSubSolver.UMatrix[targetStart + column] = _fullMatrix[sourceStart + columnFullIndex];
			}
		}

		return _luSubSolver.LUDecompositionWithPivoting();
	}

	private void SortActivesByResultDescending()
	{
		int currentIndex = 0;
		int nextIndex;
		while (true)
		{
			nextIndex = currentIndex + 1;
			if (nextIndex >= _activeCount)
			{
				break;
			}
			if (_fullResultVector[_activesInactivesIgnored[currentIndex]] < _fullResultVector[_activesInactivesIgnored[nextIndex]])
			{
				SwapVariables(currentIndex, nextIndex);
				int backIndex = currentIndex;
				while ((backIndex > 0) && (_fullResultVector[_activesInactivesIgnored[backIndex - 1]] < _fullResultVector[_activesInactivesIgnored[backIndex]]))
				{
					SwapVariables(backIndex, backIndex - 1);
					backIndex--;
				}
			}
			currentIndex = nextIndex;
		}
	}

	private void CalculateSetupValues()
	{
		_fullSolverMatrix.ResultVector = _resetAcceleration;
		_fullSolverMatrix.DesiredVector = _resetResult;
		_fullSolverMatrix.MultiplyAligned();
		_fullSolverMatrix.ResultVector = _deltaAcceleration;
		_fullSolverMatrix.DesiredVector = _deltaResult;

		int variableIndex;
		{
			for (variableIndex = 0; variableIndex < _variableCount; variableIndex++)
			{
				_resetAcceleration[variableIndex] -= _fullDesiredVector[variableIndex];
			}
		}

		for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
		{
			_resetAcceleration[_activesInactivesIgnored[variableIndex]] = 0.0f;
		}

		for (variableIndex = _variableCount - 1; variableIndex >= 0; variableIndex--)
		{
			_acceleration[variableIndex] = _resetAcceleration[variableIndex];
			_fullResultVector[variableIndex] = _resetResult[variableIndex];
		}
	}

	private void StartupSetup(int initialActiveCount)
	{
		_activeCount = initialActiveCount;
		_firstIgnoredIndex = initialActiveCount;
		_luSubSolver.SubSize = _activeCount;

		int variableIndex;
		for (variableIndex = 0; variableIndex < _alignedSize; variableIndex++)
		{
			_resetResult[variableIndex] = 0.0f;
		}
		if (SetupLUSolver() == ResultCode.Success)
		{
			_subSolverStatus = SubSolverStatus.Usable;

			bool fastSetupFailed = false;
			bool repeatSolve = true;
			while (repeatSolve)
			{
				repeatSolve = false;
				_luSubSolver.SolveLinearEquation();
				for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
				{
					int fullIndex = _activesInactivesIgnored[variableIndex];
					_resetResult[fullIndex] = _luSubSolver.OutputVector[variableIndex];
				}
				CalculateSetupValues();

				for (variableIndex = _activeCount - 1; variableIndex >= 0; variableIndex--)
				{
					int fullIndex = _activesInactivesIgnored[variableIndex];
					if (_fullResultVector[fullIndex] < 0.0f)
					{
						_fullResultVector[fullIndex] = 0.0f;
						_resetResult[fullIndex] = 0.0f;
						_activeCount--;
						_firstIgnoredIndex--;
						SwapVariables(_activeCount, variableIndex);
						DecrementSubSolver(variableIndex);
						if (_subSolverStatus > SubSolverStatus.Usable)
						{
							for (variableIndex = 0; variableIndex < _variableCount; variableIndex++)
							{
								_acceleration[variableIndex] = 0.0f;
								_fullResultVector[variableIndex] = 0.0f;
							}
							fastSetupFailed = true;
						}
						else
						{
							for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
							{
								fullIndex = _activesInactivesIgnored[variableIndex];
								_luSubSolver.InputVector[variableIndex] = _fullDesiredVector[fullIndex];
							}
							repeatSolve = true;
						}
						break;
					}
				}
			}
			if (!fastSetupFailed)
			{
				return;
			}
		}
		_activeCount = 0;
		_firstIgnoredIndex = 0;
		_luSubSolver.SubSize = 0;
	}

	private ResultCode FullSetup()
	{
		int variableIndex;
		_luSubSolver.SubSize = _activeCount;

		for (variableIndex = 0; variableIndex < _alignedSize; variableIndex++)
		{
			_resetResult[variableIndex] = 0.0f;
		}

		DoALittleRandomPermutation();
		if (SetupLUSolver() == ResultCode.Success)
		{
			_subSolverStatus = SubSolverStatus.Usable;
			_luSubSolver.SolveLinearEquation();
			for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
			{
				int fullIndex = _activesInactivesIgnored[variableIndex];
				_resetResult[fullIndex] = _luSubSolver.OutputVector[variableIndex];
			}
		}
		else
		{
			_subSolverStatus = SubSolverStatus.JustFailed;

			SortActivesByResultDescending();
			DoALittleRandomPermutation();

			_subSolverMatrix.Columns = _activeCount;
			_subSolverMatrix.CalculateAlignedRowLength();

			for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
			{
				int fullIndex = _activesInactivesIgnored[variableIndex];
				_subSolverMatrix.DesiredVector[variableIndex] = _fullDesiredVector[fullIndex];

				int column;
				for (column = 0; column < _activeCount; column++)
				{
					int columnFullIndex = _activesInactivesIgnored[column];
					_subSolverMatrix.MatrixValues[variableIndex * _subSolverMatrix.AlignedRowLength + column] = _fullMatrix[fullIndex * _alignedSize + columnFullIndex];
				}
			}
			ResultCode result = _subSolverMatrix.Solve();

			if (result != ResultCode.Success)
			{
				return result;
			}

			for (variableIndex = 0; variableIndex < _activeCount; variableIndex++)
			{
				int fullIndex = _activesInactivesIgnored[variableIndex];
				_resetResult[fullIndex] = _subSolverMatrix.ResultVector[variableIndex];
			}
		}

		CalculateSetupValues();

		if (FullSetupTestRanges() > 0)
		{
			return FullSetup();
		}

		return ResultCode.Success;
	}

	private void MoveVariableToEnd(int subIndex)
	{
		int position;
		for (position = subIndex + 1; position < _variableCount; position++)
		{
			SwapVariables(position - 1, position);
		}
	}

	private int FullSetupTestRanges()
	{
		int illegalVariableCount = 0;
		int subIndex;
		for (subIndex = 0; subIndex < _activeCount; subIndex++)
		{
			if (_fullResultVector[_activesInactivesIgnored[subIndex]] < _solverEpsilon)
			{
				if (_fullResultVector[_activesInactivesIgnored[subIndex]] > -_solverEpsilon)
				{
					_fullResultVector[_activesInactivesIgnored[subIndex]] = 0.0f;
					SwapVariables(subIndex, _activeCount - 1);
				}
				else
				{
					MoveVariableToEnd(subIndex);
					illegalVariableCount++;
					_firstIgnoredIndex--;
				}
				subIndex--;
				_activeCount--;
				_luSubSolver.SubSize--;
				_subSolverStatus = SubSolverStatus.Unusable;
			}
		}
		for (subIndex = _activeCount; subIndex < _firstIgnoredIndex; subIndex++)
		{
			if (_acceleration[_activesInactivesIgnored[subIndex]] < 0.0f)
			{
				MoveVariableToEnd(subIndex);
				subIndex--;
				_firstIgnoredIndex--;
			}
		}
		return illegalVariableCount;
	}
}
