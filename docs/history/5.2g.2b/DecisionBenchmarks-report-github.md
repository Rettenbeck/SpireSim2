```

BenchmarkDotNet v0.14.0, Windows 11 (10.0.26200.9974)
Unknown processor
.NET SDK 10.0.204
  [Host]     : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2
  DefaultJob : .NET 8.0.34 (8.0.3426.52217), X64 RyuJIT AVX2


```
| Method          | Mean      | Error    | StdDev   | Allocated |
|---------------- |----------:|---------:|---------:|----------:|
| FullSelection   | 416.14 ns | 1.141 ns | 1.067 ns |         - |
| ResumeSelection | 224.78 ns | 0.409 ns | 0.382 ns |         - |
| LegalSelections |  10.21 ns | 0.056 ns | 0.049 ns |         - |
