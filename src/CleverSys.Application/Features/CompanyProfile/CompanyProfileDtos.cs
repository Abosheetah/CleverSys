using CleverSys.Domain.Common;
using CleverSys.Domain.Entities;
using CleverSys.Domain.Enums;
using CompanyProfileEntity = CleverSys.Domain.Entities.CompanyProfile;

namespace CleverSys.Application.Features.CompanyProfile;

public sealed record LocalizedTextDto(string Language, string Text);

public sealed record ContactInfoDto(string? Address, string? City, string? Phone, string? Mobile);

public sealed record AddressDto(string? Line1, string? Line2, string City, string? Governorate, string? PostalCode, string Country);

public sealed record ImageAssetDto(
    byte[]? Content,
    string FileName,
    string ContentType,
    int Width,
    int Height,
    bool HasAlpha);

public sealed record PrintConfigurationDto(
    PrintTrigger DefaultPrintTrigger,
    ReceiptTemplateType DefaultTemplateType,
    int DefaultCopies);

public sealed record CompanyProfileDto(
    Guid Id,
    string PrimaryLanguage,
    IReadOnlyList<string> EnabledLanguages,
    IReadOnlyList<LocalizedTextDto> Names,
    IReadOnlyList<LocalizedTextDto> LegalFooters,
    IReadOnlyList<LocalizedTextDto> ReturnPolicies,
    string TaxRegistrationNumber,
    string? CommercialRegistrationNo,
    DateOnly? TaxAuthorityIssueDate,
    bool EInvoiceEnabled,
    string? EInvoiceInternalCode,
    ContactInfoDto? Contact,
    AddressDto? Address,
    ImageAssetDto? StandardLogo,
    ImageAssetDto? ThermalLogo,
    PrintConfigurationDto PrintDefaults,
    int LayoutVersion);

public sealed record BranchDto(
    Guid Id,
    string Code,
    string Name,
    bool IsActive,
    string? TaxRegistrationNumber,
    string? CommercialRegistrationNo,
    ContactInfoDto? Contact,
    AddressDto? Address,
    IReadOnlyList<LocalizedTextDto> HeaderOverrides,
    IReadOnlyList<LocalizedTextDto> FooterOverrides,
    int LayoutVersion);

public sealed record CompanyProfileBundleDto(CompanyProfileDto Profile, IReadOnlyList<BranchDto> Branches);

internal static class CompanyProfileMapper
{
    public static CompanyProfileDto ToDto(CompanyProfileEntity profile) => new(
        profile.Id,
        profile.PrimaryLanguage,
        profile.EnabledLanguages.ToList(),
        profile.Names.Select(ToDto).ToList(),
        profile.LegalFooters.Select(ToDto).ToList(),
        profile.ReturnPolicies.Select(ToDto).ToList(),
        profile.TaxRegistrationNumber,
        profile.CommercialRegistrationNo,
        profile.TaxAuthorityIssueDate,
        profile.EInvoiceEnabled,
        profile.EInvoiceInternalCode,
        profile.Contact is null ? null : ToDto(profile.Contact),
        profile.Address is null ? null : ToDto(profile.Address),
        profile.StandardLogo.IsEmpty ? null : ToDto(profile.StandardLogo),
        profile.ThermalLogo.IsEmpty ? null : ToDto(profile.ThermalLogo),
        new PrintConfigurationDto(
            profile.PrintDefaults.DefaultPrintTrigger,
            profile.PrintDefaults.DefaultTemplateType,
            profile.PrintDefaults.DefaultCopies),
        profile.LayoutVersion);

    public static BranchDto ToDto(Branch branch) => new(
        branch.Id,
        branch.Code,
        branch.Name,
        branch.IsActive,
        branch.TaxRegistrationNumber,
        branch.CommercialRegistrationNo,
        branch.Contact is null ? null : ToDto(branch.Contact),
        branch.Address is null ? null : ToDto(branch.Address),
        branch.HeaderOverrides.Select(ToDto).ToList(),
        branch.FooterOverrides.Select(ToDto).ToList(),
        branch.LayoutVersion);

    public static LocalizedTextDto ToDto(LocalizedText text) => new(text.Language, text.Text);

    public static ContactInfoDto ToDto(ContactInfo contact) =>
        new(contact.Address, contact.City, contact.Phone, contact.Mobile);

    public static AddressDto ToDto(Address address) =>
        new(address.Line1, address.Line2, address.City, address.Governorate, address.PostalCode, address.Country);

    public static ImageAssetDto ToDto(ImageAsset image) =>
        new(image.Content, image.FileName, image.ContentType, image.Width, image.Height, image.HasAlpha);

    public static ContactInfo? ToContact(ContactInfoDto? dto) =>
        dto is null ? null : new ContactInfo(dto.Address, dto.City, dto.Phone, dto.Mobile);

    public static Address? ToAddress(AddressDto? dto) =>
        dto is null ? null : Address.Create(dto.City, dto.Country, dto.Line1, dto.Line2, dto.Governorate, dto.PostalCode);

    public static ImageAsset? ToImageAsset(ImageAssetDto? dto)
    {
        if (dto is null || dto.Content is not { Length: > 0 })
        {
            return null;
        }

        return ImageAsset.Create(dto.Content, dto.FileName, dto.ContentType, dto.Width, dto.Height, dto.HasAlpha);
    }
}