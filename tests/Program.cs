// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Security.Cryptography;
using OpenRA.Mods.Common.Traits.BotModules.Squads;

namespace OpenRA.FuzzyInference.Validation;

static class Program
{
	const double AttackThreshold = 30;
	static readonly double[] HealthEdges = [0, 20, 30, 40, 50, 70, 80, 100];
	static readonly double[] RelativeEdges = [0, 70, 85, 90, 100, 110, 115, 150, 999, 1000];

	// Hashes are over little-endian scores with canonical NaN and a separate exception flag.
	static readonly string[,] ExpectedDigests =
	{
		{ "F5375100512EFF7C5017AA92719521AAF4C0CC2969231331F8F6789156C0A798", "19E0AFCCF5689EC1EF0A871E213E14BFE3FDFEA69271C221598F07BBACF6DBFB" },
		{ "0E71AC766D837BAC4FAAE78253F5F1F091DD5EBA993922C7C2F1987992CC205B", "23701ECA6F9431A68C6E6237F61667986E3976BF1333A25655DBABCA71523AF9" }
	};

	readonly record struct Outcome(double Score, Type? ExceptionType)
	{
		internal bool Attack => ExceptionType == null && Score < AttackThreshold;
	}

	static int Main(string[] args)
	{
		if (Array.Exists(args, arg => arg is "--help" or "-h"))
		{
			Console.WriteLine("Usage: [--quick|--full] [--reference ENGINE_DIR] [--compare PATH_TO_COMMON_DLL]");
			return 0;
		}

		var references = new List<(string Name, Func<bool, SquadInput, double> Evaluate)>();
		bool full = false;
		for (int i = 0; i < args.Length; i++)
		{
			switch (args[i])
			{
				case "--quick": full = false; break;
				case "--full": full = true; break;
				case "--reference" when i + 1 < args.Length:
					references.Add(("legacy reference", ReferenceModel.OpenLegacy(args[++i])));
					break;
				case "--compare" when i + 1 < args.Length:
					references.Add(("comparison Common", ReferenceModel.OpenReplacement(args[++i])));
					break;
				default: throw new ArgumentException($"Unknown or incomplete option {args[i]}.");
			}
		}

		AssertWorkedExamples();
		var random = new Random(247591);
		bool passed = true;
		foreach (bool rush in new[] { false, true })
			passed &= ComparePolicy(rush, full, random, references);
		return passed ? 0 : 1;
	}

	static double Score(bool rush, SquadInput input) =>
		SquadInference.Score(rush, input.OwnHealth, input.EnemyHealth, input.Power, input.Speed);

	static void AssertWorkedExamples()
	{
		var fullHealth = new SquadInput(100, 100, 100, 100);
		if (!(Math.Abs(Score(false, fullHealth) - 15) <= 1e-12) ||
			!(Math.Abs(Score(true, fullHealth) - 110d / 3) <= 1e-12) ||
			!double.IsNaN(Score(false, new SquadInput(0, 100, 150, 0))) ||
			!double.IsNaN(Score(false, fullHealth with { OwnHealth = double.NaN })) ||
			Evaluate(Score, false, fullHealth with { OwnHealth = double.NaN, Power = 1001 }).ExceptionType != typeof(ArgumentException))
			throw new InvalidOperationException("A documented example or exceptional-input case failed.");
	}

	static Outcome Evaluate(Func<bool, SquadInput, double> score, bool rush, SquadInput input)
	{
		try { return new Outcome(score(rush, input), null); }
		catch (ArgumentException error) { return new Outcome(double.NaN, error.GetType()); }
	}

	static bool ComparePolicy(bool rush, bool full, Random random, List<(string Name, Func<bool, SquadInput, double> Evaluate)> references)
	{
		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		Func<bool, SquadInput, double> score = Score;
		int count = 0, mismatches = 0, undefined = 0, exceptions = 0, near = 0;
		foreach (var input in Cases(rush, full, random))
		{
			var actual = Evaluate(score, rush, input);
			count++;
			if (actual.ExceptionType != null)
			{
				if (actual.ExceptionType != typeof(ArgumentException))
					throw new InvalidOperationException($"Unexpected exception type {actual.ExceptionType} for {input}.");
				exceptions++;
			}
			else if (double.IsNaN(actual.Score))
				undefined++;
			else if (Math.Abs(actual.Score - AttackThreshold) < 0.01)
				near++;

			AppendOutcome(hash, actual);
			foreach (var (name, evaluate) in references)
			{
				var expected = Evaluate(evaluate, rush, input);
				if (actual.Equals(expected) && actual.Attack == expected.Attack)
					continue;

				if (mismatches++ < 10)
					Console.Error.WriteLine($"{name} disagrees for {input}: expected {expected}, got {actual}");
			}
		}

		var digest = Convert.ToHexString(hash.GetHashAndReset());
		var expectedDigest = ExpectedDigests[full ? 1 : 0, rush ? 1 : 0];
		bool digestMatches = digest == expectedDigest;
		Console.WriteLine($"{(rush ? "Rush" : "Default")}: {count} cases, {undefined} NaN, {exceptions} exceptions, {near} near threshold, {mismatches} reference mismatches.");
		Console.WriteLine($"SHA-256 {digest}{(digestMatches ? "" : $" (expected {expectedDigest})")}");
		return digestMatches && mismatches == 0;
	}

