using LoadBalancer.Abstractions.Time;

namespace LoadBalancer.Infrastructure.Time;

/// <summary>
/// Реализация источника времени, возвращающая системное UTC-время.
/// </summary>
public sealed class SystemClock : IClock
{
    /// <summary>
    /// Текущее UTC-время операционной системы.
    /// </summary>
    public DateTime UtcNow => DateTime.UtcNow;
}
