using System.Collections.ObjectModel;
using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>Вся афиша: настройки периода, справочник и дни со слотами.</summary>
public sealed class PosterDocument : ObservableObject
{
    private string _title = "Афиша";
    private DateTime _dateFrom = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private DateTime _dateTo = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddDays(-1);

    public string Title
    {
        get => _title;
        set
        {
            if (Set(ref _title, value))
                RaisePropertyChanged(nameof(PeriodText));
        }
    }

    public DateTime DateFrom
    {
        get => _dateFrom;
        set
        {
            if (Set(ref _dateFrom, value.Date))
                RaisePropertyChanged(nameof(PeriodText));
        }
    }

    public DateTime DateTo
    {
        get => _dateTo;
        set
        {
            if (Set(ref _dateTo, value.Date))
                RaisePropertyChanged(nameof(PeriodText));
        }
    }

    public ObservableCollection<Performance> Performances { get; set; } = new();

    public ObservableCollection<DayPoster> Days { get; set; } = new();

    [JsonIgnore]
    public string PeriodText
        => $"{DateFrom:dd.MM.yyyy} — {DateTo:dd.MM.yyyy}";

    [JsonIgnore]
    public int FilledSlots => Days.Sum(d => d.Slots.Count(s => s.HasPerformance));
}
