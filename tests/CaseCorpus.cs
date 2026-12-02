// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using OpenRA.Mods.Common.Traits.BotModules.Squads;

namespace OpenRA.FuzzyInference.Validation;

internal static class CaseCorpus
{
	internal const double AttackThreshold = 30;
	internal const int Seed = 247591;
	static readonly double[] HealthEdges = [0, 20, 30, 40, 50, 70, 80, 100];
	static readonly double[] RelativeEdges = [0, 70, 85, 90, 100, 110, 115, 150, 999, 1000];

	internal static double Score(bool rush, SquadInput input) =>
		SquadInference.Score(rush, input.OwnHealth, input.EnemyHealth, input.Power, input.Speed);

	internal static IEnumerable<SquadInput> Cases(bool rush, bool full, Random random)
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
