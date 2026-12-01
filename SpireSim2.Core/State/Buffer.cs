namespace SpireSim2.Core;

internal sealed class Buffer<T> where T:struct
{
    internal T[] Items = Array.Empty<T>();
    internal int Count;
    internal void Ensure(int n) { if(Items.Length<n) Array.Resize(ref Items,Math.Max(n,Math.Max(4,Items.Length*2))); }
    internal int Add(T value) { Ensure(Count+1); Items[Count]=value; return Count++; }
    internal void RemoveAt(int i) { Array.Copy(Items,i+1,Items,i,Count-i-1); Items[--Count]=default; }
    internal void CopyFrom(Buffer<T> s) { Ensure(s.Count); Array.Copy(s.Items,Items,s.Count); Count=s.Count; }
    internal ReadOnlySpan<T> Span => Items.AsSpan(0,Count);
}
