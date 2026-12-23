using CleverSys.Api.Hosting;

// نقطة تشغيل خدمة الموبايل من سطر الأوامر (run-api.bat أو dotnet run).
// نفس المُنشئ (ApiHost) اللي بيستخدمه برنامج سطح المكتب لما يشغّل الخدمة من شاشة الإعدادات،
// فأي إصلاح في الخدمة بيظهر في الحالتين.
ApiHost.Create(args).Run();
