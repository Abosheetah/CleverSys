using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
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
    IRepository<AccountingPeriodSetting> periods,
    IUnitOfWork unitOfWork,
    INumberGenerator numberGenerator,
    ICurrentUser currentUser)
    : IRequestHandler<CreateJournalEntryCommand, Result<CreateJournalEntryResult>>
{
    public async Task<Result<CreateJournalEntryResult>> Handle(CreateJournalEntryCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<CreateJournalEntryResult>.Failure("يجب تسجيل الدخول أولاً قبل تسجيل قيد محاسبي.");
        }

        var setting = await periods.Query().AsNoTracking().OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
        if (setting is not null)
        {
            try
            {
                setting.EnsurePostingAllowed(request.PostingDate);
            }
            catch (InvalidOperationException ex)
            {
                return Result<CreateJournalEntryResult>.Failure(ex.Message);
            }
        }

        var createdBy = request.CreatedByUserId ?? currentUser.UserId.Value;

        var number = await numberGenerator.NextAsync(NumberSeries.JournalEntry, ct);

        var entry = JournalEntry.Create(number, request.PostingDate, request.Description, createdBy);

        foreach (var line in request.Lines)
        {
            if (line.Debit == 0 && line.Credit == 0)
            {
                return Result<CreateJournalEntryResult>.Failure("الطرف بلا قيمة — حدد مديناً أو دائناً.");
            }

            try
            {
                entry.AddLine(line.AccountId, line.Debit, line.Credit, line.Description);
            }
            catch (InvalidOperationException ex)
            {
                return Result<CreateJournalEntryResult>.Failure(ex.Message);
            }
        }

        try
        {
            entry.Post();
        }
        catch (InvalidOperationException ex)
        {
            return Result<CreateJournalEntryResult>.Failure(ex.Message);
        }

        entries.Add(entry);
        await unitOfWork.SaveChangesAsync(ct);

        return Result<CreateJournalEntryResult>.Success(new CreateJournalEntryResult(
            entry.Id,
            entry.Number,
            entry.PostingDate,
            entry.DebitTotal,
            entry.CreditTotal));
    }
}