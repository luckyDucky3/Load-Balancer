namespace LoadBalancer.Abstractions.Time;

/// <summary>
/// Абстракция источника текущего времени.
/// </summary>
public interface IClock
{
    /// <summary>
    /// Текущее время в UTC.
    /// </summary>
    DateTime UtcNow { get; }
}
