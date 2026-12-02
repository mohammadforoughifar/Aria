using System.Text.Encodings.Web;
using System.Text.Json;
using Northwind.Client.Contracts;

namespace Northwind.Client.Helpers;

/// <summary>
/// ساخت JSON-LD برای صفحات عمومی. خروجی به‌صورت رشته به SeoHead داده می‌شود
/// تا در <head> قرار بگیرد؛ اعداد قیمت از تومان به ریال تبدیل می‌شوند چون
/// اسکیمای Product بر اساس ISO 4217 کار می‌کند.
/// </summary>
public static class SeoJson
{
    private static readonly JsonSerializerOptions Options = new()
    {
        Encoder = JavaScriptEncoder.Default,
        WriteIndented = false
    };

    private static string Serialize(object value) => JsonSerializer.Serialize(value, Options);

    private static string Url(string baseUri, string path)
        => Uri.TryCreate(path, UriKind.Absolute, out var absolute) && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps)
            ? absolute.ToString()
            : new Uri(new Uri(baseUri), path.TrimStart('/')).ToString();

    public static string Organization(string siteName, string baseUri, string? logoPath = null, IEnumerable<FaqDto>? faqs = null)
    {
        var org = new Dictionary<string, object>
        {
            ["@type"] = "Organization",
            ["name"] = siteName,
            ["url"] = Url(baseUri, "/"),
        };
        if (!string.IsNullOrWhiteSpace(logoPath))
            org["logo"] = Url(baseUri, logoPath);

        var webSite = new Dictionary<string, object>
        {
            ["@type"] = "WebSite",
            ["name"] = siteName,
            ["url"] = Url(baseUri, "/"),
            ["inLanguage"] = "fa-IR",
        };

        var graph = new List<object> { org, webSite };
        if (faqs is not null)
        {
            var faqEntities = faqs
                .Where(f => !string.IsNullOrWhiteSpace(f.Question) && !string.IsNullOrWhiteSpace(f.Answer))
                .Select(f => (object)new Dictionary<string, object>
                {
                    ["@type"] = "Question",
                    ["name"] = f.Question,
                    ["acceptedAnswer"] = new Dictionary<string, object>
                    {
                        ["@type"] = "Answer",
                        ["text"] = f.Answer,
                    },
                })
                .ToArray();
            if (faqEntities.Length > 0)
            {
                graph.Add(new Dictionary<string, object>
                {
                    ["@type"] = "FAQPage",
                    ["mainEntity"] = faqEntities,
                });
            }
        }

        return Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@graph"] = graph.ToArray()
        });
    }

    public static string Product(ProductDetailDto product, string baseUri, string siteName)
    {
        var url = Url(baseUri, $"/products/{product.Slug}");
        var priceToman = product.FinalPriceToman > 0 ? product.FinalPriceToman : product.BasePriceToman;
        var offer = new Dictionary<string, object>
        {
            ["@type"] = "Offer",
            ["url"] = url,
            ["priceCurrency"] = "IRR",
            ["price"] = (double)(priceToman * 10m),
            ["availability"] = "https://schema.org/InStock",
            ["itemCondition"] = "https://schema.org/NewCondition",
        };

        var item = new Dictionary<string, object>
        {
            ["@type"] = "SoftwareApplication",
            ["name"] = product.Name,
            ["url"] = url,
            ["applicationCategory"] = "BusinessApplication",
            ["operatingSystem"] = product.Platform,
            ["description"] = string.IsNullOrWhiteSpace(product.Description) ? product.Tagline : product.Description,
            ["brand"] = new Dictionary<string, object> { ["@type"] = "Brand", ["name"] = siteName },
            ["offers"] = offer,
        };
        if (!string.IsNullOrWhiteSpace(product.HeroImage))
            item["image"] = Url(baseUri, product.HeroImage);
        if (product.RatingCount > 0 && product.RatingAvg > 0)
        {
            item["aggregateRating"] = new Dictionary<string, object>
            {
                ["@type"] = "AggregateRating",
                ["ratingValue"] = (double)product.RatingAvg,
                ["reviewCount"] = product.RatingCount,
            };
        }

        item["@context"] = "https://schema.org";
        return Serialize(item);
    }

    public static string Article(ArticleDto article, string baseUri, string siteName)
    {
        var url = Url(baseUri, $"/blog/{article.Slug}");
        return Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "BlogPosting",
            ["headline"] = article.Title,
            ["description"] = article.Excerpt,
            ["articleBody"] = article.Body,
            ["datePublished"] = article.PublishedAt.ToString("yyyy-MM-dd"),
            ["inLanguage"] = "fa-IR",
            ["mainEntityOfPage"] = new Dictionary<string, object> { ["@type"] = "WebPage", ["@id"] = url },
            ["author"] = new Dictionary<string, object> { ["@type"] = "Organization", ["name"] = siteName, ["url"] = Url(baseUri, "/") },
            ["publisher"] = new Dictionary<string, object>
            {
                ["@type"] = "Organization",
                ["name"] = siteName,
                ["url"] = Url(baseUri, "/"),
            },
        });
    }

    public static string Breadcrumb(params (string Name, string Path)[] items)
    {
        var list = items.Select((item, i) => (object)new Dictionary<string, object>
        {
            ["@type"] = "ListItem",
            ["position"] = i + 1,
            ["name"] = item.Name,
            ["item"] = item.Path,
        }).ToArray();

        return Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "BreadcrumbList",
            ["itemListElement"] = list,
        });
    }

    public static string Faq(IEnumerable<FaqDto> faqs)
    {
        var entities = faqs
            .Where(f => !string.IsNullOrWhiteSpace(f.Question) && !string.IsNullOrWhiteSpace(f.Answer))
            .Select(f => (object)new Dictionary<string, object>
            {
                ["@type"] = "Question",
                ["name"] = f.Question,
                ["acceptedAnswer"] = new Dictionary<string, object>
                {
                    ["@type"] = "Answer",
                    ["text"] = f.Answer,
                },
            })
            .ToArray();

        return Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "FAQPage",
            ["mainEntity"] = entities,
        });
    }

    public static string Agencies(IEnumerable<AgencyDto> agencies, string baseUri, string siteName)
    {
        var items = agencies
            .Where(a => a.IsActive)
            .Select((a, i) => (object)new Dictionary<string, object>
            {
                ["@type"] = "ListItem",
                ["position"] = i + 1,
                ["item"] = AgencyItem(a, baseUri, siteName),
            })
            .ToArray();

        return Serialize(new Dictionary<string, object>
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "ItemList",
            ["name"] = $"نمایندگی‌های {siteName}",
            ["itemListElement"] = items,
        });
    }

    private static Dictionary<string, object> AgencyItem(AgencyDto agency, string baseUri, string siteName)
    {
        var item = new Dictionary<string, object>
        {
            ["@type"] = "LocalBusiness",
            ["name"] = agency.Name,
            ["url"] = Url(baseUri, "/agencies"),
            ["parentOrganization"] = new Dictionary<string, object> { ["@type"] = "Organization", ["name"] = siteName },
        };
        if (!string.IsNullOrWhiteSpace(agency.Phone)) item["telephone"] = agency.Phone;
        if (!string.IsNullOrWhiteSpace(agency.Email)) item["email"] = agency.Email;
        if (!string.IsNullOrWhiteSpace(agency.Address) || !string.IsNullOrWhiteSpace(agency.City))
        {
            item["address"] = new Dictionary<string, object>
            {
                ["@type"] = "PostalAddress",
                ["addressLocality"] = agency.City,
                ["streetAddress"] = agency.Address,
                ["addressCountry"] = "IR",
            };
        }
        return item;
    }
}
