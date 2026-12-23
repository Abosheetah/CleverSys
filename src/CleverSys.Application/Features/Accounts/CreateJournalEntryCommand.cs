using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.Accounts;

public sealed record JournalEntryLineRequest(Guid AccountId, decimal Debit, decimal Credit, string? Description);

public sealed record CreateJournalEntryCommand(
    DateTime PostingDate,
    string? Description,
    Guid? CreatedByUserId,
    List<JournalEntryLineRequest> Lines)
    : IRequest<Result<CreateJournalEntryResult>>;

public sealed record CreateJournalEntryResult(
    Guid Id,
    string Number,
    DateTime PostingDate,
    decimal DebitTotal,
    decimal CreditTotal);

public sealed class CreateJournalEntryCommandValidator : AbstractValidator<CreateJournalEntryCommand>
{
    public CreateJournalEntryCommandValidator()
    {
        RuleFor(x => x.PostingDate).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty().WithMessage("يجب إضافة طرف واحد على الأقل.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.AccountId).NotEmpty().WithMessage("الحساب مطلوب.");
            line.RuleFor(x => x.Debit).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.Credit).GreaterThanOrEqualTo(0);
        });
        RuleFor(x => x).Must(x => x.Lines.All(l => l.Debit == 0 || l.Credit == 0))
            .WithMessage("الطرف الواحد لا يمكن أن يكون مديناً ودائناً معاً.");
    }
}

public sealed class CreateJournalEntryCommandHandler(
    IRepository<JournalEntry> entries,
    IPostingService postingService,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
    : IRequestHandler<CreateJournalEntryCommand, Result<CreateJournalEntryResult>>
{
    public async Task<Result<CreateJournalEntryResult>> Handle(CreateJournalEntryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<CreateJournalEntryResult>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل قيد محاسبي.");
        }

        if (request.Lines.Any(l => l.Debit == 0 && l.Credit == 0))
        {
            return Result<CreateJournalEntryResult>.Failure("الطرف بلا قيمة — حدد مديناً أو دائناً.");
        }

        var createdBy = request.CreatedByUserId ?? currentUser.UserId.Value;

        // القيد اليدوي يمر من نفس خدمة الترحيل الموحدة — فلا فحص فترة مكرر هنا ولا مسار يفلت منه.
        var posting = await postingService.PostAsync(new PostJournalEntryRequest(
            JournalType.General,
            request.PostingDate,
            request.Description,
            createdBy,
            request.Lines
                .Select(l => new PostingLine(l.AccountId, l.Debit, l.Credit, l.Description))
                .ToList()), ct);

        if (!posting.IsSuccess)
        {
            return Result<CreateJournalEntryResult>.Failure(posting.Error!);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var entry = await entries.Query()
            .AsNoTracking()
            .Include(e => e.Lines)
            .FirstAsync(e => e.Id == posting.Value, ct);

        return Result<CreateJournalEntryResult>.Success(new CreateJournalEntryResult(
            entry.Id,
            entry.Number,
            entry.PostingDate,
            entry.DebitTotal,
            entry.CreditTotal));
    }
}
