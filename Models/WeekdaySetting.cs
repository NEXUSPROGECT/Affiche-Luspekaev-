using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>
/// Настройки одного дня недели: сколько слотов создавать по умолчанию
/// и во сколько начинаются постановки. Время фиксировано для всех дней
/// этого дня недели на весь месяц.
/// </summary>
public sealed class WeekdaySetting : ObservableObject
{
    private int _slotCount;
    private ObservableCollection<WeekdayTime> _times = new();

    public DayOfWeek Day { get; set; }

    /// <summary>Сколько слотов по умолчанию создавать в этот день недели.</summary>
    public int SlotCount
    {
        get => _slotCount;
        set
        {
            if (Set(ref _slotCount, Math.Clamp(value, 0, 6)))
                SyncTimes();
        }
    }

    /// <summary>Время каждого слота по порядку. Обычно 1–2 значения.</summary>
    public ObservableCollection<WeekdayTime> Times
    {
        get => _times;
        set => _times = value ?? new ObservableCollection<WeekdayTime>();
    }

    [JsonIgnore]
    public string DayShort => RussianDate.WeekdayShort(Day);

    [JsonIgnore]
    public string DayName => RussianDate.WeekdaysNominative[RussianDate.MondayFirstIndex(Day)];

    /// <summary>Время для слота с указанным номером (с запасным вариантом).</summary>
    public string TimeForIndex(int index)
    {
        if (index >= 0 && index < Times.Count)
        {
            var value = Times[index].Value;
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }

        for (var i = Math.Min(index, Times.Count - 1); i >= 0; i--)
        {
            if (!string.IsNullOrWhiteSpace(Times[i].Value))
                return Times[i].Value.Trim();
        }

        return "";
    }

    /// <summary>Приводит количество времён в соответствие с числом слотов.</summary>
    public void SyncTimes()
    {
        Times ??= new ObservableCollection<WeekdayTime>();

        while (Times.Count < SlotCount)
            Times.Add(new WeekdayTime { Value = "18:00" });

        while (Times.Count > SlotCount)
            Times.RemoveAt(Times.Count - 1);
    }

    public static WeekdaySetting CreateDefault(DayOfWeek day)
    {
        var setting = new WeekdaySetting
        {
            Day = day,
            SlotCount = day == DayOfWeek.Sunday ? 2 : 1
        };

        if (day == DayOfWeek.Sunday && setting.Times.Count > 1)
            setting.Times[0].Value = "12:00";

        return setting;
    }

    public static ObservableCollection<WeekdaySetting> CreateDefaults()
    {
        var settings = new ObservableCollection<WeekdaySetting>();
        foreach (var day in new[]
                 {
                     DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
                     DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
                 })
        {
            settings.Add(CreateDefault(day));
        }

        return settings;
    }
}

/// <summary>Одно значение времени в настройках дня недели.</summary>
public sealed class WeekdayTime : ObservableObject
{
    private string _value = "";

    public string Value
    {
        get => _value;
        set => Set(ref _value, value ?? "");
    }

    public override string ToString() => Value;
}
