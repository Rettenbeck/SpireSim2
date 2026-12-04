```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method       | HistoricalEntities | Mean        | Error    | StdDev    | Allocated |
|------------- |------------------- |------------:|---------:|----------:|----------:|
| **Reset**        | **60**                 |    **231.4 ns** |  **0.52 ns** |   **0.48 ns** |         **-** |
| LegalActions | 60                 |    560.6 ns |  1.23 ns |   1.09 ns |         - |
| Attack       | 60                 |    538.1 ns |  0.81 ns |   0.75 ns |         - |
| CopyCard     | 60                 |    367.6 ns |  0.73 ns |   0.65 ns |         - |
| **Reset**        | **200**                |    **483.2 ns** |  **0.74 ns** |   **0.66 ns** |         **-** |
| LegalActions | 200                |  1,362.1 ns |  5.74 ns |   4.79 ns |         - |
| Attack       | 200                |    782.2 ns |  0.68 ns |   0.60 ns |         - |
| CopyCard     | 200                |    768.4 ns |  0.62 ns |   0.49 ns |         - |
| **Reset**        | **500**                |  **1,034.4 ns** |  **1.53 ns** |   **1.43 ns** |         **-** |
| LegalActions | 500                |  2,870.5 ns | 13.09 ns |  10.22 ns |         - |
| Attack       | 500                |  1,316.7 ns |  0.91 ns |   0.85 ns |         - |
| CopyCard     | 500                |  1,684.0 ns | 38.19 ns | 112.60 ns |         - |
| **Reset**        | **2000**               |  **3,774.6 ns** |  **7.17 ns** |   **6.70 ns** |         **-** |
| LegalActions | 2000               | 10,535.1 ns | 13.48 ns |  11.26 ns |         - |
| Attack       | 2000               |  4,062.2 ns |  4.94 ns |   4.62 ns |         - |
| CopyCard     | 2000               |  5,629.8 ns | 10.16 ns |   9.51 ns |         - |
