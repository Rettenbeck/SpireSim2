```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method | Enemies | Override | Mean       | Error   | StdDev  | Allocated |
|------- |-------- |--------- |-----------:|--------:|--------:|----------:|
| **Reset**  | **1**       | **False**    |   **137.7 ns** | **0.30 ns** | **0.28 ns** |         **-** |
| Strike | 1       | False    |   405.3 ns | 0.41 ns | 0.36 ns |         - |
| Area   | 1       | False    |   589.7 ns | 0.83 ns | 0.78 ns |         - |
| **Reset**  | **1**       | **True**     |   **145.5 ns** | **0.46 ns** | **0.41 ns** |         **-** |
| Strike | 1       | True     |   440.6 ns | 0.63 ns | 0.56 ns |         - |
| Area   | 1       | True     |   624.4 ns | 1.23 ns | 1.15 ns |         - |
| **Reset**  | **3**       | **False**    |   **141.4 ns** | **0.32 ns** | **0.30 ns** |         **-** |
| Strike | 3       | False    |   412.8 ns | 0.68 ns | 0.56 ns |         - |
| Area   | 3       | False    | 1,083.0 ns | 3.19 ns | 2.98 ns |         - |
| **Reset**  | **3**       | **True**     |   **150.5 ns** | **0.22 ns** | **0.21 ns** |         **-** |
| Strike | 3       | True     |   447.5 ns | 0.27 ns | 0.22 ns |         - |
| Area   | 3       | True     | 1,129.0 ns | 1.80 ns | 1.69 ns |         - |
