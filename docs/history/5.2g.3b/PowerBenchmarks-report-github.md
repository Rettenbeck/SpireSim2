```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method               | Mean       | Error   | StdDev  | Gen0   | Allocated |
|--------------------- |-----------:|--------:|--------:|-------:|----------:|
| ApplyBuffNew         |   270.4 ns | 0.94 ns | 0.88 ns |      - |         - |
| ApplyBuffStack       |   183.5 ns | 0.28 ns | 0.24 ns |      - |         - |
| NestedEventChain     | 1,095.8 ns | 1.96 ns | 1.84 ns |      - |         - |
| CopyModifiedCard     |   238.9 ns | 0.46 ns | 0.43 ns |      - |         - |
| ComplexStateClone    | 1,002.1 ns | 3.95 ns | 3.50 ns | 2.4357 |    5096 B |
| ComplexStateCopyFrom |   421.8 ns | 2.60 ns | 2.43 ns |      - |         - |
