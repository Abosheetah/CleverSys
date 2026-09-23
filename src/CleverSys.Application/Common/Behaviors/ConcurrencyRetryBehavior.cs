using CleverSys.Application.Abstractions;
using CleverSys.Shared;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Common.Behaviors;

public sealed class ConcurrencyRetryBehavior<TRequest, TResponse>(IUnitOfWork unitOfWork)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, new()
{
    private const int MaxAttempts = 12;

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await next();
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                unitOfWork.ClearChanges();
                var delay = Random.Shared.Next(10, 31) * attempt;
                await Task.Delay(TimeSpan.FromMilliseconds(delay), cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                unitOfWork.ClearChanges();
                return new TResponse
                {
                    IsSuccess = false,
                    Error = "تعارضت البيانات مع عملية أخرى. أعد المحاولة."
                };
            }
        }
    }
}
