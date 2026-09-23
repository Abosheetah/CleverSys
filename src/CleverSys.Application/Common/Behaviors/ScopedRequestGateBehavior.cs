using MediatR;

namespace CleverSys.Application.Common.Behaviors;

/// <summary>
/// يسلسل كل MediatR Send داخل الـ Scope — يضمن ألا تتنافس استعلامات متوازية
/// (كـ NavMenu والصفحة) على نفس AppDbContext المشترك في نفس الوقت.
/// </summary>
public sealed class ScopedRequestGateBehavior<TRequest, TResponse>(ScopedRequestGate gate)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        => gate.ExecuteAsync(() => next());
}