# OpenRA Fuzzy Inference

A lightweight, dependency-free C# evaluator for OpenRA's two built-in fuzzy attack-or-flee policies, Default and Rush. It targets OpenRA playtest-20261026 and turns normalized squad health, relative firepower and relative speed into an attack-or-flee score.

## Why this replacement exists

During preparation of a downstream SDK distribution, we could not verify permission to redistribute OpenRA's GPL-3.0-or-later code linked with its original FuzzyLogicLibrary. Original FuzzyNet materials identify GPLv2, and the OpenRA NuGet variant lacks license metadata. If the library is GPL-2.0-only, a separate grant would be needed for the linked GPLv3 distribution. The permission question concerns that downstream build. [Implementation provenance](docs/PROVENANCE.md)

This project independently implements the required inference under GPL-3.0-or-later. Its purpose is to preserve OpenRA's attack-or-flee decisions while removing that dependency from the downstream build.

## How it works

The evaluator computes trapezoidal membership, evaluates the two fixed rule sets with minimum and maximum, and integrates the clipped output using composite Simpson quadrature. Its fixed policy and scalar arithmetic avoid the original evaluator's generic rule processing and intermediate collections.

## Measured results

All 25 NUnit tests passed. The live comparison found **zero mismatches across 3,213,988 inputs** for the standalone evaluator. Both retained engine builds matched on the same corpus, for 9,641,964 comparisons across the three candidates.

BenchmarkDotNet measured the following means and managed allocations per inference on the deterministic 25,000-input batch.

| Policy | Original mean | Replacement mean | Speedup | Allocated, original → replacement |
| --- | ---: | ---: | ---: | ---: |
| Default | 64.262 µs | 0.719 µs | 89.4× | 5,792 B → 0 B |
| Rush | 71.003 µs | 0.733 µs | 96.8× | 5,936 B → 0 B |

These are evaluator measurements from one run. The full results include the six fixed-scenario comparisons, environment, earlier timings and historical integration evidence. [Correctness and performance results](docs/RESULTS.md)

## Build and test

Use .NET SDK 10.0.100 or a patch in its SDK band. The production library has no package dependencies. The NUnit and BenchmarkDotNet projects have separate NuGet lock files.

~~~sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=Fast
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=Exhaustive
dotnet run --project benchmarks/Inference.Benchmarks.csproj -c Release --no-build -- --filter '*'
~~~

The pinned-outcome tests and standalone benchmarks run from a fresh clone. To reproduce the original-versus-replacement results, supply a local installation of the pinned OpenRA build. [Reference setup and commands](docs/VALIDATION.md)

## Integration and scope

The integration guide shows how to add the evaluator source to OpenRA.Mods.Common and call it from the existing squad policy wrapper. OpenRA continues to compute squad metrics and apply the strict score threshold. Coverage is specific to the fixed policies and pinned playtest. [Integration guide](docs/INTEGRATION.md) | [Mathematical specification](docs/MATHEMATICS.md)

The project is licensed under GPL-3.0-or-later and retains attribution for OpenRA's policy configuration. The evaluator was developed with AI assistance. [License](LICENSE) | [Implementation provenance](docs/PROVENANCE.md)
