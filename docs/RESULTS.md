# Validation results

## NUnit correctness

On 2026-12-03, all 25 NUnit tests passed on Windows x64 with .NET SDK 10.0.100. The complete run took 227.8 seconds. The 22 fast tests include one grouped check of 15,988 inputs against the pinned digests. The exhaustive digest test checked 3,213,988 inputs in 2.776 seconds. The two remaining tests compare the quick and exhaustive corpora with a locally supplied original evaluator.

The exhaustive live run checked the standalone evaluator and two retained engine builds directly against the original. Each candidate used the same deterministic inputs. The times below cover all three comparisons, input generation and digest checks for each policy.

| Policy | Inputs per candidate | Comparisons across three candidates | Mismatches | Elapsed |
| --- | ---: | ---: | ---: | ---: |
| Default | 1,606,707 | 4,820,121 | 0 | 107.183 s |
| Rush | 1,607,281 | 4,821,843 | 0 | 115.979 s |
| Total | 3,213,988 | 9,641,964 | 0 | 223.162 s |

The retained ordinary (`603b95b6a61b11054b4d016bb2885f0a7778abff6fd3729c85efeab2dffea0a2`) and controller (`4debc58be5dd053e0f245e7c860b1544f9ce632ef488de4264445b74611765a5`) Common builds account for 6,427,976 of those comparisons. The standalone evaluator accounts for the remaining 3,213,988. In the quick live run, each candidate also matched the original on all 15,988 inputs. [Reproduction commands](VALIDATION.md#live-reference-comparison)

## BenchmarkDotNet performance

BenchmarkDotNet 0.15.8 measured both implementations on Windows 11 build 26300.9974, AMD Ryzen 7 5800H, .NET SDK 10.0.100 and .NET 10.0.0 x64 RyuJIT with concurrent workstation GC. All 16 cases completed in 248.67 seconds. Each case used one process launch, five warmup iterations and ten measurement iterations.

Times are microseconds per inference. Error is half the 99.9% confidence interval. Speedup divides the original mean by the replacement mean for the same workload. Allocations are managed bytes per inference from MemoryDiagnoser.

| Workload | Policy | Evaluator | Mean | Median | Error | StdDev | Allocated | Speedup |
| --- | --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Strong squad | Default | Original | 63.5873 | 63.6013 | 0.1297 | 0.0858 | 5,792 B | 1.0× |
| Strong squad | Default | Replacement | 0.7020 | 0.7027 | 0.0047 | 0.0031 | 0 B | 90.6× |
| Strong squad | Rush | Original | 72.8587 | 72.8363 | 0.2405 | 0.1591 | 5,936 B | 1.0× |
| Strong squad | Rush | Replacement | 0.7147 | 0.7137 | 0.0051 | 0.0030 | 0 B | 101.9× |
| Overlapping terms | Default | Original | 63.6539 | 63.6875 | 0.2304 | 0.1205 | 5,792 B | 1.0× |
| Overlapping terms | Default | Replacement | 0.7030 | 0.7031 | 0.0019 | 0.0013 | 0 B | 90.5× |
| Overlapping terms | Rush | Original | 69.6909 | 69.7597 | 0.2482 | 0.1642 | 5,936 B | 1.0× |
| Overlapping terms | Rush | Replacement | 0.7134 | 0.7135 | 0.0043 | 0.0029 | 0 B | 97.7× |
| Unfavorable | Default | Original | 63.3835 | 63.3913 | 0.1474 | 0.0771 | 5,792 B | 1.0× |
| Unfavorable | Default | Replacement | 0.6982 | 0.6983 | 0.0053 | 0.0035 | 0 B | 90.8× |
| Unfavorable | Rush | Original | 70.4310 | 70.4175 | 0.2222 | 0.1322 | 5,936 B | 1.0× |
| Unfavorable | Rush | Replacement | 0.7112 | 0.7106 | 0.0031 | 0.0021 | 0 B | 99.0× |
| Varied batch | Default | Original | 64.2619 | 64.3045 | 0.2287 | 0.1513 | 5,792 B | 1.0× |
| Varied batch | Default | Replacement | 0.7190 | 0.7187 | 0.0016 | 0.0010 | 0 B | 89.4× |
| Varied batch | Rush | Original | 71.0032 | 71.0002 | 0.1043 | 0.0690 | 5,936 B | 1.0× |
| Varied batch | Rush | Replacement | 0.7332 | 0.7327 | 0.0020 | 0.0013 | 0 B | 96.8× |

The historical 25,000-input batch medians were 64.597 µs and 2.009 µs for Default and 69.775 µs and 0.748 µs for Rush, original and replacement respectively. The new batch medians are 64.305 µs and 0.719 µs for Default and 71.000 µs and 0.733 µs for Rush. The allocation counts agree with the historical run.

A diagnostic rerun of the retained historical timing program reproduced the Default gap on the same machine. Its replacement timings were 2.028 µs for Default and 0.734 µs for Rush with runtime defaults. With `DOTNET_TieredCompilation=0` they were 1.103 µs and 1.109 µs. This shows sensitivity to tiered compilation in the old timing setup. BenchmarkDotNet measures each policy in a fresh benchmark process with its own warmup. These timings apply to the measured evaluator workloads on this host. [Benchmark method](VALIDATION.md#benchmarkdotnet)

## Historical integration evidence

Earlier downstream testing recorded six two-client matches with 30 agreeing synchronization, RNG and progress checkpoints through tick 3,000. It also recorded 12 short local matches across native Red Alert and alternate rules. Those runs exercised engine integration. The current NUnit tests exercise evaluator scores and decisions. Whole-engine multiplayer, save and replay compatibility requires separate integration tests.
