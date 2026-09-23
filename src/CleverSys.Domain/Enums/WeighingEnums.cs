namespace CleverSys.Domain.Enums;

/// <summary>معامل التماثل (Parity) لمنفذ قراءة الميزان الرقمي.</summary>
public enum ScaleParity
{
    None = 0,
    Odd = 1,
    Even = 2,
}

/// <summary>بتات التوقف (Stop Bits) لمنفذ قراءة الميزان الرقمي.</summary>
public enum ScaleStopBits
{
    One = 1,
    Two = 2,
}
