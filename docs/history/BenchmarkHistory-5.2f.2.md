# Benchmark history (ns)

| Benchmark | 4 | 5.1 |
|---|---:|---:|
| Clone 20 | 586.1 | 579.0 |
| Clone 40 | 721.7 | 700.1 |
| Clone 80 | 930.2 | 971.4 |
| CopyFrom 20 | 205.5 | 208.0 |
| CopyFrom 40 | 266.9 | 272.1 |
| CopyFrom 80 | 372.3 | 376.9 |
| FullSelection | 394.94 | 375.538 |
| ResumeSelection | 193.61 | 212.305 |
| LegalSelections | 11.24 | 9.700 |
| Simulation | 327.7 | 329.6 |
| Events | 540.0 | 558.4 |
| AreaMultiHit | — | 686.6 |

All non-Clone benchmarks: 0 B allocated. Clone: 2880 / 3800 / 5640 B in both phases. User measurements.

## Phase 5.2a (user measured, 77 tests passed)
Clone 20/40/80: 563.8/703.6/917.5 ns; 2880/3800/5640 B. CopyFrom: 204.5/270.8/376.5 ns, 0 B. FullSelection 371.779 ns; ResumeSelection 219.848 ns; LegalSelections 9.740 ns; Simulation 325.1 ns; Event 558.5 ns; AreaMultiHit 674.2 ns. All non-Clone benchmarks 0 B.

Phase 5.2c (user, 104/104 tests): Clone 20/40/80 701.7/839.3/950.8 ns, 2896/3816/5656 B; CopyFrom 212.1/275.8/376.3 ns; FullSelection 403.18 ns, Resume 212.16 ns, Legal 10.31 ns; Simulation 338.3 ns, Event 573.4 ns, AreaMultiHit 750.9 ns. All non-Clone benchmarks zero allocated. Phase 5.2d.1 adds PowerBenchmarks; reset included in action benchmarks, warmed buffers.

## Phase 5.2d.1 (user measured, 116/116 tests)
Clone 20/40/80: 613.3/718.4/938.1 ns; 2912/3832/5672 B. CopyFrom 207.7/270.4/379.1 ns. FullSelection 423.66 ns; ResumeSelection 233.19 ns; LegalSelections 12.66 ns; Simulation 361.6 ns; Event 612.4 ns; AreaMultiHit 774.2 ns. ApplyBuffNew 261.2 ns; ApplyBuffStack 176.9 ns; NestedEventChain 925.3 ns; CopyModifiedCard 243.2 ns; ComplexStateClone 1027.8 ns / 5000 B; ComplexStateCopyFrom 401.0 ns. All non-Clone benchmarks 0 B.

## Phase 5.2e.1 (user measurements; 137 tests passed)
Clone 20/40/80: 588.3/700.6/932.6 ns, 2920/3840/5680 B. CopyFrom: 207.8/265.0/368.8 ns, 0 B. FullSelection 404.98 ns; ResumeSelection 229.85 ns; LegalSelections 12.54 ns; Event 604.7 ns; AreaMultiHit 831.9 ns; Simulation 323.6 ns. ApplyBuffNew 256.6 ns; ApplyBuffStack 176.1 ns; NestedEventChain 965.9 ns; CopyModifiedCard 241.9 ns; ComplexStateClone 978.0 ns / 5008 B; ComplexStateCopyFrom 399.6 ns. All non-Clone cases 0 B.
