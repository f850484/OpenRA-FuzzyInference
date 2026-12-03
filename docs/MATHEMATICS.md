# Squad policy mathematics

## 1. Inputs

| Input | Domain | Meaning |
| --- | --- | --- |
| Own health | [0, 100] | Normalized health of the evaluating squad |
| Enemy health | [0, 100] | Normalized health of the opposing squad |
| Relative power | [0, 1000] | Relative estimated attack power, with 100 representing parity |
| Relative speed | [0, 1000] | Relative movement speed, with 100 representing parity |

OpenRA computes these metrics before evaluating the policy. The evaluator checks the ranges first. Out-of-range values and infinities raise `ArgumentException`. A NaN input yields NaN when the other inputs pass the range checks.

## 2. Membership

A trapezoid has four knots `(left, topLeft, topRight, right)`. Its membership is zero outside the outer knots, one on the top and linear between them. The formula for the rising leg is `x / width - left / width`. The falling leg uses `right / width - x / width`. Width means the length of the corresponding leg. Equal outer and top knots create an inclusive shoulder. Equal top knots create a triangular peak. A value may belong to two sets at once.

| Input | Low | Mid | High |
| --- | --- | --- | --- |
| Either health | (0, 0, 20, 40) | (30, 50, 50, 70) | (50, 80, 100, 100) |
| Power or speed | (0, 0, 70, 90) | (85, 100, 100, 115) | (110, 150, 150, 1000) |

## 3. Rules

Read each row as a conjunction of four clauses. Its firing strength is the minimum of those four values. A set of terms in a column means the maximum of their memberships. **Any** means the maximum of all three memberships for that input. It can be less than one. The rows below appear in source order. The first three rows describe the policy-specific rules.

| Policy | Own health | Enemy health | Power | Speed | Output |
| --- | --- | --- | --- | --- | --- |
| Default | High | Any | Any | Any | Attack |
| Rush | High | Any | High | Any | Attack |
| Rush | High | Any | Low or Mid | Any | Flee |
| Both | Mid | Low | Any | Any | Attack |
| Both | Mid | Mid or High | Mid or High | Any | Attack |
| Both | Mid | Mid or High | Low | Low | Attack |
| Both | Mid | Mid or High | Low | Mid or High | Flee |
| Both | Mid | Any | Any | Low | Attack |
| Both | Low | Low or Mid | Mid or High | Low or Mid | Attack |
| Both | Low | Low or Mid | Low | Mid or High | Flee |
| Both | Low | High | Low | Mid or High | Flee |
| Both | Low | High | Mid or High | High | Flee |
| Both | Low | Mid | Mid | High | Flee |

## 4. Aggregation

For each consequence, take the maximum firing strength of its rules. The two values cap their matching output sets on the score interval [0, 50]. The Attack set has knots (0, 15, 15, 30) and the Flee set has knots (25, 35, 35, 50). At each score `x`, take the maximum of the two capped memberships. That is the aggregate density `D(x)`.

## 5. Centroid

Integrate the density and its first moment over 50 unit intervals. For the interval starting at integer `i`, sample `D` at `i`, `i + 0.5` and `i + 1`. Its contribution to area is `(left + 4 * midpoint + right) / 6`. Use the same weights on `x * D(x)` for the moment. Sum intervals in ascending order and divide the moment by the area. An empty aggregate has zero area and moment, so division yields NaN.

The fixed step and expression order are part of the observed numerical behavior. Dividing before subtracting on a slope can change the last bits relative to dividing a difference. Accumulating Simpson contributions in a different order or integrating analytically can also change the result, particularly near the decision boundary. The test suite checks adjacent binary32 and binary64 inputs around observed transitions.

## 6. Decision and worked example

OpenRA attacks for a score strictly below 30. A score of 30 or more, or NaN, makes the attack predicate false.

For inputs **(100, 100, 100, 100)**, both health inputs have only High membership of one. Power and speed each have only Mid membership of one. In Default, the initial rule fires at one for Attack and every other rule has zero strength. The aggregate density is the Attack triangle. Its area is 15. Its first moment is 225 by symmetry about 15. The score is **15**, so the squad attacks.

For the same inputs in Rush, the initial attack rule requires High power and fires at zero. The initial flee rule accepts Mid power and fires at one. The aggregate is the Flee triangle. Its area is `(50 - 25) / 2 = 12.5` and the centroid of its vertices has horizontal coordinate `(25 + 35 + 50) / 3 = 110 / 3`. These triangles have integer knots, so the Simpson cells integrate their linear densities and quadratic moments exactly in real arithmetic. The computed score is within floating-point rounding of **110 / 3** (approximately 36.6667), so the attack predicate is false.
