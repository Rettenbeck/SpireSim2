```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method          | Mean      | Error    | StdDev   | Allocated |
|---------------- |----------:|---------:|---------:|----------:|
| FullSelection   | 436.66 ns | 0.490 ns | 0.434 ns |         - |
| ResumeSelection | 219.46 ns | 0.681 ns | 0.637 ns |         - |
| LegalSelections |  10.84 ns | 0.044 ns | 0.039 ns |         - |
