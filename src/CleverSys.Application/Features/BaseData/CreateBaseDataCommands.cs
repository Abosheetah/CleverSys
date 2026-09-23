using CleverSys.Application.Abstractions;
using CleverSys.Domain.Entities;
using CleverSys.Shared;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CleverSys.Application.Features.BaseData;

// ===== تصنيف (رئيسي أو فرعي عبر ParentId) =====
public sealed record CreateCategoryCommand(string Code, string Name, Guid? ParentId)
    : IRequest<Result<Guid>>;

public sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود التصنيف مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم التصنيف مطلوب.");
    }
}

public sealed class CreateCategoryCommandHandler(
    IRepository<Category> categories,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateCategoryCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateCategoryCommand request, CancellationToken ct)
    {
        var codeExists = await categories.Query()
            .AnyAsync(c => c.Code == request.Code.Trim() && !c.IsDeleted, ct);
        if (codeExists)
        {
            return Result<Guid>.Failure($"كود التصنيف «{request.Code.Trim()}» مسجّل مسبقاً.");
        }

        if (request.ParentId.HasValue)
        {
            var parent = await categories.GetByIdAsync(request.ParentId.Value, ct);
            if (parent is null)
            {
                return Result<Guid>.Failure("التصنيف الأب غير موجود.");
            }
        }

        var category = Category.Create(request.Code.Trim(), request.Name.Trim(), request.ParentId);
        categories.Add(category);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(category.Id);
    }
}

// ===== علامة تجارية =====
public sealed record CreateBrandCommand(string Code, string Name)
    : IRequest<Result<Guid>>;

public sealed class CreateBrandCommandValidator : AbstractValidator<CreateBrandCommand>
{
    public CreateBrandCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود العلامة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم العلامة مطلوب.");
    }
}

public sealed class CreateBrandCommandHandler(
    IRepository<Brand> brands,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateBrandCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateBrandCommand request, CancellationToken ct)
    {
        var codeExists = await brands.Query()
            .AnyAsync(b => b.Code == request.Code.Trim() && !b.IsDeleted, ct);
        if (codeExists)
        {
            return Result<Guid>.Failure($"كود العلامة «{request.Code.Trim()}» مسجّل مسبقاً.");
        }

        var brand = Brand.Create(request.Code.Trim(), request.Name.Trim());
        brands.Add(brand);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(brand.Id);
    }
}

// ===== وحدة قياس =====
public sealed record CreateUnitOfMeasureCommand(string Name, string? Abbreviation, bool IsBaseUnit)
    : IRequest<Result<Guid>>;

public sealed class CreateUnitOfMeasureCommandValidator : AbstractValidator<CreateUnitOfMeasureCommand>
{
    public CreateUnitOfMeasureCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم وحدة القياس مطلوب.");
    }
}

public sealed class CreateUnitOfMeasureCommandHandler(
    IRepository<UnitOfMeasure> units,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateUnitOfMeasureCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateUnitOfMeasureCommand request, CancellationToken ct)
    {
        var nameExists = await units.Query()
            .AnyAsync(u => u.Name == request.Name.Trim() && !u.IsDeleted, ct);
        if (nameExists)
        {
            return Result<Guid>.Failure($"وحدة القياس «{request.Name.Trim()}» مسجّلة مسبقاً.");
        }

        var unit = UnitOfMeasure.Create(request.Name.Trim(), request.Abbreviation, request.IsBaseUnit);
        units.Add(unit);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(unit.Id);
    }
}

// ===== مخزن =====
public sealed record CreateWarehouseCommand(string Code, string Name, string? Address)
    : IRequest<Result<Guid>>;

public sealed class CreateWarehouseCommandValidator : AbstractValidator<CreateWarehouseCommand>
{
    public CreateWarehouseCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود المخزن مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم المخزن مطلوب.");
    }
}

public sealed class CreateWarehouseCommandHandler(
    IRepository<Warehouse> warehouses,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateWarehouseCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateWarehouseCommand request, CancellationToken ct)
    {
        var codeExists = await warehouses.Query()
            .AnyAsync(w => w.Code == request.Code.Trim() && !w.IsDeleted, ct);
        if (codeExists)
        {
            return Result<Guid>.Failure($"كود المخزن «{request.Code.Trim()}» مسجّل مسبقاً.");
        }

        var warehouse = Warehouse.Create(request.Code.Trim(), request.Name.Trim(), request.Address);
        warehouses.Add(warehouse);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(warehouse.Id);
    }
}

// ===== نوع المصروف =====
public sealed record CreateExpenseTypeCommand(string Name) : IRequest<Result<Guid>>;

public sealed class CreateExpenseTypeCommandValidator : AbstractValidator<CreateExpenseTypeCommand>
{
    public CreateExpenseTypeCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم نوع المصروف مطلوب.");
    }
}

public sealed class CreateExpenseTypeCommandHandler(
    IRepository<ExpenseType> expenseTypes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateExpenseTypeCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateExpenseTypeCommand request, CancellationToken ct)
    {
        var nameExists = await expenseTypes.Query()
            .AnyAsync(e => e.Name == request.Name.Trim() && !e.IsDeleted, ct);
        if (nameExists)
        {
            return Result<Guid>.Failure($"نوع المصروف «{request.Name.Trim()}» مسجّل مسبقاً.");
        }

        var expenseType = ExpenseType.Create(request.Name.Trim());
        expenseTypes.Add(expenseType);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(expenseType.Id);
    }
}

// ===== منطقة / إقليم =====
public sealed record CreateAreaCommand(string Code, string Name, string? Description)
    : IRequest<Result<Guid>>;

public sealed class CreateAreaCommandValidator : AbstractValidator<CreateAreaCommand>
{
    public CreateAreaCommandValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("كود المنطقة مطلوب.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("اسم المنطقة مطلوب.");
    }
}

public sealed class CreateAreaCommandHandler(
    IRepository<Area> areas,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateAreaCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreateAreaCommand request, CancellationToken ct)
    {
        var codeExists = await areas.Query()
            .AnyAsync(a => a.Code == request.Code.Trim() && !a.IsDeleted, ct);
        if (codeExists)
        {
            return Result<Guid>.Failure($"كود المنطقة «{request.Code.Trim()}» مسجّل مسبقاً.");
        }

        var area = Area.Create(request.Code.Trim(), request.Name.Trim(), request.Description);
        areas.Add(area);
        await unitOfWork.SaveChangesAsync(ct);
        return Result<Guid>.Success(area.Id);
    }
}