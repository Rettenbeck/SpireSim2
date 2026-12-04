```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method       | HistoricalEntities | Mean       | Error   | StdDev  | Allocated |
|------------- |------------------- |-----------:|--------:|--------:|----------:|
| **Reset**        | **60**                 |   **239.3 ns** | **0.59 ns** | **0.55 ns** |         **-** |
| LegalActions | 60                 |   141.9 ns | 0.76 ns | 0.71 ns |         - |
| Attack       | 60                 |   502.6 ns | 0.32 ns | 0.29 ns |         - |
| CopyCard     | 60                 |   378.9 ns | 0.67 ns | 0.60 ns |         - |
| **Reset**        | **200**                |   **501.9 ns** | **0.50 ns** | **0.41 ns** |         **-** |
| LegalActions | 200                |   140.7 ns | 0.50 ns | 0.46 ns |         - |
| Attack       | 200                |   754.9 ns | 1.52 ns | 1.27 ns |         - |
| CopyCard     | 200                |   759.4 ns | 1.93 ns | 1.71 ns |         - |
| **Reset**        | **500**                | **1,046.0 ns** | **1.19 ns** | **1.06 ns** |         **-** |
| LegalActions | 500                |   140.3 ns | 0.75 ns | 0.67 ns |         - |
| Attack       | 500                | 1,294.3 ns | 0.81 ns | 0.67 ns |         - |
| CopyCard     | 500                | 1,605.3 ns | 2.33 ns | 2.06 ns |         - |
| **Reset**        | **2000**               | **3,786.3 ns** | **4.82 ns** | **4.51 ns** |         **-** |
| LegalActions | 2000               |   142.9 ns | 0.31 ns | 0.26 ns |         - |
| Attack       | 2000               | 4,008.5 ns | 3.94 ns | 3.68 ns |         - |
| CopyCard     | 2000               | 5,598.6 ns | 7.44 ns | 6.60 ns |         - |
