using Stokora.Core.Contracts;

namespace Stokora.Core;

public static class MovementMapping
{
    // Existing SQLite values are zero-based. Public v2 contracts are one-based.
    public static StockMovementKind ToContract(this MovementKind value) =>
        Enum.IsDefined(value) ? (StockMovementKind)((int)value + 1) : throw new ArgumentOutOfRangeException(nameof(value));

    public static MovementKind ToDomain(this StockMovementKind value) =>
        Enum.IsDefined(value) ? (MovementKind)((int)value - 1) : throw new ArgumentOutOfRangeException(nameof(value));
}
