// Policy configuration derived from OpenRA.
// Copyright (c) The OpenRA Developers and Contributors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;

namespace OpenRA.Mods.Common.Traits.BotModules.Squads
{
	/// <summary>Evaluates the fixed Default and Rush squad policies from OpenRA.</summary>
	public static class SquadInference
	{
		static double Membership(double x, double left, double topLeft, double topRight, double right)
		{
			if (x < left || x > right)
				return 0;
			// Divide each term before subtraction to preserve the observed boundary rounding.
			if (x < topLeft)
				return x / (topLeft - left) - left / (topLeft - left);
			if (x > topRight)
				return right / (right - topRight) - x / (right - topRight);
			return 1;
		}

		readonly record struct Terms(double Low, double Mid, double High)
		{
			public double Any => Math.Max(Low, MidOrHigh);
			public double MidOrHigh => Math.Max(Mid, High);
			public double LowOrMid => Math.Max(Low, Mid);

			public static Terms Health(double x) => new(
				Membership(x, 0, 0, 20, 40), Membership(x, 30, 50, 50, 70), Membership(x, 50, 80, 100, 100));
			public static Terms Relative(double x) => new(
				Membership(x, 0, 0, 70, 90), Membership(x, 85, 100, 100, 115), Membership(x, 110, 150, 150, 1000));
		}

		static double And(double a, double b, double c, double d) => Math.Min(Math.Min(a, b), Math.Min(c, d));

		/// <summary>
		/// Computes the attack-or-flee centroid for the supplied normalized squad metrics.
		/// OpenRA attacks when the score is strictly below 30.
		/// </summary>
		public static double Score(bool rush, double ownHealth, double enemyHealth, double relativePower, double relativeSpeed)
		{
			if (ownHealth < 0 || ownHealth > 100 || enemyHealth < 0 || enemyHealth > 100 ||
				relativePower < 0 || relativePower > 1000 || relativeSpeed < 0 || relativeSpeed > 1000)
				throw new ArgumentException("Squad assessment input is outside its defined universe.");

			if (double.IsNaN(ownHealth) || double.IsNaN(enemyHealth) || double.IsNaN(relativePower) || double.IsNaN(relativeSpeed))
				return double.NaN;

			var own = Terms.Health(ownHealth);
			var enemy = Terms.Health(enemyHealth);
			var strength = Terms.Relative(relativePower);
			var mobility = Terms.Relative(relativeSpeed);

			// Rush splits the healthy-squad rule by relative firepower.
			double attack = And(own.High, enemy.Any, rush ? strength.High : strength.Any, mobility.Any);
			double flee = rush ? And(own.High, enemy.Any, strength.LowOrMid, mobility.Any) : 0;

			attack = Math.Max(attack, And(own.Mid, enemy.Low, strength.Any, mobility.Any));
			attack = Math.Max(attack, And(own.Mid, enemy.MidOrHigh, strength.MidOrHigh, mobility.Any));
			attack = Math.Max(attack, And(own.Mid, enemy.MidOrHigh, strength.Low, mobility.Low));
			flee = Math.Max(flee, And(own.Mid, enemy.MidOrHigh, strength.Low, mobility.MidOrHigh));
			attack = Math.Max(attack, And(own.Mid, enemy.Any, strength.Any, mobility.Low));

			attack = Math.Max(attack, And(own.Low, enemy.LowOrMid, strength.MidOrHigh, mobility.LowOrMid));
			flee = Math.Max(flee, And(own.Low, enemy.LowOrMid, strength.Low, mobility.MidOrHigh));
			flee = Math.Max(flee, And(own.Low, enemy.High, strength.Low, mobility.MidOrHigh));
			flee = Math.Max(flee, And(own.Low, enemy.High, strength.MidOrHigh, mobility.High));
			flee = Math.Max(flee, And(own.Low, enemy.Mid, strength.Mid, mobility.High));

			return Centroid(attack, flee);
		}

		static double Density(double x, double attack, double flee) => Math.Max(
			Math.Min(attack, Membership(x, 0, 15, 15, 30)),
			Math.Min(flee, Membership(x, 25, 35, 35, 50)));

		static double Centroid(double attack, double flee)
		{
			// Composite Simpson quadrature of the aggregated output and its first moment.
			double area = 0, moment = 0;
			const int outputUpperBound = 50;
			for (int cell = 0; cell < outputUpperBound; cell++)
			{
				double left = Density(cell, attack, flee);
				double midpoint = Density(cell + 0.5, attack, flee);
				double right = Density(cell + 1, attack, flee);
				area += (left + 4 * midpoint + right) / 6;
				moment += (cell * left + 4 * (cell + 0.5) * midpoint + (cell + 1) * right) / 6;
			}

			// An empty output has zero moment and area. The division then yields NaN.
			return moment / area;
		}
	}
}
