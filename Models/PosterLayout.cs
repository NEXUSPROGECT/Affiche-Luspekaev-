namespace Afisha.Models;

/// <summary>Вариант вёрстки готового PDF.</summary>
public enum PosterLayout
{
    /// <summary>Буклет: две колонки на листе A4, две стороны.</summary>
    BookletA5 = 0,

    /// <summary>Прежний вариант: одна длинная страница A4 с календарной сеткой.</summary>
    CalendarA4 = 1
}
