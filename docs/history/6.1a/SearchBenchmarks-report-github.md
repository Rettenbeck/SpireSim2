```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26300.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method | Depth | Mean     | Error    | StdDev   | Gen0   | Allocated |
|------- |------ |---------:|---------:|---------:|-------:|----------:|
| **Run**    | **2**     | **10.06 μs** | **0.132 μs** | **0.117 μs** | **2.5787** |   **5.28 KB** |
| **Run**    | **4**     | **54.02 μs** | **0.342 μs** | **0.303 μs** | **5.0049** |  **10.33 KB** |
