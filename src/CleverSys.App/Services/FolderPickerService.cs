using System.Diagnostics;
#if WINDOWS
using Windows.Storage.Pickers;
using WinRT.Interop;
#endif

namespace CleverSys.App.Services;

public sealed class FolderPickerService : IFolderPickerService
{
    public async Task<string?> PickFolderAsync(string? startPath = null)
    {
#if WINDOWS
        try
        {
            var picker = new FolderPicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            };

            picker.FileTypeFilter.Add("*");

            var window = Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault();
            if (window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
            {
                return null;
            }

            var handle = WindowNative.GetWindowHandle(nativeWindow);
            InitializeWithWindow.Initialize(picker, handle);

            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[CleverSys] تعذر فتح منتقي المجلدات: {ex.Message}");
            return null;
        }
#else
        await Task.CompletedTask;
        return null;
#endif
    }
}
