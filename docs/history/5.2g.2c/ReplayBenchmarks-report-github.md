```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method            | Mean     | Error     | StdDev    | Allocated |
|------------------ |---------:|----------:|----------:|----------:|
| AutoPlayReshuffle | 2.631 μs | 0.0066 μs | 0.0062 μs |         - |
| ReplayAttack      | 1.088 μs | 0.0031 μs | 0.0029 μs |         - |
