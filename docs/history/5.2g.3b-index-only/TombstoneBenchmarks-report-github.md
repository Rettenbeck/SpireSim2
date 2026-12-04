```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method       | HistoricalEntities | Mean       | Error    | StdDev    | Allocated |
|------------- |------------------- |-----------:|---------:|----------:|----------:|
| **Reset**        | **60**                 |   **239.3 ns** |  **0.19 ns** |   **0.17 ns** |         **-** |
| LegalActions | 60                 |   143.3 ns |  0.36 ns |   0.34 ns |         - |
| Attack       | 60                 |   539.5 ns |  1.18 ns |   1.10 ns |         - |
| CopyCard     | 60                 |   379.3 ns |  0.46 ns |   0.41 ns |         - |
| **Reset**        | **200**                |   **485.3 ns** |  **0.71 ns** |   **0.66 ns** |         **-** |
| LegalActions | 200                |   143.2 ns |  0.31 ns |   0.27 ns |         - |
| Attack       | 200                |   789.9 ns |  1.32 ns |   1.23 ns |         - |
| CopyCard     | 200                |   760.9 ns |  1.96 ns |   1.64 ns |         - |
| **Reset**        | **500**                | **1,046.6 ns** |  **8.10 ns** |   **7.18 ns** |         **-** |
| LegalActions | 500                |   167.1 ns |  5.57 ns |  16.43 ns |         - |
| Attack       | 500                | 1,438.5 ns | 26.65 ns |  30.69 ns |         - |
| CopyCard     | 500                | 1,730.7 ns | 34.26 ns |  68.42 ns |         - |
| **Reset**        | **2000**               | **3,867.1 ns** | **71.23 ns** | **124.75 ns** |         **-** |
| LegalActions | 2000               |   143.7 ns |  1.98 ns |   1.54 ns |         - |
| Attack       | 2000               | 4,176.6 ns | 56.81 ns |  53.14 ns |         - |
| CopyCard     | 2000               | 5,871.8 ns | 15.05 ns |  12.57 ns |         - |
