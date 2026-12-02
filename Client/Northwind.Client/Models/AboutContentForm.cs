using Northwind.Client.Contracts;

namespace Northwind.Client.Models;

/// <summary>
/// شکلِ قابلِ ویرایشِ محتوایِ صفحهٔ «دربارهٔ ما» (دورِ ۶۶).
/// پیش‌تر کلاسِ خصوصیِ <c>AdminSettings</c> بود؛ حالا که این محتوا صفحهٔ خودش را
/// دارد، مدل هم بیرون آمد تا هم ویرایشگر و هم ذخیره‌کننده یک شکلِ واحد ببینند.
/// </summary>
public sealed class AboutContentForm
{
    public string HeroEyebrow { get; set; } = "";
    public string HeroEyebrowAccent { get; set; } = "";
    public string HeroTitle { get; set; } = "";
    public string HeroTitleAccent { get; set; } = "";
    public string HeroSubtitle { get; set; } = "";
    public string StoryEyebrow { get; set; } = "";
    public string StoryTitle { get; set; } = "";
    public string StoryBody { get; set; } = "";
    public List<AboutStatForm> Stats { get; set; } = new();
    public string PrinciplesEyebrow { get; set; } = "";
    public string PrinciplesTitle { get; set; } = "";
    public List<AboutPrincipleForm> Principles { get; set; } = new();
    public string TimelineEyebrow { get; set; } = "";
    public string TimelineTitle { get; set; } = "";
    public List<AboutMilestoneForm> Milestones { get; set; } = new();
    public string CtaTitle { get; set; } = "";
    public string CtaSubtitle { get; set; } = "";

    public AboutContentForm() { }

    public AboutContentForm(AboutPageDto source)
    {
        HeroEyebrow = source.HeroEyebrow;
        HeroEyebrowAccent = source.HeroEyebrowAccent;
        HeroTitle = source.HeroTitle;
        HeroTitleAccent = source.HeroTitleAccent;
        HeroSubtitle = source.HeroSubtitle;
        StoryEyebrow = source.StoryEyebrow;
        StoryTitle = source.StoryTitle;
        StoryBody = source.StoryBody;
        Stats = (source.Stats ?? Array.Empty<AboutStatDto>())
            .Select(x => new AboutStatForm(x)).ToList();
        PrinciplesEyebrow = source.PrinciplesEyebrow;
        PrinciplesTitle = source.PrinciplesTitle;
        Principles = (source.Principles ?? Array.Empty<AboutPrincipleDto>())
            .Select(x => new AboutPrincipleForm(x)).ToList();
        TimelineEyebrow = source.TimelineEyebrow;
        TimelineTitle = source.TimelineTitle;
        Milestones = (source.Milestones ?? Array.Empty<AboutMilestoneDto>())
            .Select(x => new AboutMilestoneForm(x)).ToList();
        CtaTitle = source.CtaTitle;
        CtaSubtitle = source.CtaSubtitle;
    }

    public AboutPageDto ToDto() => new(
        HeroEyebrow, HeroEyebrowAccent,
        HeroTitle, HeroTitleAccent, HeroSubtitle,
        StoryEyebrow, StoryTitle, StoryBody,
        Stats.Select(x => x.ToDto()).ToList(),
        PrinciplesEyebrow, PrinciplesTitle,
        Principles.Select(x => x.ToDto()).ToList(),
        TimelineEyebrow, TimelineTitle,
        Milestones.Select(x => x.ToDto()).ToList(),
        CtaTitle, CtaSubtitle);
}

/// <summary>یک آمارِ صفحهٔ دربارهٔ ما (عدد، عنوان، آیکون، رنگ، توضیحِ کوتاه).</summary>
public sealed class AboutStatForm
{
    public string Value { get; set; } = "";
    public string Label { get; set; } = "";
    public string Icon { get; set; } = "chart";
    public string Hint { get; set; } = "";
    public string Tone { get; set; } = "brand";

    public AboutStatForm() { }

    public AboutStatForm(AboutStatDto source)
    {
        Value = source.Value;
        Label = source.Label;
        Icon = source.Icon;
        Hint = source.Hint;
        Tone = source.Tone;
    }

    public AboutStatDto ToDto() => new(Value, Label, Icon, Hint, Tone);
}

/// <summary>یک اصلِ کاری (آیکون، عنوان، توضیح).</summary>
public sealed class AboutPrincipleForm
{
    public string Icon { get; set; } = "check";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";

    public AboutPrincipleForm() { }

    public AboutPrincipleForm(AboutPrincipleDto source)
    {
        Icon = source.Icon;
        Title = source.Title;
        Text = source.Text;
    }

    public AboutPrincipleDto ToDto() => new(Icon, Title, Text);
}

/// <summary>یک نقطهٔ عطف در مسیرِ شرکت (سال/بازه، عنوان، توضیح).</summary>
public sealed class AboutMilestoneForm
{
    public string Year { get; set; } = "";
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";

    public AboutMilestoneForm() { }

    public AboutMilestoneForm(AboutMilestoneDto source)
    {
        Year = source.Year;
        Title = source.Title;
        Text = source.Text;
    }

    public AboutMilestoneDto ToDto() => new(Year, Title, Text);
}
