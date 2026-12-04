```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method | Enemies | Override | Mean     | Error   | StdDev   | Median   | Allocated |
|------- |-------- |--------- |---------:|--------:|---------:|---------:|----------:|
| **Reset**  | **1**       | **False**    | **143.8 ns** | **0.75 ns** |  **0.67 ns** | **143.8 ns** |         **-** |
| Strike | 1       | False    | 385.4 ns | 0.39 ns |  0.35 ns | 385.4 ns |         - |
| Area   | 1       | False    | 621.6 ns | 1.20 ns |  1.06 ns | 621.7 ns |         - |
| **Reset**  | **1**       | **True**     | **167.0 ns** | **3.38 ns** |  **8.61 ns** | **167.9 ns** |         **-** |
| Strike | 1       | True     | 420.4 ns | 8.39 ns | 12.56 ns | 410.4 ns |         - |
| Area   | 1       | True     | 656.6 ns | 0.87 ns |  0.77 ns | 656.5 ns |         - |
| **Reset**  | **3**       | **False**    | **147.6 ns** | **0.36 ns** |  **0.32 ns** | **147.5 ns** |         **-** |
| Strike | 3       | False    | 391.9 ns | 1.53 ns |  1.43 ns | 391.5 ns |         - |
| Area   | 3       | False    | 900.2 ns | 1.17 ns |  1.10 ns | 900.2 ns |         - |
| **Reset**  | **3**       | **True**     | **157.0 ns** | **0.74 ns** |  **0.69 ns** | **156.9 ns** |         **-** |
| Strike | 3       | True     | 416.0 ns | 0.88 ns |  0.78 ns | 416.0 ns |         - |
| Area   | 3       | True     | 921.1 ns | 0.74 ns |  0.65 ns | 921.2 ns |         - |
