// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;
using OpenRA.Mods.Common.Traits.BotModules.Squads;

namespace OpenRA.FuzzyInference.Validation;

public enum Policy { Default, Rush }
public enum Scenario { StrongSquad, OverlappingTerms, Unfavorable }

public abstract class InferenceBenchmark
{
	private protected Func<SquadInput, double> EvaluateReplacement = null!;
	private protected Func<SquadInput, double>? EvaluateOriginal;

	[Params(Policy.Default, Policy.Rush)]
	public Policy InferencePolicy { get; set; }

	protected void BindEvaluators()
	{
		var rush = InferencePolicy == Policy.Rush;
		EvaluateReplacement = input => SquadInference.Score(rush, input.OwnHealth, input.EnemyHealth, input.Power, input.Speed);
		var directory = Environment.GetEnvironmentVariable(ReferenceModel.ReferenceDirectoryVariable);
		if (!string.IsNullOrWhiteSpace(directory))
		{
			var reference = ReferenceModel.OpenLegacy(directory);
			EvaluateOriginal = rush ? reference.Rush : reference.Default;
		}
	}

	private protected void CheckScore(SquadInput input)
	{
		if (EvaluateOriginal != null && !EvaluateReplacement(input).Equals(EvaluateOriginal(input)))
			throw new InvalidOperationException($"{InferencePolicy} evaluators disagree for benchmark input {input}.");
	}
}

[MemoryDiagnoser, MedianColumn]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 5, iterationCount: 10)]
public class SingleInferenceBenchmarks : InferenceBenchmark
{
	SquadInput input;

	[Params(Scenario.StrongSquad, Scenario.OverlappingTerms, Scenario.Unfavorable)]
	public Scenario InputScenario { get; set; }

	[GlobalSetup]
	public void Setup()
	{
		BindEvaluators();
		input = InputScenario switch
		{
			Scenario.StrongSquad => new(90, 65, 135, 105),
			Scenario.OverlappingTerms => new(50, 63, 86.7, 112.3),
			Scenario.Unfavorable => new(25, 85, 70, 130),
			_ => throw new ArgumentOutOfRangeException(nameof(InputScenario))
		};
		CheckScore(input);
	}

	[Benchmark(Baseline = true)]
	public double Original() => EvaluateOriginal!(input);

	[Benchmark]
	public double Replacement() => EvaluateReplacement(input);
}

[MemoryDiagnoser, MedianColumn]
[SimpleJob(RuntimeMoniker.Net10_0, launchCount: 1, warmupCount: 5, iterationCount: 10)]
public class VariedInferenceBenchmarks : InferenceBenchmark
{
	const int CallsPerBatch = 25_000;
	SquadInput[] inputs = null!;

	[GlobalSetup]
	public void Setup()
	{
		BindEvaluators();
		inputs = new SquadInput[CallsPerBatch];
		for (var i = 0; i < inputs.Length; i++)
		{
			// Use the historical benchmark input sequence so the batch results can be compared.
			var input = new SquadInput((i * 13 % 1001) / 10d, (i * 19 % 1001) / 10d,
				65 + (i * 23 % 850) / 10d, 65 + (i * 29 % 850) / 10d);
			inputs[i] = input;
			CheckScore(input);
		}
	}

	[Benchmark(Baseline = true, OperationsPerInvoke = CallsPerBatch)]
	public double Original() => EvaluateBatch(EvaluateOriginal!);

	[Benchmark(OperationsPerInvoke = CallsPerBatch)]
	public double Replacement() => EvaluateBatch(EvaluateReplacement);

	double EvaluateBatch(Func<SquadInput, double> evaluate)
	{
		double sum = 0;
		foreach (var input in inputs)
		{
			var score = evaluate(input);
			if (!double.IsNaN(score))
				sum += score;
		}

		return sum;
	}
}