	static void AppendOutcome(IncrementalHash hash, Outcome outcome)
	{
		Span<byte> bytes = stackalloc byte[9];
		// Match the numeric comparison's treatment of NaN and signed zero.
		long scoreBits = double.IsNaN(outcome.Score) ? 0x7ff8_0000_0000_0000
			: outcome.Score == 0 ? 0 : BitConverter.DoubleToInt64Bits(outcome.Score);
		BinaryPrimitives.WriteInt64LittleEndian(bytes, scoreBits);
		bytes[8] = outcome.ExceptionType == null ? (byte)0 : (byte)1;
		hash.AppendData(bytes);
	}

	static IEnumerable<SquadInput> Cases(bool rush, bool full, Random random)
	{
		foreach (double own in HealthEdges)
		foreach (double enemy in HealthEdges)
		foreach (double power in RelativeEdges)
		foreach (double speed in RelativeEdges)
			yield return new SquadInput(own, enemy, power, speed);

		var middle = new SquadInput(50, 50, 90, 100);
		foreach (double invalid in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity, -1, 1001 })
		{
			yield return middle with { OwnHealth = invalid };
			yield return middle with { EnemyHealth = invalid };
			yield return middle with { Power = invalid };
			yield return middle with { Speed = invalid };
		}

		foreach (var input in ThresholdCases(rush))
			yield return input;

		for (int i = 0; i < (full ? 1_600_000 : 1_000); i++)
		{
			var relativeLimit = i % 2 == 0 ? 1000 : 160;
			var sampleKind = i % 4;
			yield return new SquadInput(
				Sample(HealthEdges, 100, sampleKind, random), Sample(HealthEdges, 100, sampleKind, random),
				Sample(RelativeEdges, relativeLimit, sampleKind, random), Sample(RelativeEdges, relativeLimit, sampleKind, random));
		}
	}

	static double Sample(double[] edges, int limit, int kind, Random random) => kind switch
	{
		0 => random.NextDouble() * limit,
		1 => (float)(random.NextDouble() * limit),
		2 => Math.Clamp(edges[random.Next(edges.Length)] + (random.NextDouble() - 0.5) * 12, 0, limit),
		_ => Math.Clamp(Math.BitIncrement(edges[random.Next(edges.Length)]), 0, limit)
	};

	static IEnumerable<SquadInput> ThresholdCases(bool rush)
	{
		double[] relative = [70, 86.7, 100, 112.3, 150];
		foreach (double enemy in new[] { 20d, 37d, 50d, 63d, 90d })
		foreach (double power in relative)
		foreach (double speed in relative)
		for (int health = 1; health <= 100; health++)
		{
			double left = health - 1, right = health;
			var input = new SquadInput(left, enemy, power, speed);
			double first = Score(rush, input), last = Score(rush, input with { OwnHealth = right });
			bool attacksOnLeft = first < AttackThreshold;
			if (!double.IsFinite(first) || !double.IsFinite(last) || attacksOnLeft == (last < AttackThreshold))
				continue;

			// Bisect a finite decision transition, then test on both representable grids.
			for (int step = 0; step < 54; step++)
			{
				double midpoint = (left + right) * 0.5;
				if ((Score(rush, input with { OwnHealth = midpoint }) < AttackThreshold) == attacksOnLeft)
					left = midpoint;
				else
					right = midpoint;
			}

			foreach (double own in new[] { Math.BitDecrement(left), left, right, Math.BitIncrement(right),
				(double)MathF.BitDecrement((float)left), (float)left, MathF.BitIncrement((float)right) })
				yield return input with { OwnHealth = own };
		}
	}
}
