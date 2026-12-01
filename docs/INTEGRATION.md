# Integrating with OpenRA

These instructions target OpenRA playtest-20261026 at revision `d66f9bb0d0bf6de2d702360f4ec405226ed4b7f0`. Keep the squad manager, its call sites, and the engine's actor assessment unchanged while comparing the two implementations.

## Add the evaluator

Copy [SquadInference.cs](../src/SquadInference.cs) to `OpenRA.Mods.Common/Traits/BotModules/Squads/`. The namespace already matches the squad wrapper. OpenRA's SDK-style project includes C# files in that directory. The standalone project file is only needed to build the evaluator on its own.

## Update AttackOrFleeFuzzy.cs

In the same directory, remove `using AI.Fuzzy.Library;`. Preserve the existing copyright header. Replace the policy strings, fuzzy system instance, old constructor and `CanAttack` implementation with the code below. Keep `NormalizedHealth` and every assessment helper below it, including `RelativePower` and `RelativeSpeed`. Those helpers still define the inputs. The wrapper retains the original policy lock and the existing Default and Rush instances.

The previous call evaluated `fuzzyEngine.Calculate(inputValues)`, read `AttackOrFlee` from the returned dictionary and tested whether the score was less than 30. The wrapper can now pass the four metrics in their original order.

~~~csharp
public static readonly AttackOrFleeFuzzy Default = new(false);
public static readonly AttackOrFleeFuzzy Rush = new(true);
readonly bool rush;
readonly Lock assessmentLock = new();

AttackOrFleeFuzzy(bool rush) => this.rush = rush;

public bool CanAttack(IReadOnlyCollection<Actor> ownUnits, IReadOnlyCollection<Actor> enemyUnits)
{
    lock (assessmentLock)
    {
        return SquadInference.Score(rush, NormalizedHealth(ownUnits, 100), NormalizedHealth(enemyUnits, 100),
            RelativePower(ownUnits, enemyUnits), RelativeSpeed(ownUnits, enemyUnits)) < 30.0;
    }
}
~~~

## Remove the dependency and verify

1. Remove `<PackageReference Include="OpenRA-FuzzyLogicLibrary" Version="1.0.1" />` from `OpenRA.Mods.Common/OpenRA.Mods.Common.csproj`. Search for any additional consumers in the engine revision you intend to build.
2. Build from a clean engine checkout using OpenRA's normal build and package process. Examine managed assembly references, generated `.deps.json` files and the final installation. Clean rebuilds help catch stale copies of `FuzzyLogicLibrary.dll`.
3. Supply the original engine directory and the newly built Common DLL to the [full comparison](VALIDATION.md#live-reference-comparison). Keep the original engine available as the oracle during the transition.
4. Run engine tests for stock bots that exercise Default and Rush, then check replay and save behavior and multiplayer sync with the intended clients.

The evaluator accepts the same normalized metrics and keeps the attack threshold used at this revision. It works on the calling thread, with no mutable state in the evaluator. There is no generic rules engine or parser. Changes to squad metric calculations, policy knots or engine versions require renewed comparisons. Matching inference scores alone cannot establish gameplay, save, replay or network compatibility for an arbitrary engine build.

To implement the evaluator independently, follow the domains, knot tables, rule rows, integration grid and threshold in the [mathematical specification](MATHEMATICS.md). Compare both scores and decisions near the threshold. Floating-point arrangement and summation order matter even when two expressions are algebraically equivalent.
