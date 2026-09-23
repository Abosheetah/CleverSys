using CleverSys.Shared;
using FluentValidation;
using MediatR;

namespace CleverSys.Application.Common.Behaviors;

/// <summary>
/// سلوك Validation — يتحقق من صحة الأمر قبل تنفيذ الـ Handler ويرجع Result فاشل فوراً عند الأخطاء.
/// </summary>
public sealed class ValidationBehavior<TRequest, TResponse>(IEnumerable<IValidator<TRequest>> validators)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, new()
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var context = new ValidationContext<TRequest>(request);

        var failures = validators
            .Select(validator => validator.Validate(context))
            .SelectMany(result => result.Errors)
            .Where(failure => failure is not null)
            .ToList();

        if (failures.Count != 0)
        {
            var response = new TResponse
            {
                IsSuccess = false,
                Error = string.Join(" | ", failures.Select(failure => failure.ErrorMessage)),
            };

            return response;
        }

        return await next();
    }
}