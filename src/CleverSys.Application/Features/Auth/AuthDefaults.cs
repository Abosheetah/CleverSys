namespace CleverSys.Application.Features.Auth;

public static class AuthDefaults
{
    public const string AdminUsername = "admin";

    /// <summary>
    /// كلمة السر الافتراضية القديمة التي كان البرنامج يشحنها سابقاً.
    /// لا تُستخدم لإنشاء حساب ولا للدخول — تُستخدم فقط للكشف عن قاعدة بيانات
    /// لسه على الباسورد القديم، عشان البرنامج يحذّر المستخدم ويطلب تغييره.
    /// </summary>
    public const string LegacyDefaultPassword = "123";
}
