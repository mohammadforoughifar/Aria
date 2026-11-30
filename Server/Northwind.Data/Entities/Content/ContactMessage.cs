using Northwind.Data.Common;

namespace Northwind.Data.Entities.Content;

/// <summary>پیامِ فرمِ «تماس با ما».</summary>
public class ContactMessage : EntityBase
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Company { get; set; }

    /// <summary>موبایلِ اختیاری — برایِ پیامکِ تأییدِ «درخواستِ مشاوره» (دورِ ۴۱).</summary>
    public string? Phone { get; set; }
    public string Topic { get; set; } = "عمومی";
    public string Message { get; set; } = "";
    public bool IsRead { get; set; }
}
