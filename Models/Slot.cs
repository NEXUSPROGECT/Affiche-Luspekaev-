using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>Один слот (постановка) внутри дня афиши.</summary>
public sealed class Slot : ObservableObject
{
    private Guid? _performanceId;
    private Performance? _performance;
    private string? _timeOverride;
    private string _defaultTime = "";

    /// <summary>Ссылка на спектакль в справочнике (сохраняется в файл).</summary>
    public Guid? PerformanceId
    {
        get => _performanceId;
        set => Set(ref _performanceId, value);
    }

    /// <summary>Время для этой даты. Пусто — используется время из настроек дня недели.</summary>
    public string? TimeOverride
    {
        get => _timeOverride;
        set
        {
            if (Set(ref _timeOverride, value))
            {
                RaisePropertyChanged(nameof(TimeText));
                RaisePropertyChanged(nameof(TimeDisplay));
            }
        }
    }

    /// <summary>Время по умолчанию из настроек дня недели. В файл не пишется.</summary>
    [JsonIgnore]
    public string DefaultTime
    {
        get => _defaultTime;
        set
        {
            if (Set(ref _defaultTime, value ?? ""))
            {
                if (string.IsNullOrWhiteSpace(TimeOverride))
                {
                    RaisePropertyChanged(nameof(TimeText));
                    RaisePropertyChanged(nameof(TimeDisplay));
                }
            }
        }
    }

    /// <summary>Итоговое время: своё для даты или из настроек дня недели.</summary>
    [JsonIgnore]
    public string TimeText
    {
        get => string.IsNullOrWhiteSpace(TimeOverride)
            ? DefaultTime
            : TimeOverride!.Trim();
        set => TimeOverride = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    [JsonIgnore]
    public string TimeDisplay => string.IsNullOrWhiteSpace(TimeText) ? "—" : TimeText;

    /// <summary>Заполняется при загрузке и выборе в ComboBox. В файл не пишется.</summary>
    [JsonIgnore]
    public Performance? Performance
    {
        get => _performance;
        set
        {
            if (ReferenceEquals(_performance, value))
                return;

            if (_performance is not null)
                _performance.PropertyChanged -= OnPerformanceChanged;

            _performance = value;

            if (_performance is not null)
                _performance.PropertyChanged += OnPerformanceChanged;

            PerformanceId = value?.Id;
            RaisePropertyChanged();
            RaisePropertyChanged(nameof(PerformanceName));
            RaisePropertyChanged(nameof(HasPerformance));
        }
    }

    [JsonIgnore]
    public string PerformanceName => Performance?.Name ?? "";

    [JsonIgnore]
    public bool HasPerformance => !string.IsNullOrWhiteSpace(Performance?.Name);

    private void OnPerformanceChanged(object? sender, PropertyChangedEventArgs e)
    {
        RaisePropertyChanged(nameof(PerformanceName));
        RaisePropertyChanged(nameof(HasPerformance));
    }

    public void ClearPerformance() => Performance = null;
}
