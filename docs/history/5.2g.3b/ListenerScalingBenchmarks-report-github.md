```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method            | Listeners | Mean       | Error   | StdDev  | Allocated |
|------------------ |---------- |-----------:|--------:|--------:|----------:|
| **Reset**             | **0**         |   **141.2 ns** | **0.14 ns** | **0.13 ns** |         **-** |
| Attack            | 0         |   390.5 ns | 1.28 ns | 1.13 ns |         - |
| RegisterAndRemove | 0         |   298.8 ns | 0.29 ns | 0.26 ns |         - |
| **Reset**             | **1**         |   **145.0 ns** | **0.44 ns** | **0.39 ns** |         **-** |
| Attack            | 1         |   538.6 ns | 0.69 ns | 0.65 ns |         - |
| RegisterAndRemove | 1         |   319.8 ns | 0.52 ns | 0.46 ns |         - |
| **Reset**             | **8**         |   **156.8 ns** | **0.41 ns** | **0.38 ns** |         **-** |
| Attack            | 8         | 1,003.5 ns | 1.97 ns | 1.75 ns |         - |
| RegisterAndRemove | 8         |   373.6 ns | 0.73 ns | 0.69 ns |         - |
| **Reset**             | **32**        |   **197.2 ns** | **0.44 ns** | **0.39 ns** |         **-** |
| Attack            | 32        | 2,691.5 ns | 4.16 ns | 3.89 ns |         - |
| RegisterAndRemove | 32        |   431.4 ns | 0.55 ns | 0.49 ns |         - |
