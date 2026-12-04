```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method               | Mean       | Error   | StdDev  | Gen0   | Allocated |
|--------------------- |-----------:|--------:|--------:|-------:|----------:|
| ApplyBuffNew         |   255.2 ns | 1.22 ns | 1.15 ns |      - |         - |
| ApplyBuffStack       |   177.2 ns | 0.17 ns | 0.15 ns |      - |         - |
| NestedEventChain     | 1,095.7 ns | 0.87 ns | 0.68 ns |      - |         - |
| CopyModifiedCard     |   235.7 ns | 0.35 ns | 0.33 ns |      - |         - |
| ComplexStateClone    |   994.3 ns | 3.27 ns | 2.89 ns | 2.3975 |    5016 B |
| ComplexStateCopyFrom |   399.8 ns | 0.35 ns | 0.31 ns |      - |         - |
