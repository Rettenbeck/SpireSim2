```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method          | Mean      | Error    | StdDev   | Allocated |
|---------------- |----------:|---------:|---------:|----------:|
| FullSelection   | 435.79 ns | 0.515 ns | 0.482 ns |         - |
| ResumeSelection | 204.77 ns | 0.383 ns | 0.358 ns |         - |
| LegalSelections |  10.09 ns | 0.011 ns | 0.008 ns |         - |
