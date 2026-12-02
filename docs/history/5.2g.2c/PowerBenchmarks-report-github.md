```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method               | Mean       | Error   | StdDev  | Gen0   | Allocated |
|--------------------- |-----------:|--------:|--------:|-------:|----------:|
| ApplyBuffNew         |   252.7 ns | 0.54 ns | 0.50 ns |      - |         - |
| ApplyBuffStack       |   178.0 ns | 0.21 ns | 0.18 ns |      - |         - |
| NestedEventChain     | 1,097.5 ns | 2.07 ns | 1.83 ns |      - |         - |
| CopyModifiedCard     |   222.1 ns | 0.49 ns | 0.41 ns |      - |         - |
| ComplexStateClone    |   975.7 ns | 5.57 ns | 4.65 ns | 2.3975 |    5016 B |
| ComplexStateCopyFrom |   400.0 ns | 0.84 ns | 0.79 ns |      - |         - |
