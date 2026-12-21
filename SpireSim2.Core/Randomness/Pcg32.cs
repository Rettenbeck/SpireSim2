namespace SpireSim2.Core;

public struct Pcg32
{
    private ulong state, increment;
    internal readonly (ulong State, ulong Increment) Snapshot => (state, increment);
    // Cold-path restoration: do not seed or advance the stored stream.
    internal static Pcg32 Restore(ulong state, ulong increment)
    {
        if ((increment & 1UL) == 0) throw new InvalidDataException("PCG increment must be odd.");
        return new Pcg32 { state = state, increment = increment };
    }
    public Pcg32(ulong seed, ulong stream) { state=0; increment=unchecked((stream<<1)|1); NextUInt(); state=unchecked(state+seed); NextUInt(); }
    public uint NextUInt() { ulong old=state; state=unchecked(old*6364136223846793005UL+increment); uint x=(uint)(((old>>18)^old)>>27); int rot=(int)(old>>59); return (x>>rot)|(x<<((-rot)&31)); }
    public int NextInt(int bound) { if(bound<=0) throw new ArgumentOutOfRangeException(nameof(bound)); uint b=(uint)bound, threshold=unchecked(0u-b)%b; uint x; do { x=NextUInt(); } while(x<threshold); return (int)(x%b); }
}
