namespace Credible.Server.Authentication;

public class LogAdminTokenStartupService : IHostedService
{
    private readonly IAdminTokenProvider _adminTokenProvider;

    public LogAdminTokenStartupService(IAdminTokenProvider adminTokenProvider)
    {
        _adminTokenProvider = adminTokenProvider;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine($"Token for administrative access (use as password): {_adminTokenProvider.Token}");
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}
