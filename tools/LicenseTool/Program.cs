using CleverSys.Shared.Licensing;

namespace CleverSys.LicenseTool;

/// <summary>
/// أداة الموزع فقط — لا تُشحن مع البرنامج أبداً.
///
/// الأوامر:
///   keygen  [--key-file <path>]      ينشئ زوج مفاتيح RSA ويحفظ المفتاح الخاص
///                                     في ملف (افتراضي: license_private.pem)
///                                     ويطبع المفتاح العام ليُضمَّن في شفرة التطبيق.
///
///   sign --key <path> --request <RequestCode> --company "اسم المؤسسة" [--serial CSL-0001]
///                                     يوقّع ترخيصاً دائماً ويطبع كود التفعيل الذي
///                                     يرسله العميل إلى التطبيق.
///
///   sign-trial --key <path> --request <RequestCode> --device <DeviceId> --company "اسم المؤسسة"
///              [--days 10] [--serial CSL-TRY-0001]
///                                     يوقّع ترخيصاً تجريبياً بعدد أيام محدد ومربوطاً بجهاز
///                                     العميل (كود الجهاز من شاشة الترخيص عنده).
///
///   verify --pub <path> --code <Code>  يتحقق من كود تفعيل (فحص ذاتي).
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0)
            {
                PrintUsage();
                return 2;
            }

            return args[0].ToLowerInvariant() switch
            {
                "keygen" => RunKeygen(args[1..]),
                "sign" => RunSign(args[1..]),
                "sign-trial" => RunSignTrial(args[1..]),
                "verify" => RunVerify(args[1..]),
                _ => UnknownCommand(args[0]),
            };
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"خطأ: {ex.Message}");
            if (Environment.GetEnvironmentVariable("CLEVER_LICENSE_DEBUG") == "1")
            {
                Console.Error.WriteLine(ex);
            }
            return 1;
        }
    }

    private static int RunKeygen(string[] args)
    {
        var keyFile = GetArg(args, "--key-file") ?? "license_private.pem";
        var (privatePem, publicPem) = LicenseRsa.GenerateKeyPairPem();

        File.WriteAllText(keyFile, privatePem);
        Console.WriteLine($"تم إنشاء المفتاح الخاص في: {Path.GetFullPath(keyFile)}");

        Console.WriteLine();
        Console.WriteLine("المفتاح العام — انسخه الآن إلى EmbeddedLicenseKey.PublicKey في Infrastructure:");
        Console.WriteLine(publicPem);
        return 0;
    }

    private static int RunSign(string[] args)
    {
        var keyFile = GetArg(args, "--key");
        if (string.IsNullOrWhiteSpace(keyFile))
        {
            Console.Error.WriteLine("استخدم: sign --key <path> --request <RequestCode> --company \"اسم المؤسسة\"");
            return 2;
        }

        var requestCode = GetArg(args, "--request") ?? throw new ArgumentException("المطلوب: --request <RequestCode>");
        var company = GetArg(args, "--company") ?? throw new ArgumentException("المطلوب: --company \"اسم المؤسسة\"");
        var serial = GetArg(args, "--serial") ?? "CSL-0001";

        if (!File.Exists(keyFile))
        {
            throw new FileNotFoundException("ملف المفتاح الخاص غير موجود.", keyFile);
        }

        var privatePem = File.ReadAllText(keyFile);
        var activationCode = LicenseRsa.SignActivationCode(serial, company, requestCode, privatePem);

        Console.WriteLine(activationCode);
        return 0;
    }

    private static int RunSignTrial(string[] args)
    {
        var keyFile = GetArg(args, "--key");
        if (string.IsNullOrWhiteSpace(keyFile))
        {
            Console.Error.WriteLine(
                "استخدم: sign-trial --key <path> --request <RequestCode> --device <DeviceId> --company \"اسم المؤسسة\" [--days 10]");
            return 2;
        }

        var requestCode = GetArg(args, "--request") ?? throw new ArgumentException("المطلوب: --request <RequestCode>");
        var deviceId = GetArg(args, "--device") ?? throw new ArgumentException("المطلوب: --device <DeviceId>");
        var company = GetArg(args, "--company") ?? throw new ArgumentException("المطلوب: --company \"اسم المؤسسة\"");
        var serial = GetArg(args, "--serial") ?? "CSL-TRY-0001";

        var daysText = GetArg(args, "--days");
        var days = string.IsNullOrWhiteSpace(daysText) ? 10 : int.Parse(daysText);

        if (!File.Exists(keyFile))
        {
            throw new FileNotFoundException("ملف المفتاح الخاص غير موجود.", keyFile);
        }

        var privatePem = File.ReadAllText(keyFile);
        var activationCode = LicenseRsa.SignTrialActivationCode(serial, company, requestCode, deviceId, days, privatePem);

        Console.Error.WriteLine($"تجربة {days} يوم للجهاز {deviceId.Trim()} — رقم الترخيص {serial}");
        Console.WriteLine(activationCode);
        return 0;
    }

    private static int RunVerify(string[] args)
    {
        var pubFile = GetArg(args, "--pub") ?? throw new ArgumentException("المطلوب: --pub <path>");
        var code = GetArg(args, "--code") ?? throw new ArgumentException("المطلوب: --code <Code>");

        var publicPem = File.ReadAllText(pubFile);
        if (LicenseRsa.TryVerifyActivationCode(code, publicPem, out var claim))
        {
            Console.WriteLine("صحيح ✓");
            Console.WriteLine($"  رقم الترخيص : {claim.Serial}");
            Console.WriteLine($"  المؤسسة     : {claim.Company}");
            Console.WriteLine($"  كود الطلب   : {claim.RequestCode}");
            Console.WriteLine($"  النوع       : {claim.Type}");
            if (claim.IsTrial)
            {
                Console.WriteLine($"  مدة التجربة : {claim.TrialDays} يوم");
                Console.WriteLine($"  كود الجهاز  : {claim.DeviceId}");
            }

            return 0;
        }

        Console.Error.WriteLine("كود التفعيل غير صالح أو كسر توقيعه.");
        return 3;
    }

    private static int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"أمر غير معروف: {command}");
        PrintUsage();
        return 2;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            أداة ترخيص كليفرسيس (للموزع فقط)
              keygen  [--key-file <path>]
              sign    --key <path> --request <RequestCode> --company "اسم المؤسسة" [--serial CSL-0001]
              sign-trial --key <path> --request <RequestCode> --device <DeviceId> --company "اسم المؤسسة" [--days 10] [--serial CSL-TRY-0001]
              verify  --pub <path> --code <Code>
            """);
    }

    private static string? GetArg(string[] args, string name)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }
}