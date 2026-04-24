namespace LoadBalancer.Contracts.Requests;

/// <summary>
/// Входная модель вклада клиента в нагрузку шарда.
/// </summary>
/// <param name="TenantId">Идентификатор клиента.</param>
/// <param name="LoadShare">Доля общей нагрузки шарда, создаваемая клиентом.</param>
/// <param name="RequestShare">Доля общего числа запросов шарда, приходящаяся на клиента.</param>
/// <param name="DataSizeGb">Объем данных клиента в гигабайтах.</param>
public sealed record TenantContributionInput(
    string TenantId,
    decimal LoadShare,
    decimal RequestShare,
    decimal DataSizeGb);
