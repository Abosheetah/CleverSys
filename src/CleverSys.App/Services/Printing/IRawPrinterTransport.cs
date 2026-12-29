using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace CleverSys.App.Services.Printing;

/// <summary>
/// إرسال بايتات خام إلى طابعة مثبتة في ويندوز عبر الـ spooler، بدون أي معالجة من الدرايفر.
/// </summary>
public interface IRawPrinterTransport
{
    /// <summary>
    /// يرسل البايتات للطابعة المطلوبة، أو للطابعة الافتراضية في ويندوز لو الاسم فاضي/غير مثبت.
    /// بيرجّع اسم الطابعة اللي اتبعت عليها فعلًا. بيرمي استثناء لو الإرسال فشل.
    /// </summary>
    string Send(string? preferredPrinterName, byte[] payload, string documentName);
}

/// <summary>
/// تنفيذ ويندوز عبر winspool: OpenPrinter → StartDocPrinter(RAW) → StartPagePrinter → WritePrinter → End*.
/// الـ datatype "RAW" معناه إن الدرايفر مش بيلمس البايتات — الطابعة بتستقبل ESC/POS زي ما هي.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsRawPrinterTransport : IRawPrinterTransport
{
    private const string SpoolerDll = "winspool.drv";
    private const int ErrorInvalidPrinterName = 1801;

    public string Send(string? preferredPrinterName, byte[] payload, string documentName)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("الطباعة الخام متاحة على ويندوز فقط.");
        }

        var target = ResolveTarget(preferredPrinterName);
        SendRaw(target, payload, documentName);
        return target;
    }

    /// <summary>اسم الطابعة اللي هيتبعت عليها: المطلوب لو مثبت فعلًا، وإلا الافتراضية.</summary>
    public static string ResolveTarget(string? preferredPrinterName, Func<string, bool>? isInstalled = null, Func<string?>? getDefault = null)
    {
        isInstalled ??= IsInstalled;
        getDefault ??= GetDefaultPrinterName;

        var preferred = preferredPrinterName?.Trim();
        if (!string.IsNullOrEmpty(preferred))
        {
            if (isInstalled(preferred))
            {
                return preferred;
            }

            // السقوط الصامت على الافتراضية كان بيبعت المهمة لطابعة تانية ويعلّمها «تمت» من غير أي إشارة.
            // دلوقتي المهمة بتفشل برسالة بتقول الاسم المطلوب، والسبب بيتسجّل في PrintJobs.LastError.
            throw new InvalidOperationException(
                $"الطابعة «{preferred}» مش متسطّبة على الجهاز. راجع اسم الطابعة في إعدادات الطباعة، أو ثبّتها في ويندوز بنفس الاسم بالظبط.");
        }

        var fallback = getDefault();
        if (string.IsNullOrEmpty(fallback))
        {
            throw new InvalidOperationException(
                "مفيش طابعة افتراضية متعرّفة في ويندوز، ومفيش طابعة محددة في الإعدادات مثبتة بنفس الاسم.");
        }

        return fallback;
    }

    private static void SendRaw(string printerName, byte[] payload, string documentName)
    {
        if (!OpenPrinter(printerName, out var handle, IntPtr.Zero))
        {
            var code = Marshal.GetLastWin32Error();
            throw new Win32Exception(code, $"تعذر فتح الطابعة «{printerName}»" + (code == ErrorInvalidPrinterName ? " — الاسم مش مثبت في ويندوز." : "."));
        }

        try
        {
            var docInfo = new DocInfo1
            {
                DocumentName = string.IsNullOrWhiteSpace(documentName) ? "CleverSys receipt" : documentName,
                DataType = "RAW",
            };

            if (StartDocPrinter(handle, 1, docInfo) == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "تعذر بدء مستند الطباعة في الاسبولر.");
            }

            try
            {
                if (!StartPagePrinter(handle))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "تعذر بدء صفحة الطباعة.");
                }

                try
                {
                    if (!WritePrinter(handle, payload, payload.Length, out var written) || written != payload.Length)
                    {
                        throw new Win32Exception(Marshal.GetLastWin32Error(), $"لم تُكتب كل البايتات للطابعة ({written} من {payload.Length}).");
                    }
                }
                finally
                {
                    EndPagePrinter(handle);
                }
            }
            finally
            {
                EndDocPrinter(handle);
            }
        }
        finally
        {
            ClosePrinter(handle);
        }
    }

    private static bool IsInstalled(string printerName)
    {
        if (!OpenPrinter(printerName, out var handle, IntPtr.Zero))
        {
            return false;
        }

        ClosePrinter(handle);
        return true;
    }

    private static string? GetDefaultPrinterName()
    {
        var size = 0;
        GetDefaultPrinter(null, ref size);
        if (size <= 0)
        {
            return null;
        }

        var buffer = new StringBuilder(size);
        return GetDefaultPrinter(buffer, ref size) ? buffer.ToString() : null;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private sealed class DocInfo1
    {
        [MarshalAs(UnmanagedType.LPWStr)]
        public string DocumentName = string.Empty;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string? OutputFile;

        [MarshalAs(UnmanagedType.LPWStr)]
        public string DataType = "RAW";
    }

    [DllImport(SpoolerDll, EntryPoint = "OpenPrinterW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenPrinter(string printerName, out IntPtr handle, IntPtr defaults);

    [DllImport(SpoolerDll, EntryPoint = "ClosePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClosePrinter(IntPtr handle);

    [DllImport(SpoolerDll, EntryPoint = "StartDocPrinterW", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern int StartDocPrinter(IntPtr handle, int level, [In] DocInfo1 docInfo);

    [DllImport(SpoolerDll, EntryPoint = "StartPagePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool StartPagePrinter(IntPtr handle);

    [DllImport(SpoolerDll, EntryPoint = "WritePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrinter(IntPtr handle, byte[] bytes, int count, out int written);

    [DllImport(SpoolerDll, EntryPoint = "EndPagePrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EndPagePrinter(IntPtr handle);

    [DllImport(SpoolerDll, EntryPoint = "EndDocPrinter", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EndDocPrinter(IntPtr handle);

    [DllImport(SpoolerDll, EntryPoint = "GetDefaultPrinterW", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetDefaultPrinter(StringBuilder? buffer, ref int size);
}
