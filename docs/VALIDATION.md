# Validation

Use .NET SDK 10.0.100 or a patch in that SDK band. All three projects build offline with the SDK's reference packs. The test runner returns exit code 1 on a digest or comparison mismatch. Unhandled errors also fail the run.

~~~sh
dotnet build -c Release
dotnet run --project tests -c Release --no-build -- --quick
dotnet run --project tests -c Release --no-build -- --full
~~~

## What the tests cover

The quick mode has 15,988 cases. It includes the full boundary and decision-transition sets plus 1,000 seeded inputs per policy. Full mode expands the seeded portion to 1,600,000 inputs per policy. The two policies share one `Random(247591)` sequence, evaluated in Default, then Rush order.

- Boundary tests cross a grid for each of the four inputs. The resulting 5,184 cases per policy include overlapping terms and upper endpoints. Separate probes exercise NaN, infinities and out-of-range values in each slot.
- Decision-transition tests walk unit intervals of own health at a grid of fixed opposing health, power and speed values. When finite endpoint scores land on different sides of 30, the runner bisects the interval and checks adjacent binary64 and binary32 inputs.
- Seeded cases alternate between continuous draws, draws rounded to binary32, perturbations of knots and the next binary64 value above a sampled knot. Relative inputs alternate between the full range and the range up to 160, which contains most power and speed breakpoints.
- The worked examples check a clear attack, a clear flee, empty output, and validation precedence for an input tuple with both a NaN and a range violation.

In both modes, the test hashes each policy's sequence of little-endian 64-bit score encodings plus a one-byte exception flag. NaNs and signed zeros are canonicalized. Exceptions must be `ArgumentException`. The expected hashes were obtained after comparisons against the pinned legacy model and validated replacement assemblies. That lets a fresh checkout check the corpus with no game installation. A live run additionally compares the score, strict threshold decision, NaN classification and exception type for each case. Finite score comparisons use exact equality. Diagnostics print the first inputs that disagree.

## Live reference comparison

Supply a locally obtained Windows x64 OpenRA playtest-20261026 installation with the following files. The runner resolves assemblies from that directory and rejects a different Common or fuzzy library SHA-256.

| File | SHA-256 |
| --- | --- |
| OpenRA.Mods.Common.dll | `1cf381887df9b52ddfdf6d9fc5f8ab613a9b928ff145103cd3297af5c08cab38` |
| FuzzyLogicLibrary.dll | `5af698056045abc5eaacf6b4f81108152e55489dd157f043ea8ca7a880b61dfa` |

~~~sh
dotnet run --project tests -c Release --no-build -- --full --reference "/path/to/OpenRA"
~~~

The harness invokes OpenRA's original Default and Rush models with the same four inputs used by the standalone evaluator. It binds the legacy calculation method once. The harness tests inference directly, outside the actor and game loop. [Official OpenRA playtest](https://github.com/OpenRA/OpenRA/releases/tag/playtest-20261026)

To compare an independently built engine that contains `SquadInference`, also pass `--compare "/path/to/OpenRA.Mods.Common.dll"`. This option can be repeated to compare multiple builds in the same run. Each comparison assembly is loaded from its own directory, and its hash is printed.

| Policy | Input cases per installed configuration | Scores within 0.01 of 30 |
| --- | ---: | ---: |
| Default | 1,606,707 | 336 |
| Rush | 1,607,281 | 949 |
| Total | 3,213,988 | 1,285 |

The earlier comparison tested both an ordinary engine and a controller-enabled engine build from the same playtest against the stock reference. All 6,427,976 comparisons matched. The standalone extraction was checked against both replacement assemblies and the same stock model. Each full run had 234,913 Default NaN scores, 234,483 Rush NaN scores and 16 range exceptions per policy. Finite input combinations outside this sample, different policy or engine revisions and whole-engine compatibility require separate evidence.

## Evaluator benchmarks

~~~sh
dotnet run --project benchmarks -c Release --no-build
dotnet run --project benchmarks -c Release --no-build -- --reference "/path/to/OpenRA"
~~~

The program warms up each evaluator with 2,000 calls per policy. It times four 25,000-call batches per implementation and alternates their order. Both implementations get the same modular input sequence. The benchmark combines the returned scores and checks that the sums agree when a reference is supplied. NaN scores are skipped in the checksum. Elapsed time comes from `Stopwatch` and managed allocations from `GC.GetAllocatedBytesForCurrentThread`. Results are batch medians per call.

The original measurement used Windows x64 on an AMD Ryzen 7 5800H and .NET 10. It measured 64.597 ?s and 5,792 bytes for Default, and 69.775 ?s and 5,936 bytes for Rush. The replacement measured 2.009 ?s for Default and 0.748 ?s for Rush, with zero managed allocation in either measurement. The standalone reproduction generates the same input sequence before timing and uses a small delegate adapter to call a local reference. CPU load, runtime and JIT choices affect elapsed times. Neither measurement includes actor traversal, network synchronization or overall simulation time.
