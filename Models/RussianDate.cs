namespace Afisha.Models;

/// <summary>Названия месяцев и дней недели на русском языке.</summary>
public static class RussianDate
{
    public static readonly string[] MonthsNominative =
    {
        "Январь", "Февраль", "Март", "Апрель", "Май", "Июнь",
        "Июль", "Август", "Сентябрь", "Октябрь", "Ноябрь", "Декабрь"
    };

    public static readonly string[] MonthsGenitive =
    {
        "января", "февраля", "марта", "апреля", "мая", "июня",
        "июля", "августа", "сентября", "октября", "ноября", "декабря"
    };

    public static readonly string[] MonthsShort =
    {
        "янв", "фев", "мар", "апр", "май", "июн",
        "июл", "авг", "сен", "окт", "ноя", "дек"
    };

    public static readonly string[] WeekdaysNominative =
    {
        "Понедельник", "Вторник", "Среда", "Четверг", "Пятница", "Суббота", "Воскресенье"
    };

    public static readonly string[] WeekdaysLower =
    {
        "понедельник", "вторник", "среда", "четверг", "пятница", "суббота", "воскресенье"
    };

    public static readonly string[] WeekdaysShort =
    {
        "Пн", "Вт", "Ср", "Чт", "Пт", "Сб", "Вс"
    };

    // Индекс: 0 — понедельник ... 6 — воскресенье.
    public static int MondayFirstIndex(DayOfWeek day) => ((int)day + 6) % 7;

    public static string MonthName(int month) => MonthsNominative[Math.Clamp(month, 1, 12) - 1];
    public static string MonthNameGenitive(int month) => MonthsGenitive[Math.Clamp(month, 1, 12) - 1];
    public static string MonthNameShort(int month) => MonthsShort[Math.Clamp(month, 1, 12) - 1];

    public static string WeekdayName(DayOfWeek day) => WeekdaysLower[MondayFirstIndex(day)];
    public static string WeekdayShort(DayOfWeek day) => WeekdaysShort[MondayFirstIndex(day)];

    /// <summary>Например: "1 декабря, вторник".</summary>
    public static string DayWithWeekday(DateTime date)
        => $"{date.Day} {MonthNameGenitive(date.Month)}, {WeekdayName(date.DayOfWeek)}";

    /// <summary>Например: "декабрь 2026".</summary>
    public static string MonthAndYear(DateTime date) => $"{MonthNameGenitive(date.Month)} {date.Year}";

    /// <summary>Например: "Декабрь 2026".</summary>
    public static string MonthAndYearTitle(DateTime date) => $"{MonthName(date.Month)} {date.Year}";
}
