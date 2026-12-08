namespace Dayloom.Core;

public static class ProfileRules
{
    public static bool ValidBirthday(DateOnly birthday, DateOnly today) =>
        birthday <= today && birthday >= today.AddYears(-120);

    // Feb 29 birthdays advance on Feb 28 in a non-leap year (DateOnly.AddYears).
    public static int Age(DateOnly birthday, DateOnly today) =>
        today.Year - birthday.Year - (birthday.AddYears(today.Year - birthday.Year) > today ? 1 : 0);

    public static string Zodiac(DateOnly birthday)
    {
        int key = birthday.Month * 100 + birthday.Day;
        return key switch
        {
            >= 321 and <= 419 => "Овен",
            >= 420 and <= 520 => "Телец",
            >= 521 and <= 620 => "Близнецы",
            >= 621 and <= 722 => "Рак",
            >= 723 and <= 822 => "Лев",
            >= 823 and <= 922 => "Дева",
            >= 923 and <= 1022 => "Весы",
            >= 1023 and <= 1121 => "Скорпион",
            >= 1122 and <= 1221 => "Стрелец",
            >= 1222 or <= 119 => "Козерог",
            >= 120 and <= 218 => "Водолей",
            _ => "Рыбы"
        };
    }
}
