namespace OpenModbus.QualityGates;

internal readonly record struct Ratio(int Covered, int Count)
{
    /// <summary>Code without branches has nothing left to cover.</summary>
    public decimal Percent => Count == 0 ? 100 : 100m * Covered / Count;
}
