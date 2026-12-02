```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method            | Mean       | Error    | StdDev   | Allocated |
|------------------ |-----------:|---------:|---------:|----------:|
| AutoPlayReshuffle | 2,547.7 ns | 16.50 ns | 13.78 ns |         - |
| ReplayAttack      |   996.0 ns |  7.79 ns |  6.51 ns |         - |
