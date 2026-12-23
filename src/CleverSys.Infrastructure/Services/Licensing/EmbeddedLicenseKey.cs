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
        "MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA2SGMNkr/NAp+VB/MLR5k\n" +
        "nHVgtFnmnsR69p9rWb1bBMr9qyK0SHrQatwUIZVRSKhVBViuFHowt5Jlwb3UlJnG\n" +
        "BA//Z/xZ0JifhJzYcc4xItP9zU3K0I2bxfHLQzF9hRmYhDEfw6sT/xZCZNOiRDRb\n" +
        "cQmqNZglqoG9WBxLLh1Tk3CSUgTOdvDTi2+YwIYCBJCaKqt5JAZJ3oVFNV8KVufE\n" +
        "cToti5xzbuQMbUPi9jy6KvW4eAW1ccdSWMKOvQJI3pTBJJAWd5OHXE0DoNMfhOZ+\n" +
        "NN1TkynToOhWmfLAl+JJukQxeZdm1zyuDTVvfKd8HVWWTKqrX28xO6wONThE6eWF\n" +
        "7QIDAQAB\n" +
        "-----END PUBLIC KEY-----";
}
