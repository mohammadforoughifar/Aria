using Northwind.Shared;

static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
foreach (var (raw, expected) in new[] {
    ("09121234567", "09121234567"), ("۰۹۱۲۳۴۵۶۷۸۹", "09123456789"),
    ("+۹۸ (۹۱۲) ۳۴۵-۶۷۸۹", "09123456789"), ("00989123456789", "09123456789"),
    ("989123456789", "09123456789"), ("9123456789", "09123456789"),
    ("۰۲۱-۹۱۰۰۰۰۰۰", "02191000000"), ("+98 (21) 91000000", "02191000000"),
    ("٠٣١٣٦٢٠٠٠٠٠", "03136200000")
}) Check(IranPhone.Normalize(raw) == expected, $"valid normalization: {raw}");
foreach (var raw in new[] { "", " ", "123", "0211234", "0912345678", "091234567890", "@contact", "abc09123456789", "0912x3456789", "+12025550100", "+989123456789+", "00000000000" })
    Check(!IranPhone.IsValid(raw), $"invalid: {raw}");
Check(!IranPhone.IsValid("02191000000", mobileOnly:true), "landline rejected for SMS");
Check(IranPhone.IsValid("+989123456789", mobileOnly:true), "international Iranian mobile accepted for SMS");
Check(IranPhone.IsValidOptional(null) && IranPhone.IsValidOptional("  "), "optional blanks");
Check(!IranPhone.IsValidOptional("021123"), "optional invalid nonblank");
Console.WriteLine("PASS: Iran phone normalization, landline/mobile distinction, invalid characters, optional fields");
