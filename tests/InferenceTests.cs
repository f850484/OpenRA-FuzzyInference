// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using NUnit.Framework;
using static OpenRA.FuzzyInference.Validation.CaseCorpus;

namespace OpenRA.FuzzyInference.Validation;

[TestFixture, Category("Fast")]
public sealed class InferenceTests
{
	[TestCase(false, 100, 100, 100, 100, 15d)]
	[TestCase(true, 100, 100, 100, 100, 110d / 3)]
	[TestCase(false, 100, 100, 0, 100, 15d)]
	[TestCase(true, 100, 100, 0, 100, 110d / 3)]
	[TestCase(false, 100, 100, 999, 999, 15d)]
	[TestCase(true, 100, 100, 999, 999, 15d)]
	public void ClippedRulesProduceTheExpectedCentroid(bool rush, double own, double enemy, double power, double speed, double expected)
	{
		var score = Score(rush, new SquadInput(own, enemy, power, speed));
		Assert.That(score, Is.EqualTo(expected).Within(1e-12));
	}

	[TestCase(false, 0, 100, 150, 0)]
	[TestCase(false, 0, 0, 0, 0)]
	[TestCase(true, 0, 0, 0, 0)]
	[TestCase(false, 100, 100, 1000, 1000)]
	[TestCase(true, 100, 100, 1000, 1000)]
	[TestCase(false, double.NaN, 100, 100, 100)]
	[TestCase(true, 100, double.NaN, 100, 100)]
	public void EmptyOutputOrNaNInputProducesNaN(bool rush, double own, double enemy, double power, double speed) =>
		Assert.That(Score(rush, new SquadInput(own, enemy, power, speed)), Is.NaN);

	[TestCase(false, double.NaN, 100, 1001, 100)]
	[TestCase(true, double.NaN, 100, 1001, 100)]
	[TestCase(false, -1, 100, 100, 100)]
	[TestCase(false, 100, 101, 100, 100)]
	[TestCase(true, 100, 100, double.PositiveInfinity, 100)]
	[TestCase(true, 100, 100, 100, double.NegativeInfinity)]
	public void RangeValidationPrecedesNaNHandling(bool rush, double own, double enemy, double power, double speed) =>
		Assert.That(() => Score(rush, new SquadInput(own, enemy, power, speed)), Throws.TypeOf<ArgumentException>());

	[TestCase(false)]
	[TestCase(true)]
	public void RepeatingInputsAfterOtherEvaluationsPreservesScoreBits(bool rush)
	{
		SquadInput[] inputs = [new(50, 63, 86.7, 112.3), new(100, 100, 100, 100), new(0, 0, 0, 0), new(39.9, 50, 112.3, 86.7)];
		var expected = Array.ConvertAll(inputs, input => BitConverter.DoubleToInt64Bits(Score(rush, input)));
		for (var repeat = 0; repeat < 8; repeat++)
		{
			for (var i = 0; i < inputs.Length; i++)
			{
				_ = Score(!rush, inputs[i]);
				Assert.That(BitConverter.DoubleToInt64Bits(Score(rush, inputs[i])), Is.EqualTo(expected[i]),
					$"Repetition {repeat + 1} of {inputs[i]}");
			}
		}
	}
}
