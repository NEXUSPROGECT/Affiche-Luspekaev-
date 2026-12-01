using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>Один день афиши со списком слотов.</summary>
public sealed class DayPoster : ObservableObject
{
    private DateTime _date;

    public DateTime Date
    {
        get => _date;
        set
        {
            if (Set(ref _date, value.Date))
            {
                RaisePropertyChanged(nameof(DisplayDate));
                RaisePropertyChanged(nameof(WeekdayName));
                RaisePropertyChanged(nameof(WeekdayShort));
                RaisePropertyChanged(nameof(IsSunday));
                RaisePropertyChanged(nameof(IsWeekend));
            }
        }
    }

    public ObservableCollection<Slot> Slots { get; set; } = new();

    [JsonIgnore]
    public string DisplayDate => RussianDate.DayWithWeekday(Date);

    [JsonIgnore]
    public string WeekdayName => RussianDate.WeekdayName(Date.DayOfWeek);

    [JsonIgnore]
    public string WeekdayShort => RussianDate.WeekdayShort(Date.DayOfWeek);

    [JsonIgnore]
    public bool IsSunday => Date.DayOfWeek == DayOfWeek.Sunday;

    [JsonIgnore]
    public bool IsWeekend => Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    [JsonIgnore]
    public int FilledCount => Slots.Count(s => s.HasPerformance);
}
