```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method    | Enemies | Mean      | Error     | StdDev    | Allocated |
|---------- |-------- |----------:|----------:|----------:|----------:|
| **RunCombat** | **1**       |  **4.917 μs** | **0.0052 μs** | **0.0047 μs** |         **-** |
| **RunCombat** | **3**       | **14.648 μs** | **0.0123 μs** | **0.0103 μs** |         **-** |
