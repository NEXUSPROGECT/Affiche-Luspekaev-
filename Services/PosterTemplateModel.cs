namespace Afisha.Services;

// Модель данных, которая передаётся в HTML-шаблон.
// Имена свойств намеренно в snake_case: их же пользователь пишет
// в шаблоне как {{month_title}}, {{#each weeks}} и т.д.

public sealed class PosterTemplateModel
{
    public string title { get; set; } = "";
    public string theatre { get; set; } = "";
    public string footer_note { get; set; } = "";
    public string month_title { get; set; } = "";
    public string month_name { get; set; } = "";
    public string month_name_cap { get; set; } = "";
    public string year { get; set; } = "";
    public string date_range { get; set; } = "";
    public string generated_at { get; set; } = "";
    public string generated_date { get; set; } = "";
    public string asset_version { get; set; } = "";
    public double page_width_mm { get; set; }
    public int days_count { get; set; }
    public int filled_slots { get; set; }
    public bool has_days { get; set; }
    public bool has_performances { get; set; }
    public bool has_repertoire { get; set; }
    public List<string> weekday_names { get; set; } = new();
    public List<DayTemplateModel> days { get; set; } = new();
    public List<WeekTemplateModel> weeks { get; set; } = new();
    public List<PerformanceTemplateModel> performances { get; set; } = new();
    public List<PerformanceTemplateModel> repertoire { get; set; } = new();
}

public sealed class DayTemplateModel
{
    public int number { get; set; }
    public string number_padded { get; set; } = "";
    public string weekday { get; set; } = "";
    public string weekday_short { get; set; } = "";
    public string month { get; set; } = "";
    public string month_short { get; set; } = "";
    public string year { get; set; } = "";
    public string date { get; set; } = "";
    public string iso { get; set; } = "";
    public string classes { get; set; } = "";
    public bool is_weekend { get; set; }
    public bool is_sunday { get; set; }
    public bool is_today { get; set; }
    public bool is_empty { get; set; }
    public bool has_slots { get; set; }
    public int slots_count { get; set; }
    public List<SlotTemplateModel> slots { get; set; } = new();
}

public sealed class WeekTemplateModel
{
    public int index { get; set; }
    public List<DayTemplateModel> days { get; set; } = new();
}

public sealed class SlotTemplateModel
{
    public int index { get; set; }
    public string performance_name { get; set; } = "";
    public string performance_author { get; set; } = "";
    public string performance_genre { get; set; } = "";
    public string performance_duration { get; set; } = "";
    public string performance_description { get; set; } = "";
    public string meta { get; set; } = "";
    public string time { get; set; } = "";
    public string classes { get; set; } = "";
    public bool has_performance { get; set; }
    public bool has_author { get; set; }
    public bool has_genre { get; set; }
    public bool has_duration { get; set; }
    public bool has_description { get; set; }
    public bool has_meta { get; set; }
    public bool has_time { get; set; }
    public bool is_empty { get; set; }
}

public sealed class PerformanceTemplateModel
{
    public string name { get; set; } = "";
    public string author { get; set; } = "";
    public string genre { get; set; } = "";
    public string duration { get; set; } = "";
    public string description { get; set; } = "";
    public string meta { get; set; } = "";
    public bool has_author { get; set; }
    public bool has_genre { get; set; }
    public bool has_duration { get; set; }
    public bool has_description { get; set; }
    public bool has_meta { get; set; }
}
