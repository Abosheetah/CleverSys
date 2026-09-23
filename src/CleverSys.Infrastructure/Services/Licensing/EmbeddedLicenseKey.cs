namespace CleverSys.Infrastructure.Services.Licensing;

/// <summary>
/// المفتاح العام المضمَّن في نسخة البرنامج للتحقق من توقيع الترخيص.
/// المفتاح الخاص يبقى حصراً لدى الموزع خارج المستودع (لا يُشحن أبداً).
/// يُستبدل بتوليد جديد عبر أداة tools/LicenseTool (keygen).
/// </summary>
public static class EmbeddedLicenseKey
{
    public static string PublicKey =>
        "-----BEGIN PUBLIC KEY-----\n" +
        "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAzlPNqHAzFI2XM+NpMlkH\n" +
        "7N0io6UYuBFln783RoAFUhRsb7KDUiQ4IBqeuFASd1xY3EEXapD6NSQa/5G+xNoP\n" +
        "noTXAsf8u45WhGJWekiaIsGZvMk2F1WoWFz5JHLkMnjMOAbWFTkcuD/TbsfB8ONO\n" +
        "L+jYPQPtzJ/QSf4QeWA7b1dEfYcxkROlKpUp95xlTe5iXO0WeMZMHuejEFavrYfz\n" +
        "oDpqYXFjJ3Yap5PyKnaLCqRerlAUXyy3jTRusCilwZppT3Kg6+RjdQQIRqlCgA6m\n" +
        "Ty1NZngFbk7Mn5+gQOFERqz6SdZLR4dVlgK7gE0Ma+y8er/IWeBOEFbGq7x9+dtc\n" +
        "FQIDAQAB\n" +
        "-----END PUBLIC KEY-----";
}