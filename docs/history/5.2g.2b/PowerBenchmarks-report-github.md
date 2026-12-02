```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method               | Mean       | Error    | StdDev    | Median     | Gen0   | Allocated |
|--------------------- |-----------:|---------:|----------:|-----------:|-------:|----------:|
| ApplyBuffNew         |   255.3 ns |  2.51 ns |   1.96 ns |   254.8 ns |      - |         - |
| ApplyBuffStack       |   178.1 ns |  0.40 ns |   0.34 ns |   178.1 ns |      - |         - |
| NestedEventChain     | 1,039.1 ns |  2.16 ns |   1.81 ns | 1,039.3 ns |      - |         - |
| CopyModifiedCard     |   247.3 ns |  4.98 ns |  11.44 ns |   242.5 ns |      - |         - |
| ComplexStateClone    | 1,135.8 ns | 46.96 ns | 124.53 ns | 1,109.6 ns | 2.3975 |    5016 B |
| ComplexStateCopyFrom |   410.8 ns |  4.81 ns |   3.76 ns |   409.9 ns |      - |         - |
