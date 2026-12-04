```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method            | Listeners | Mean       | Error   | StdDev  | Allocated |
|------------------ |---------- |-----------:|--------:|--------:|----------:|
| **Reset**             | **0**         |   **136.1 ns** | **0.21 ns** | **0.18 ns** |         **-** |
| Attack            | 0         |   411.4 ns | 0.46 ns | 0.43 ns |         - |
| RegisterAndRemove | 0         |   278.2 ns | 0.79 ns | 0.74 ns |         - |
| **Reset**             | **1**         |   **138.5 ns** | **0.24 ns** | **0.22 ns** |         **-** |
| Attack            | 1         |   581.1 ns | 1.41 ns | 1.25 ns |         - |
| RegisterAndRemove | 1         |   305.4 ns | 0.30 ns | 0.27 ns |         - |
| **Reset**             | **8**         |   **150.8 ns** | **0.23 ns** | **0.21 ns** |         **-** |
| Attack            | 8         |   979.9 ns | 1.43 ns | 1.26 ns |         - |
| RegisterAndRemove | 8         |   322.6 ns | 1.14 ns | 1.01 ns |         - |
| **Reset**             | **32**        |   **191.7 ns** | **0.39 ns** | **0.35 ns** |         **-** |
| Attack            | 32        | 2,556.4 ns | 2.62 ns | 2.45 ns |         - |
| RegisterAndRemove | 32        |   413.8 ns | 0.95 ns | 0.84 ns |         - |
