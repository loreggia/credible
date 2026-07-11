namespace Credible.Server.Infrastructure;

public interface ICommandHandler<in TRequest> : ICommandHandler
{
    Task HandleAsync(TRequest request, CancellationToken cancellationToken = default);
}

public interface ICommandHandler : IRequestHandler
{
}

public interface IRequestHandler<in TRequest, TResponse> : IRequestHandler
{
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken = default);
}

public interface IRequestHandler<TResponse> : IRequestHandler
{
    Task<TResponse> HandleAsync(CancellationToken cancellationToken = default);
}

public interface IRequestHandler
{
}
