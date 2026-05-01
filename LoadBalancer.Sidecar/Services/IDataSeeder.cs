namespace LoadBalancer.Sidecar.Services;

public interface IDataSeeder
{
    Task SeedAsync(CancellationToken cancellationToken);
}
