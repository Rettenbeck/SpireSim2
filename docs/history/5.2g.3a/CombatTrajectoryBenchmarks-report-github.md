```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method    | Enemies | Mean      | Error     | StdDev    | Allocated |
|---------- |-------- |----------:|----------:|----------:|----------:|
| **RunCombat** | **1**       |  **5.283 μs** | **0.0080 μs** | **0.0075 μs** |         **-** |
| **RunCombat** | **3**       | **15.534 μs** | **0.0173 μs** | **0.0153 μs** |         **-** |
