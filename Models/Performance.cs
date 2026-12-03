using System.Text.Json.Serialization;

namespace Afisha.Models;

/// <summary>Запись справочника спектаклей.</summary>
public sealed class Performance : ObservableObject
{
    private string _name = "";
    private string _author = "";
    private string _genre = "";
    private string _age = "";
    private string _duration = "";
    private string _description = "";
    private string _stage = "";
    private bool _isPremiere;
    private bool _hasIntermission;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value))
                RaisePropertyChanged(nameof(Display));
        }
    }

    /// <summary>Автор (композитор, драматург).</summary>
    public string Author
    {
        get => _author;
        set => Set(ref _author, value);
    }

    /// <summary>Жанр: балет, драма, комедия и т.п.</summary>
    public string Genre
    {
        get => _genre;
        set => Set(ref _genre, value);
    }

    /// <summary>Возрастная маркировка: 0+, 6+, 12+, 16+, 18+.</summary>
    public string Age
    {
        get => _age;
        set => Set(ref _age, value);
    }

    /// <summary>Продолжительность в свободной форме, например "2 ч 30 мин".</summary>
    public string Duration
    {
        get => _duration;
        set => Set(ref _duration, value);
    }

    /// <summary>Короткое описание для афиши.</summary>
    public string Description
    {
        get => _description;
        set => Set(ref _description, value);
    }

    /// <summary>Сцена или пометка, которая печатается без кавычек (например, «Театр на сцене»).</summary>
    public string Stage
    {
        get => _stage;
        set => Set(ref _stage, value);
    }

    /// <summary>Пометка «ПРЕМЬЕРА» в репертуаре.</summary>
    public bool IsPremiere
    {
        get => _isPremiere;
        set => Set(ref _isPremiere, value);
    }

    /// <summary>У спектакля есть антракт — печатается рядом с продолжительностью.</summary>
    public bool HasIntermission
    {
        get => _hasIntermission;
        set => Set(ref _hasIntermission, value);
    }

    [JsonIgnore]
    public string Display => string.IsNullOrWhiteSpace(Name) ? "(без названия)" : Name.Trim();

    public override string ToString() => Display;
}
