using CleverSys.Application.Features.Auth;
using Microsoft.Maui.Storage;

namespace CleverSys.App.Services;

public interface IAdminCredentialStore
{
    Task<string> GetPasswordAsync();
    Task SetPasswordAsync(string password);
}

public sealed class SecureAdminCredentialStore : IAdminCredentialStore
{
    private const string PasswordKey = "cleversys.admin.password";

    public async Task<string> GetPasswordAsync()
    {
        try
        {
            var password = await SecureStorage.Default.GetAsync(PasswordKey);
            return string.IsNullOrWhiteSpace(password)
                ? AuthDefaults.DefaultAdminPassword
                : password;
        }
        catch
        {
            return AuthDefaults.DefaultAdminPassword;
        }
    }

    public Task SetPasswordAsync(string password)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        return SecureStorage.Default.SetAsync(PasswordKey, password);
    }
}
