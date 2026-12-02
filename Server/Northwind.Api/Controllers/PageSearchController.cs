using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Northwind.Core.Services.Content;
using Northwind.Data.Persistence;

namespace Northwind.Api.Controllers;

/// <summary>Search public, persisted content associated with the current store page.</summary>
[ApiController]
[Route("api/v1/page-search")]
public sealed class PageSearchController(NorthwindDbContext db) : ControllerBase
{
    public sealed record Result(string Title, string Snippet, string Href);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Result>>> Search([FromQuery] string? path, [FromQuery] string? q, CancellationToken ct)
    {
        var term = Normalize(q);
        if (term.Length < 2 || term.Length > 120 || path is null || path.Length > 300)
            return Ok(Array.Empty<Result>());

        var items = new List<Result>();
        var route = path.TrimEnd('/').ToLowerInvariant();
        if (route == "/agencies")
        {
            var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
            foreach (var a in AgenciesContentCodec.Read(settings?.AgenciesJson).Where(a => a.IsActive))
                Add(a.Name, string.Join(" · ", new[] { a.City, a.Manager, a.Address, a.Phone, a.Email }.Concat(a.Services)), "/agencies#list");
        }
        else if (route == "/about")
        {
            var settings = await db.SiteSettings.AsNoTracking().FirstOrDefaultAsync(ct);
            var about = AboutContentCodec.Read(settings?.AboutJson);
            Add(about.HeroTitle, $"{about.HeroEyebrow} {about.HeroSubtitle}", "/about");
            Add(about.StoryTitle, $"{about.StoryEyebrow} {about.StoryBody}", "/about");
            Add(about.PrinciplesTitle, about.PrinciplesEyebrow, "/about");
            Add(about.TimelineTitle, about.TimelineEyebrow, "/about");
            Add(about.CtaTitle, about.CtaSubtitle, "/about");
            foreach (var stat in about.Stats) Add(stat.Label, $"{stat.Value} {stat.Hint}", "/about");
            foreach (var principle in about.Principles) Add(principle.Title, principle.Text, "/about");
            foreach (var milestone in about.Milestones) Add(milestone.Title, $"{milestone.Year} {milestone.Text}", "/about");
        }
        else if (route == "/catalog" || route == "/pricing" || route.StartsWith("/products/", StringComparison.Ordinal))
        {
            var products = db.Products.AsNoTracking().Where(p => p.IsActive);
            if (route.StartsWith("/products/", StringComparison.Ordinal))
            {
                var slug = route["/products/".Length..];
                products = products.Where(p => p.Slug == slug);
            }
            await foreach (var p in products.OrderByDescending(p => p.Popularity).AsAsyncEnumerable().WithCancellation(ct))
            {
                Add(p.Name, string.Join(" · ", new[] { p.Tagline, p.Description, p.Platform }.Concat(p.Features).Concat(p.Requirements)), "/products/" + Uri.EscapeDataString(p.Slug));
                if (items.Count >= 8) break;
            }
        }
        else if (route == "/blog" || route.StartsWith("/blog/", StringComparison.Ordinal))
        {
            var articles = db.Articles.AsNoTracking().Where(a => a.IsPublished);
            if (route.StartsWith("/blog/", StringComparison.Ordinal))
            {
                var slug = route["/blog/".Length..];
                articles = articles.Where(a => a.Slug == slug);
            }
            await foreach (var a in articles.OrderByDescending(a => a.PublishedAt).AsAsyncEnumerable().WithCancellation(ct))
            {
                Add(a.Title, $"{a.Excerpt} {a.Body}", "/blog/" + Uri.EscapeDataString(a.Slug));
                if (items.Count >= 8) break;
            }
        }
        else if (route is "" or "/support")
        {
            foreach (var f in await db.Faqs.AsNoTracking().OrderBy(f => f.SortOrder).Take(250).ToListAsync(ct))
                Add(f.Question, f.Answer, "/support?q=" + Uri.EscapeDataString(f.Question));
        }
        return Ok(items.Take(8).ToList());

        void Add(string? title, string? text, string href)
        {
            var normalized = Normalize($"{title} {text}");
            if (!normalized.Contains(term, StringComparison.Ordinal) &&
                !term.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(normalized.Contains)) return;
            var excerpt = (text ?? "").Trim();
            if (excerpt.Length > 200) excerpt = excerpt[..200] + "…";
            items.Add(new Result(title ?? "", excerpt, href));
        }
    }

    private static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder();
        foreach (var c in text)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\u0640') continue;
            var mapped = c switch
            {
                'ي' or 'ى' or 'ئ' => 'ی', 'ك' => 'ک', 'أ' or 'إ' or 'آ' => 'ا',
                'ؤ' => 'و', 'ة' => 'ه', '\u200c' or '\u200d' => ' ',
                >= '۰' and <= '۹' => (char)('0' + c - '۰'),
                >= '٠' and <= '٩' => (char)('0' + c - '٠'),
                _ => char.ToLowerInvariant(c)
            };
            if (char.IsWhiteSpace(mapped)) mapped = ' ';
            if (mapped != ' ' || (sb.Length > 0 && sb[^1] != ' ')) sb.Append(mapped);
        }
        return sb.ToString().Trim();
    }
}
