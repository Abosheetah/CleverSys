using CleverSys.Application.Abstractions;
using CleverSys.Application.Common.Behaviors;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using CleverSys.Application.Features.Misc;
using CleverSys.Application.Features.Sales;
using CleverSys.Application.Features.Unmapped;
using MediatR;
using System.Reflection;

namespace CleverSys.CostFlow.Tests
{

/// <summary>
/// بوابة الصلاحيات والترخيص: أي أمر كتابة يُرفض بلا صلاحية، وأي أمر غير مربوط بصلاحية
/// يُرفض كذلك، والاستعلامات لا تُمس. الاختبار المعماري هو الحارس الذي يمنع عودة الانقطاع.
/// </summary>
public sealed class PermissionGateTests
{
    private sealed class FakeUser : ICurrentUser
    {
        private readonly UserRole? _role;
        private readonly long _flags;

        public FakeUser(UserRole? role, long flags = 0)
        {
            _role = role;
            _flags = flags;
        }

        public Guid? UserId { get; private set; } = Guid.NewGuid();
        public string? Username => "tester";
        public UserRole? Role => _role;
        public long PermissionFlags => _flags;
        public bool IsAuthenticated => _role.HasValue;

        public bool HasPermission(SystemPermission permission) =>
            _role.HasValue && SystemPermissionPolicy.HasPermission(_role.Value, _flags, permission);

        public void SetSession(Guid? userId, string? username, UserRole? role = null, long permissionFlags = 0)
        {
        }

        public void Clear()
        {
        }
    }

    private sealed class FakeLicenseGate : ILicenseGate
    {
        private readonly bool _allow;
        private readonly string? _error;

        public FakeLicenseGate(bool allow, string? error = null)
        {
            _allow = allow;
            _error = error;
        }

        public bool AllowsWrite(out string? error)
        {
            error = _error;
            return _allow;
        }
    }

    private static Task<Result> RunAsync<TRequest>(
        TRequest request,
        ICurrentUser user,
        ILicenseGate? gate = null)
        where TRequest : IRequest<Result>
    {
        var behavior = new PermissionBehavior<TRequest, Result>(user, gate ?? new FakeLicenseGate(true));
        return behavior.Handle(request, _ => Task.FromResult(new Result()), CancellationToken.None);
    }

    [Fact]
    public async Task SalesCommand_IsAllowedWithQuickSalePermissionOnly()
    {
        var user = new FakeUser(UserRole.Cashier, (long)SystemPermission.QuickSale);

        var result = await RunAsync(new ProbeSalesCommand("بيع سريع"), user);

        Assert.True(result.IsSuccess, result.Error);
    }

    [Fact]
    public async Task SalesCommand_IsDeniedWhenTheUserHasAnotherModuleOnly()
    {
        // الصلاحيات الصريحة تستبدل صلاحيات الدور بالكامل: هذه ليست من صلاحيات المبيعات
        var user = new FakeUser(UserRole.Cashier, (long)SystemPermission.Items);

        var result = await RunAsync(new ProbeSalesCommand("بيع"), user);

        Assert.False(result.IsSuccess);
        Assert.Contains("صلاحية", result.Error);
    }

    [Fact]
    public async Task UnmappedCommand_IsRejectedInsteadOfRunning()
    {
        var user = new FakeUser(UserRole.Admin);

        var result = await RunAsync(new ProbeUnmappedCommand(), user);

        Assert.False(result.IsSuccess);
        Assert.Contains("غير مربوط بصلاحية", result.Error);
    }

    [Fact]
    public async Task LicenseGate_BlocksACommandTheUserIsAllowedToRun()
    {
        var user = new FakeUser(UserRole.Admin);
        var gate = new FakeLicenseGate(false, "انتهت التجربة، فعّل النسخة للمتابعة.");

        var result = await RunAsync(new ProbeSalesCommand("بيع"), user, gate);

        Assert.False(result.IsSuccess);
        Assert.Contains("انتهت التجربة", result.Error);
    }

    [Fact]
    public async Task LoginCommand_BypassesTheGate()
    {
        var user = new FakeUser(null);

        var result = await RunAsync(new LoginCommand("admin", "secret"), user);

        Assert.True(result.IsSuccess, result.Error);
    }

    [Fact]
    public void EveryCommandInTheApplication_HasAGateDecision()
    {
        var assembly = typeof(ProbeSalesCommand).Assembly;
        // أمر الاختبار «ProbeUnmappedCommand» مقصود أنه بلا صلاحية لاختبار الرفض، فلا يُحسب هنا.
        var commands = CommandTypes(assembly)
            .Where(type => type != typeof(ProbeUnmappedCommand))
            .ToList();

        Assert.NotEmpty(commands);

        var unmapped = commands
            .Where(type => CommandPermissionMap.Resolve(type).Kind == GateDecisionKind.Unmapped)
            .Select(type => type.FullName ?? type.Name)
            .OrderBy(name => name)
            .ToList();

        Assert.True(unmapped.Count == 0, "أوامر بلا صلاحية: " + string.Join(" | ", unmapped));
    }

    [Fact]
    public void EveryCommandInTheApplication_ReturnsAResult()
    {
        // لو رجع الأمر نوعاً آخر فلن تُطبَّق عليه البوابة أصلاً، فيمرّ بلا صلاحية.
        var offenders = CommandTypes(typeof(ProbeSalesCommand).Assembly)
            .Where(type => !typeof(Result).IsAssignableFrom(ResponseType(type)))
            .Select(type => type.FullName ?? type.Name)
            .OrderBy(name => name)
            .ToList();

        Assert.True(offenders.Count == 0, "أوامر لا ترجع Result: " + string.Join(" | ", offenders));
    }

    private static List<Type> CommandTypes(Assembly assembly) => assembly
        .GetTypes()
        .Where(type => type is { IsClass: true, IsAbstract: false } && CommandPermissionMap.IsCommand(type))
        .Where(type => type.GetInterfaces().Any(IsRequestInterface))
        .ToList();

    private static bool IsRequestInterface(Type type) =>
        type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IRequest<>);

    private static Type ResponseType(Type commandType) =>
        commandType.GetInterfaces().First(IsRequestInterface).GetGenericArguments()[0];
}

}

namespace CleverSys.Application.Features.Sales
{
    /// <summary>أمر اختباري في مساحة اسم المبيعات، حتى لا نحتاج بناء أمر حقيقي.</summary>
    public sealed record ProbeSalesCommand(string Note) : IRequest<Result>;
}

namespace CleverSys.Application.Features.Unmapped
{
    public sealed record ProbeUnmappedCommand : IRequest<Result>;
}

namespace CleverSys.Application.Features.Misc
{
    /// <summary>اسمه LoginCommand عمداً: الأوامر الداخلية تُستثنى بالاسم قبل أي خريطة.</summary>
    public sealed record LoginCommand(string Username, string Password) : IRequest<Result>;
}
