# OpenRA Fuzzy Inference

A lightweight C# evaluator for the Default and Rush squad policies in OpenRA playtest-20261026. It turns normalized squad health, relative firepower and relative speed into an attack-or-flee score. It was created to remove OpenRA's fuzzy library dependency from a downstream build where a compatible redistribution grant for the linked library could not be verified.

The evaluator computes trapezoidal membership, evaluates the two fixed rule sets with minimum and maximum, and integrates the clipped output using composite Simpson quadrature. Its fixed policy and scalar arithmetic avoid the original evaluator's generic rule processing and intermediate collections.

## Measured results

The same **3,213,988 input cases** were checked against the original model for each of two installed engine configurations. Across **6,427,976 comparisons**, the tests observed zero score, decision, NaN handling or exception-type mismatches.

| Metric | Original | Replacement |
| --- | ---: | ---: |
| Default evaluation | 64.597 us | 2.009 us |
| Rush evaluation | 69.775 us | 0.748 us |
| Default allocation | 5,792 bytes | 0 bytes |
| Rush allocation | 5,936 bytes | 0 bytes |

These are median measurements per evaluator call on one Windows x64 machine. They measure inference from precomputed squad metrics. Match performance and other machines require their own measurements. [Validation and benchmark method](docs/VALIDATION.md)

## Build and test

Use .NET SDK 10.0.100 or a patch in its SDK band. The projects use only the .NET runtime and SDK.

~~~sh
dotnet build -c Release
dotnet run --project tests -c Release --no-build
dotnet run --project tests -c Release --no-build -- --full
dotnet run --project benchmarks -c Release --no-build
~~~

Both test modes can run from a fresh clone using verified result hashes. For a live comparison, supply a local installation of the pinned OpenRA build. [Reference inputs and commands](docs/VALIDATION.md)

## Integration and scope

Add the evaluator source to OpenRA.Mods.Common, call it from the existing squad policy wrapper, and remove the fuzzy library package reference. OpenRA continues to compute squad metrics and apply the strict score threshold. The code supports these two policies with their fixed sets and output range. It has no generic rules API or compatibility guarantee for other OpenRA versions. [Integration guide](docs/INTEGRATION.md) | [Mathematical specification](docs/MATHEMATICS.md)

The project is licensed under GPL-3.0-or-later and retains attribution for OpenRA's policy configuration. The evaluator was developed with AI assistance. [License](LICENSE) | [Implementation provenance](docs/PROVENANCE.md)
