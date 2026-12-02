# Validation

Use .NET SDK 10.0.100 or a patch in its SDK band. The test and benchmark projects restore pinned NuGet dependencies. The production library builds with the SDK's reference packs alone.

~~~sh
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=Fast
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=Exhaustive --logger 'console;verbosity=detailed'
~~~

## NUnit coverage

`Fast` includes the worked cases and 15,988 corpus inputs. `Exhaustive` covers 3,213,988 corpus inputs. Each corpus is one NUnit test with per-policy counts and digests, so test discovery and logs stay small. Default then Rush share a `Random(247591)` stream. The short and full corpora start Rush at different points in that stream.

- The boundary grid crosses 5,184 combinations per policy, including overlapping terms, upper endpoints and zero activation. Separate probes exercise NaN, infinities and range errors in each slot.
- Decision-transition cases bisect a crossing of the strict score threshold of 30, then check adjacent binary64 and binary32 inputs. Seeded cases include continuous inputs, float-rounded inputs and values at or near membership knots.
- The individual tests check rule and centroid outcomes, range-validation precedence, empty output, and bit-for-bit stability across repeated evaluations interleaved with another policy.

The pinned digest encodes each score as a little-endian 64-bit value and adds one byte for the exception flag. NaNs and signed zeros are canonicalized. Exact results are checked against the historical digests. A live run can identify an individual disagreement and reports the input tuple, policy, score, threshold decision and exception type.

## Live reference comparison

Supply a locally obtained Windows x64 OpenRA playtest-20261026 installation. The harness requires these two SHA-256 values before loading the original evaluator. [Official OpenRA playtest](https://github.com/OpenRA/OpenRA/releases/tag/playtest-20261026)

| File | SHA-256 |
| --- | --- |
| `OpenRA.Mods.Common.dll` | `1cf381887df9b52ddfdf6d9fc5f8ab613a9b928ff145103cd3297af5c08cab38` |
| `FuzzyLogicLibrary.dll` | `5af698056045abc5eaacf6b4f81108152e55489dd157f043ea8ca7a880b61dfa` |

~~~powershell
$env:OPENRA_FUZZY_REFERENCE = 'C:\Program Files\OpenRA (playtest)'
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=ReferenceQuick --logger 'console;verbosity=detailed'
dotnet test tests/Inference.Tests.csproj -c Release --no-build --filter TestCategory=Reference --logger 'console;verbosity=detailed'
~~~

Check that the test passed and printed the per-policy comparison counts. Reference tests are skipped when the environment variable is absent. The runner binds the original calculation once, supplies the same input metrics and compares exact score, decision, NaN classification and exception type. It compares inference outside the actor and game loop.

To also compare a locally built Common assembly containing `SquadInference`, set `OPENRA_FUZZY_COMPARE` to the DLL's absolute path before running the reference test. Use the platform path-list separator (`;` on Windows, `:` on Unix) for multiple assemblies. They are loaded separately, identified by SHA-256, and checked directly against the same original results. [Licensing and provenance](PROVENANCE.md)

## BenchmarkDotNet

The standalone command runs the replacement on its own. In the PowerShell session above, the same command adds the two hash-verified original policies as baselines.

~~~sh
dotnet run --project benchmarks/Inference.Benchmarks.csproj -c Release --no-build -- --filter '*' --artifacts .artifacts/benchmark-results
~~~

Both implementations receive identical inputs through prebound delegates. Single-call cases use three representative tuples. The varied workload repeats the historical sequence of 25,000 inputs per batch. Setup precomputes the inputs and, for local comparisons, checks score equality. The measured methods return the score or the batch sum to BenchmarkDotNet. Times and MemoryDiagnoser values are normalized per inference. BenchmarkDotNet controls the warmup and measurement iterations and reports the host environment.

GitHub Actions runs the fast suite and compiles the benchmark project on pushes to `main` and pull requests. The **Validation** workflow can run the exhaustive digest test on demand. The separate **Benchmarks** workflow runs standalone measurements on demand and writes the two compact reports to the job summary. The local workflow supplies the original model for A/B comparisons. [Measured results and limitations](RESULTS.md)
