namespace CleverSys.Api.Hosting;

/// <summary>حالة خدمة الموبايل زي ما شاشة «خدمة الموبايل» بتعرضها.</summary>
public enum MobileServiceState
{
    /// <summary>مفيش حاجة بتسمع على المنفذ.</summary>
    Stopped,

    /// <summary>خدمة ويندوز بدأت بس لسه ما ردّتش على المنفذ.</summary>
    Starting,

    /// <summary>شغالة جوه برنامج الكمبيوتر (بتقف مع قفل البرنامج).</summary>
    RunningInApp,

    /// <summary>شغالة كخدمة ويندوز مستقلة (بتفضل بعد قفل البرنامج).</summary>
    RunningAsService,
}

/// <summary>حالة مهمة ويندوز اللي بتشغّل الخدمة مع دخول المستخدم.</summary>
public enum WindowsTaskState
{
    /// <summary>المهمة مش مسجلة على الجهاز.</summary>
    NotRegistered,

    /// <summary>مسجلة ومستعدة تشتغل بس واقفة دلوقتي.</summary>
    Ready,

    /// <summary>مسجلة وشغالة دلوقتي.</summary>
    Running,

    /// <summary>مسجلة بس متعطلة.</summary>
    Disabled,

    /// <summary>مش قادرين نقرا حالتها (صلاحيات أو خطأ في ويندوز).</summary>
    Unknown,
}

/// <summary>لقطة كاملة لحالة الخدمة — كل اللي الشاشة بتحتاجه عشان ترسم نفسها.</summary>
public sealed record MobileServiceSnapshot(
    MobileServiceState State,
    string StatusText,
    string Detail,
    string? Reason,
    int Port,
    bool StartWithWindows,
    WindowsTaskState TaskState,
    bool PortBusy,
    IReadOnlyList<MobileAddressInfo> Addresses)
{
    public bool IsRunning => State is MobileServiceState.RunningInApp or MobileServiceState.RunningAsService;
}

/// <summary>
/// قرار الحالة من الحقائق المقروءة (شغالة جوّه البرنامج؟ بترد؟ مهمة ويندوز إيه؟ المنفذ مشغول؟).
/// مفصول عن أي قراءة حقيقية عشان يتختبر بلا ويندوز ولا شبكة.
/// </summary>
public static class MobileServiceClassifier
{
    public static MobileServiceSnapshot Classify(
        bool runningInApp,
        int port,
        bool healthResponds,
        WindowsTaskState taskState,
        bool portBusy,
        bool startWithWindows,
        IReadOnlyList<MobileAddressInfo>? addresses = null)
    {
        var list = addresses ?? Array.Empty<MobileAddressInfo>();

        if (runningInApp)
        {
            return new MobileServiceSnapshot(
                MobileServiceState.RunningInApp,
                "شغالة",
                "شغالة جوه البرنامج — بتقف لما تقفل البرنامج.",
                null,
                port,
                startWithWindows,
                taskState,
                portBusy: false,
                list);
        }

        if (healthResponds)
        {
            return new MobileServiceSnapshot(
                MobileServiceState.RunningAsService,
                "شغالة",
                "شغالة كخدمة ويندوز — بتفضل شغالة بعد ما تقفل البرنامج.",
                null,
                port,
                startWithWindows,
                taskState,
                portBusy: false,
                list);
        }

        if (taskState == WindowsTaskState.Running)
        {
            return new MobileServiceSnapshot(
                MobileServiceState.Starting,
                "بتقوم",
                "خدمة ويندوز بتقوم دلوقتي — استنى ثانية واضغط «تحديث الحالة».",
                $"المهمة شغالة بس الخدمة لسه ما ردّتش على المنفذ {port}.",
                port,
                startWithWindows,
                taskState,
                portBusy,
                list);
        }

        var reason = portBusy
            ? $"المنفذ {port} مشغول ببرنامج تاني — الخدمة مش هتقدر تفتحه. غيّر المنفذ أو اقفل البرنامج اللي واخده."
            : taskState switch
            {
                WindowsTaskState.Disabled =>
                    "مهمة «CleverSys API» موجودة بس متعطّلة. اضغط «تشغيل» عشان الخدمة تفتح المنفذ.",
                WindowsTaskState.Ready =>
                    "مهمة «CleverSys API» موجودة بس واقفة. اضغط «تشغيل».",
                WindowsTaskState.Unknown =>
                    "مش قادر أقرأ حالة مهمة ويندوز. جرّب «تشغيل»، ولو فضلت واقفة شغّل البرنامج كمسؤول (Run as administrator).",
                _ when startWithWindows =>
                    "مفروض الخدمة تقوم مع ويندوز، بس مهمة «CleverSys API» مش موجودة. اقفل الخيار وافتحه تاني، أو أعد تنصيب البرنامج.",
                _ =>
                    "الخدمة واقفة. اضغط «تشغيل» عشان الموبايل يوصل.",
            };

        return new MobileServiceSnapshot(
            MobileServiceState.Stopped,
            "واقفة",
            "مش شغالة دلوقتي.",
            reason,
            port,
            startWithWindows,
            taskState,
            portBusy,
            list);
    }
}
