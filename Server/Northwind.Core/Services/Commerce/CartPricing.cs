using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;

namespace Northwind.Core.Services.Commerce;

/// <summary>New orders must use category-wide pricing. Historic cart rows are not guessed.</summary>
public static class CartPricing
{
    public static bool RequiresReconfiguration(CartItem item) => item.PricingOrigin != CartPricingOrigin.CategoryShared;

    public static CartPricingOrigin EffectiveOrigin(CartItem item)
    {
        if (RequiresReconfiguration(item))
            throw new BusinessRuleException("این قلم قدیمی باید حذف و دوباره به سبد اضافه شود.", "cart_reconfigure_required");
        return item.PricingOrigin;
    }

    public static void EnsureCompatibleOrigin(CartItem existing, CartPricingOrigin requested)
    {
        if (EffectiveOrigin(existing) != requested)
            throw new BusinessRuleException("این قلم را حذف و دوباره به سبد اضافه کنید.", "cart_reconfigure_required");
    }

    public static ModulePriceView Calculate(IModulePricingService pricing, Product product, Category category,
        Plan plan, CartItem item, ModuleSelection selection)
    {
        EffectiveOrigin(item);
        // Validate the user's request, then price the product separately from shared seats.
        var requestedUsers = selection.Users;
        selection.Users = Math.Min(requestedUsers, Math.Max(category.UsersIncluded, category.MaxUsers));
        _ = pricing.Calculate(product, category, selection);
        selection.Users = Math.Max(1, category.UsersIncluded);
        return pricing.Calculate(product, category, selection);
    }

    public static decimal BaseUnitPrice(CartItem item)
    {
        var plan = item.Plan ?? throw new BusinessRuleException("طرح این قلم پیدا نشد.", "cart_reconfigure_required");
        if (item.CloudMonths == 0) return item.ConfiguredUnitPriceToman ?? plan.PriceToman;
        var cloudPrice = plan.Product is null ? 0m : CloudPricing.UnitPrice(plan.Product, item.CloudMonths);
        return cloudPrice > 0 ? cloudPrice : item.ConfiguredUnitPriceToman ?? 0m;
    }

    public static void ValidateCheckout(IModulePricingService pricing, CartItem item)
    {
        EffectiveOrigin(item);
        var plan = item.Plan ?? throw new BusinessRuleException("طرح این قلم پیدا نشد.", "cart_reconfigure_required");
        var product = plan.Product ?? throw new BusinessRuleException("محصول این قلم پیدا نشد.", "cart_reconfigure_required");
        var category = product.Category ?? throw new BusinessRuleException("دسته این قلم پیدا نشد.", "cart_reconfigure_required");
        var selection = new ModuleSelection { ProductId = product.Id, Users = item.Users,
            ExtraCompanies = item.ExtraCompanies, IncludeAndroid = item.IncludeAndroid, IncludeIos = item.IncludeIos };
        var current = Calculate(pricing, product, category, plan, item, selection);
        var expected = item.CloudMonths == 0 ? current.TotalToman : CloudPricing.UnitPrice(product, item.CloudMonths);
        if (item.CloudMonths != 0 && (!product.CloudEnabled || !CloudPricing.IsValid(item.CloudMonths) || expected <= 0))
            throw new BusinessRuleException("اشتراک ابری این قلم دیگر قابل خرید نیست.", "cloud_not_available");
        if (item.ConfiguredUnitPriceToman != expected)
            throw new BusinessRuleException("قیمت یا شرایط این قلم تغییر کرده است؛ آن را حذف و دوباره اضافه کنید.", "cart_price_changed");
    }
}
