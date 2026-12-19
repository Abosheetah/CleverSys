using CleverSys.Application.Abstractions;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using MediatR;

namespace CleverSys.Application.Common.Behaviors;

/// <summary>
/// بوابة واحدة لكل أمر كتابة: تتحقق من صلاحية الوحدة قبل تنفيذ أي أثر جانبي،
/// ثم تسأل بوابة الترخيص. الأوامر غير المربوطة بصلاحية تُرفض ولا تُنفَّذ.
/// </summary>
public sealed class PermissionBehavior<TRequest, TResponse>(
    ICurrentUser currentUser,
    ILicenseGate licenseGate)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : Result, new()
{
    public Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        // الاستعلامات لا تخضع للبوابة، البوابة للأوامر فقط.
        if (!CommandPermissionMap.IsCommand(typeof(TRequest)))
        {
            return next();
        }

        var decision = CommandPermissionMap.Resolve(typeof(TRequest));

        switch (decision.Kind)
        {
            case GateDecisionKind.System:
                break;

            case GateDecisionKind.Unmapped:
                return Task.FromResult(Reject(
                    $"الأمر «{typeof(TRequest).Name}» غير مربوط بصلاحية، فتم رفضه. أضف له صلاحية في خريطة الصلاحيات."));

            case GateDecisionKind.AdminOnly:
                if (currentUser.Role != UserRole.Admin)
                {
                    return Task.FromResult(Reject("هذا الإجراء للمالك أو الأدمن فقط."));
                }

                break;

            default:
                if (!decision.Permissions.Any(currentUser.HasPermission))
                {
                    return Task.FromResult(Reject("ليس لديك صلاحية تنفيذ هذا الإجراء."));
                }

                break;
        }

        // أوامر الطباعة وتفعيل الترخيص تعمل حتى لو كانت النسخة للقراءة فقط.
        if (!IsLicenseExempt(typeof(TRequest)) && !licenseGate.AllowsWrite(out var licenseError))
        {
            return Task.FromResult(Reject(licenseError ?? "النسخة غير مفعّلة، لا يمكن تنفيذ عمليات جديدة."));
        }

        return next();
    }

    private static bool IsLicenseExempt(Type requestType) =>
        requestType.IsDefined(typeof(LicenseExemptAttribute), inherit: false);

    private static TResponse Reject(string message) => new()
    {
        IsSuccess = false,
        Error = message,
    };
    }
