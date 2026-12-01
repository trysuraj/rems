namespace Rems.SharedKernel.Abstractions;

/// <summary>Thin abstraction over the system clock so tests can control time.</summary>
public interface IClock
{
    DateTimeOffset UtcNow { get; }
    DateOnly Today => DateOnly.FromDateTime(UtcNow.UtcDateTime);
}

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
