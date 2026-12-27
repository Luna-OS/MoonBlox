using Voidstrap.Models.Attributes;

namespace Voidstrap.Enums;

public enum Theme
{
    [EnumName(FromTranslation = "Common.SystemDefault")]
    Default,
    Dark,
    Light,
    [EnumName(StaticName = "Voidstrap")]
    Voidstrap,
    UltraGray,
    Berry,
    Blue,
    Cyan,
    Green,
    Orange,
    Pink,
    Purple,
    Red,
    Yellow,
    Custom,
    [EnumName(StaticName = "Moon")]
    Moon
}
