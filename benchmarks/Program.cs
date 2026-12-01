// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using OpenRA.Mods.Common.Traits.BotModules.Squads;

namespace OpenRA.FuzzyInference.Validation;

static class Program
{
	const int WarmupCalls = 2_000;
	const int CallsPerBatch = 25_000;
	const int BatchesPerImplementation = 4;
	readonly record struct Measurement(double MicrosecondsPerCall, double BytesPerCall, double Checksum);

	static int Main(string[] args)
	{
		if (args.Length != 0 && (args.Length != 2 || args[0] != "--reference"))
		{
			Console.Error.WriteLine("Usage: [--reference ENGINE_DIR]");
			return 2;
		}

		var reference = args.Length == 0 ? null : ReferenceModel.OpenLegacy(args[1]);
		var inputs = Enumerable.Range(0, CallsPerBatch).Select(CreateInput).ToArray();
		foreach (bool rush in new[] { false, true })
		{
			Console.WriteLine(rush ? "Rush" : "Default");
			BenchmarkPolicy(rush, inputs, reference);
		}

		return 0;
	}

	static void BenchmarkPolicy(bool rush, SquadInput[] inputs, Func<bool, SquadInput, double>? reference)
	{
		Func<SquadInput, double> replacement = input =>
			SquadInference.Score(rush, input.OwnHealth, input.EnemyHealth, input.Power, input.Speed);
		Func<SquadInput, double>? original = reference == null ? null : input => reference(rush, input);
		for (int i = 0; i < WarmupCalls; i++)
		{
			_ = original?.Invoke(inputs[i]);
			_ = replacement(inputs[i]);
		}

		var oldBatches = new List<Measurement>();
		var newBatches = new List<Measurement>();
		for (int batch = 0; batch < BatchesPerImplementation; batch++)
		{
			// Alternate the order in adjacent batches to reduce the effect of elapsed time.
			if (original != null && batch % 2 == 0)
				oldBatches.Add(Measure(original, inputs));

			newBatches.Add(Measure(replacement, inputs));

			if (original != null && batch % 2 != 0)
				oldBatches.Add(Measure(original, inputs));
		}

		if (oldBatches.Count > 0)
		{
			if (oldBatches.Concat(newBatches).Any(x => x.Checksum != newBatches[0].Checksum))
				throw new InvalidOperationException("The benchmark workloads produced different score sums.");

			Show("Original", oldBatches);
		}

		Show("Replacement", newBatches);
	}

	static SquadInput CreateInput(int i) => new(
		(i * 13 % 1001) / 10d,
		(i * 19 % 1001) / 10d,
		65 + (i * 23 % 850) / 10d,
		65 + (i * 29 % 850) / 10d);

	static Measurement Measure(Func<SquadInput, double> evaluate, SquadInput[] inputs)
	{
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();

		double checksum = 0;
		long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
		long start = Stopwatch.GetTimestamp();
		foreach (var input in inputs)
		{
			double score = evaluate(input);
			if (!double.IsNaN(score))
				checksum += score;
		}

		var elapsed = Stopwatch.GetElapsedTime(start);
		long allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
		return new Measurement(elapsed.TotalMicroseconds / inputs.Length, (double)allocatedBytes / inputs.Length, checksum);
	}

	static double Median(IEnumerable<double> values)
	{
		var sorted = values.Order().ToArray();
		return (sorted[(sorted.Length - 1) / 2] + sorted[sorted.Length / 2]) / 2;
	}

	static void Show(string name, List<Measurement> batches) => Console.WriteLine(FormattableString.Invariant(
		$"{name}: {Median(batches.Select(x => x.MicrosecondsPerCall)):F3} us/call, {Median(batches.Select(x => x.BytesPerCall)):F3} bytes/call, score sum {batches[0].Checksum:R}"));
}
