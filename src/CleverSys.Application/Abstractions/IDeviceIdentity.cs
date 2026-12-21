namespace CleverSys.Application.Abstractions;

/// <summary>
/// بصمة الجهاز التي يُربَط بها الترخيص التجريبي.
/// يجب أن تكون ثابتة على نفس الجهاز ومختلفة بين الأجهزة، وألا تتغيّر بتحديث البرنامج.
/// </summary>
public interface IDeviceIdentity
{
    /// <summary>كود الجهاز (مثال: DEV-8A3F19C4D0B27E55).</summary>
    string DeviceId { get; }
}
