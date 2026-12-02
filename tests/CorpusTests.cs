// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using NUnit.Framework;
using static OpenRA.FuzzyInference.Validation.CaseCorpus;

namespace OpenRA.FuzzyInference.Validation;

[TestFixture, NonParallelizable]
public sealed class CorpusTests
{
	const string ComparisonAssembliesVariable = "OPENRA_FUZZY_COMPARE";
	const int DiagnosticLimit = 10;
	static readonly (int Count, string Digest)[,] Baselines =
	{
		{ (7_707, "F5375100512EFF7C5017AA92719521AAF4C0CC2969231331F8F6789156C0A798"),
		  (8_281, "19E0AFCCF5689EC1EF0A871E213E14BFE3FDFEA69271C221598F07BBACF6DBFB") },
		{ (1_606_707, "0E71AC766D837BAC4FAAE78253F5F1F091DD5EBA993922C7C2F1987992CC205B"),
		  (1_607_281, "23701ECA6F9431A68C6E6237F61667986E3976BF1333A25655DBABCA71523AF9") }
	};

	readonly record struct Outcome(double Score, Type? ExceptionType)
	{
		internal bool Attack => ExceptionType == null && Score < AttackThreshold;
	}

	readonly record struct Comparison(string Name, Func<bool, SquadInput, double> Evaluate);

	[Test, Category("Fast")]
	public void QuickCorpusMatchesPinnedOutcomes() => Verify(full: false);

	[Test, Category("Exhaustive")]
	public void FullCorpusMatchesPinnedOutcomes() => Verify(full: true);

	[Test, Category("ReferenceQuick")]
	public void QuickCorpusMatchesLocalReference() => VerifyLocalReference(full: false);

	[Test, Category("Reference")]
	public void FullCorpusMatchesLocalReference() => VerifyLocalReference(full: true);

	static void VerifyLocalReference(bool full)
	{
		var directory = Environment.GetEnvironmentVariable(ReferenceModel.ReferenceDirectoryVariable);
		if (string.IsNullOrWhiteSpace(directory))
			Assert.Ignore($"Set {ReferenceModel.ReferenceDirectoryVariable} to run live reference comparisons.");

		var reference = ReferenceModel.OpenLegacy(directory!);
		var comparisons = new List<Comparison> { new("Standalone evaluator", Score) };
		var additional = Environment.GetEnvironmentVariable(ComparisonAssembliesVariable);
		if (!string.IsNullOrWhiteSpace(additional))
		{
			foreach (var path in additional.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
				comparisons.Add(new($"Comparison Common #{comparisons.Count}", ReferenceModel.OpenReplacement(path)));
		}

		Verify(full, (rush, input) => (rush ? reference.Rush : reference.Default)(input), comparisons);
	}

	static void Verify(bool full, Func<bool, SquadInput, double>? legacy = null, IReadOnlyList<Comparison>? comparisons = null)
	{
		// Both policies share the historical random stream. In particular, quick and full use different Rush draws.
		var random = new Random(Seed);
		using (Assert.EnterMultipleScope())
		{
			VerifyPolicy(false, full, random, legacy, comparisons ?? []);
			VerifyPolicy(true, full, random, legacy, comparisons ?? []);
		}
	}

	static void VerifyPolicy(bool rush, bool full, Random random, Func<bool, SquadInput, double>? legacy, IReadOnlyList<Comparison> comparisons)
	{
		var policy = rush ? "Rush" : "Default";
		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
		var elapsed = Stopwatch.StartNew();
		var mismatchCounts = new int[comparisons.Count];
		Func<bool, SquadInput, double> standalone = Score;
		int count = 0, undefined = 0, exceptions = 0, near = 0;
		foreach (var input in Cases(rush, full, random))
		{
			count++;
			var actual = Evaluate(standalone, rush, input);
			if (actual.ExceptionType != null)
			{
				if (actual.ExceptionType != typeof(ArgumentException))
					throw new InvalidOperationException($"{policy} case {count} {input} unexpectedly threw {actual.ExceptionType}.");
				exceptions++;
			}
			else if (double.IsNaN(actual.Score))
				undefined++;
			else if (Math.Abs(actual.Score - AttackThreshold) < 0.01)
				near++;
			AppendOutcome(hash, actual);

			if (legacy == null)
				continue;
			var expected = Evaluate(legacy, rush, input);
			for (var i = 0; i < comparisons.Count; i++)
			{
				var candidate = i == 0 ? actual : Evaluate(comparisons[i].Evaluate, rush, input);
				if (candidate.Equals(expected) && candidate.Attack == expected.Attack)
					continue;

				if (mismatchCounts[i]++ < DiagnosticLimit)
					TestContext.Out.WriteLine(FormattableString.Invariant(
						$"{policy} case {count} {input}, {comparisons[i].Name}: expected {expected.Score:R}, {expected.ExceptionType}, attack={expected.Attack}; got {candidate.Score:R}, {candidate.ExceptionType}, attack={candidate.Attack}"));
			}
		}

		var digest = Convert.ToHexString(hash.GetHashAndReset());
		var baseline = Baselines[full ? 1 : 0, rush ? 1 : 0];
		TestContext.Out.WriteLine(FormattableString.Invariant(
			$"{policy}: {count} inputs, {undefined} NaN, {exceptions} range exceptions, {near} within 0.01 of 30, {elapsed.Elapsed.TotalSeconds:F3} s. SHA-256 {digest}"));
		Assert.That(count, Is.EqualTo(baseline.Count), $"{policy} corpus size");
		Assert.That(digest, Is.EqualTo(baseline.Digest), $"{policy} outcome digest");
		for (var i = 0; i < comparisons.Count; i++)
		{
			TestContext.Out.WriteLine($"{policy}, {comparisons[i].Name} vs legacy: {count} comparisons, {mismatchCounts[i]} mismatches.");
			Assert.That(mismatchCounts[i], Is.Zero, $"{policy}, {comparisons[i].Name} vs legacy. See the first failing inputs in the test output.");
		}
	}

	static Outcome Evaluate(Func<bool, SquadInput, double> score, bool rush, SquadInput input)
	{
		try { return new Outcome(score(rush, input), null); }
		catch (ArgumentException error) { return new Outcome(double.NaN, error.GetType()); }
	}

	static void AppendOutcome(IncrementalHash hash, Outcome outcome)
	{
		Span<byte> bytes = stackalloc byte[9];
		// Preserve the historical digest encoding of NaN, signed zero and exceptions.
		long scoreBits = double.IsNaN(outcome.Score) ? 0x7ff8_0000_0000_0000L
			: outcome.Score == 0 ? 0 : BitConverter.DoubleToInt64Bits(outcome.Score);
		BinaryPrimitives.WriteInt64LittleEndian(bytes, scoreBits);
		bytes[8] = outcome.ExceptionType == null ? (byte)0 : (byte)1;
		hash.AppendData(bytes);
	}
}
