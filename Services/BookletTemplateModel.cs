using Afisha.Models;

namespace Afisha.Services;

/// <summary>Модель данных для A5-буклета, который печатается по две штуки на A4.</summary>
public sealed class BookletTemplateModel
{
    public List<BookletSideModel> sides { get; set; } = new();
    public string generated_at { get; set; } = "";
    public string logo_version { get; set; } = "";
    public string asset_version { get; set; } = "";
    public bool portrait { get; set; }
    public double page_width_mm { get; set; }
    public double page_height_mm { get; set; }
}

public sealed class BookletSideModel
{
    public string role { get; set; } = "front";
    public bool is_front { get; set; }
    public bool is_back { get; set; }
    public string month_title { get; set; } = "";
    public string month_name_cap { get; set; } = "";
    public string year { get; set; } = "";
    public string date_range { get; set; } = "";
    public string ministry { get; set; } = "";
    public string theatre_full { get; set; } = "";
    public string theatre { get; set; } = "";
    public List<BookletEntryModel> entries { get; set; } = new();
    public bool has_entries { get; set; }
    public BookletContactsModel contacts { get; set; } = new();
    public string page_label { get; set; } = "";
}

public sealed class BookletEntryModel
{
    public string number_padded { get; set; } = "";
    public string weekday { get; set; } = "";
    public List<BookletPerformanceModel> performances { get; set; } = new();
    public bool has_performances { get; set; }
}

public sealed class BookletPerformanceModel
{
    public string time { get; set; } = "";
    public string title { get; set; } = "";
    public string author { get; set; } = "";
    public string genre { get; set; } = "";
    public string age { get; set; } = "";
    public string duration { get; set; } = "";
    public string description { get; set; } = "";
    public string stage { get; set; } = "";
    public bool has_time { get; set; }
    public bool has_author { get; set; }
    public bool has_genre { get; set; }
    public bool has_age { get; set; }
    public bool has_duration { get; set; }
    public bool has_description { get; set; }
    public bool has_stage { get; set; }
    public bool is_premiere { get; set; }
    public bool has_intermission { get; set; }
    public bool author_in_meta { get; set; }
    public string time_align { get; set; } = "right";
    public string stage_align { get; set; } = "center";
    public string author_align { get; set; } = "center";
    public string title_align { get; set; } = "center";
    public string meta_align { get; set; } = "left";
    public string desc_align { get; set; } = "left";
}

public sealed class BookletContactsModel
{
    public List<string> admin_lines { get; set; } = new();
    public List<string> box_lines { get; set; } = new();
    public string website { get; set; } = "";
    public string tickets_url { get; set; } = "";
    public string max_url { get; set; } = "";
    public string vk_url { get; set; } = "";
    public List<BookletQrModel> qrs { get; set; } = new();
    public BookletQrModel? primary_qr { get; set; }
    public List<BookletQrModel> secondary_qrs { get; set; } = new();
    public string logo_version { get; set; } = "";
    public bool has_admin { get; set; }
    public bool has_box { get; set; }
    public bool has_website { get; set; }
    public bool has_tickets { get; set; }
    public bool has_max { get; set; }
    public bool has_vk { get; set; }
    public bool show_website { get; set; }
    public bool show_tickets { get; set; }
    public bool show_max { get; set; }
    public bool show_vk { get; set; }
    public bool has_primary_qr { get; set; }
    public bool has_secondary_qr { get; set; }
    public bool has_qr { get; set; }
    public bool has_contacts { get; set; }
}

public sealed class BookletQrModel
{
    public string image { get; set; } = "";
    public string caption { get; set; } = "";
}
