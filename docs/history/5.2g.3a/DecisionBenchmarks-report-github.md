```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method          | Mean      | Error    | StdDev   | Allocated |
|---------------- |----------:|---------:|---------:|----------:|
| FullSelection   | 420.84 ns | 0.756 ns | 0.707 ns |         - |
| ResumeSelection | 215.48 ns | 0.327 ns | 0.290 ns |         - |
| LegalSelections |  10.11 ns | 0.017 ns | 0.015 ns |         - |
