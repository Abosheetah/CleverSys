using CleverSys.Application.Abstractions;
using CleverSys.Application.Accounting;
using CleverSys.Domain.Enums;
using CleverSys.Shared;
using FluentValidation;
using MediatR;

namespace CleverSys.Application.Features.Accounts;

public sealed record PostOpeningBalanceCommand(
    DateTime PostingDate,
    string? Description,
    Guid? CreatedByUserId,
    List<JournalEntryLineRequest> Lines)
    : IRequest<Result<Guid>>;

public sealed class PostOpeningBalanceCommandValidator : AbstractValidator<PostOpeningBalanceCommand>
{
    public PostOpeningBalanceCommandValidator()
    {
        RuleFor(x => x.PostingDate).NotEmpty();
        RuleFor(x => x.Lines).NotEmpty();
        RuleFor(x => x.Lines).Must(x => x.Sum(l => l.Debit) == x.Sum(l => l.Credit))
            .WithMessage("مجموع المدين يجب أن يساوي مجموع الدائن.");
        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(x => x.Debit).GreaterThanOrEqualTo(0);
            line.RuleFor(x => x.Credit).GreaterThanOrEqualTo(0);
        });
    }
}

public sealed class PostOpeningBalanceCommandHandler(
    ICurrentUser currentUser,
    IPostingService postingService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<PostOpeningBalanceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(PostOpeningBalanceCommand request, CancellationToken ct)
    {
        if (!currentUser.IsAuthenticated || !currentUser.UserId.HasValue)
        {
            return Result<Guid>.Failure("يجب تسجيل الدخول أولاً.");
        }

        var createdBy = request.CreatedByUserId ?? currentUser.UserId.Value;

        var postingLines = request.Lines
            .Select(l => new PostingLine(l.AccountId, l.Debit, l.Credit, l.Description))
            .ToList();

        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);

        try
        {
            var posting = await postingService.PostAsync(new PostJournalEntryRequest(
                JournalType.OpeningBalance,
                request.PostingDate,
                string.IsNullOrWhiteSpace(request.Description) ? "رصيد افتتاحي" : request.Description.Trim(),
                createdBy,
                postingLines,
                PostingSourceType.OpeningBalance,
                null,
                null), ct);

            if (!posting.IsSuccess)
            {
                return Result<Guid>.Failure(posting.Error!);
            }

            await unitOfWork.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            return Result<Guid>.Success(posting.Value);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync(ct);
            return Result<Guid>.Failure(ex.Message);
        }
    }
}