namespace LoadBalancer.Domain.Models;

/// <summary>
/// Внутренняя модель вклада клиента в нагрузку шарда, используемая в расчетах.
/// </summary>
/// <param name="TenantId">Идентификатор клиента.</param>
/// <param name="LoadShare">Доля нагрузки шарда, создаваемая клиентом.</param>
/// <param name="RequestShare">Доля запросов шарда, приходящаяся на клиента.</param>
/// <param name="DataSizeGb">Объем данных клиента в гигабайтах.</param>
public sealed record TenantContribution(
    string TenantId,
    decimal LoadShare,
    decimal RequestShare,
    decimal DataSizeGb);
