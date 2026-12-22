using Northwind.Core.Services.Catalog;
using Northwind.Core.Services.Common;
using Northwind.Data.Entities.Cart;
using Northwind.Data.Entities.Catalog;
using Northwind.Data.Enums;

namespace Northwind.Core.Services.Commerce;

/// <summary>Keep a selected plan separate from product-base configuration.</summary>
public static class CartPricing
{
    public static bool RequiresReconfiguration(CartItem item) => item.CloudMonths == 0 &&
        (item.PricingOrigin is not (CartPricingOrigin.Legacy or CartPricingOrigin.Plan or CartPricingOrigin.Module)
         || (item.PricingOrigin == CartPricingOrigin.Legacy && item.ConfiguredUnitPriceToman is not null));

    public static CartPricingOrigin EffectiveOrigin(CartItem item)
    {
        if (RequiresReconfiguration(item))
            throw new BusinessRuleException("این قلم قدیمی باید برای تعیین قیمت درست حذف و دوباره به سبد اضافه شود.", "cart_reconfigure_required");
        return item.PricingOrigin == CartPricingOrigin.Legacy ? CartPricingOrigin.Plan : item.PricingOrigin;
    }

    public static void EnsureCompatibleOrigin(CartItem existing, CartPricingOrigin requested)
    {
        if (existing.CloudMonths != 0) return;
        if (EffectiveOrigin(existing) != requested)
            throw new BusinessRuleException("این محصول با روش قیمت‌گذاری دیگری در سبد است؛ ابتدا آن قلم را حذف کنید.", "cart_pricing_origin_conflict");
    }

    public static ModulePriceView Calculate(IModulePricingService pricing, Product product, Category category,
        Plan plan, CartItem item, ModuleSelection selection)
        => EffectiveOrigin(item) == CartPricingOrigin.Plan
            ? pricing.CalculateForPlan(product, category, plan, selection)
            : pricing.Calculate(product, category, selection);

    public static decimal BaseUnitPrice(CartItem item)
    {
        var plan = item.Plan ?? throw new BusinessRuleException("طرح این قلم پیدا نشد.", "cart_reconfigure_required");
        if (item.CloudMonths == 0) return item.ConfiguredUnitPriceToman ?? plan.PriceToman;
        var cloudPrice = plan.Product is null ? 0m : CloudPricing.UnitPrice(plan.Product, item.CloudMonths);
        return cloudPrice > 0 ? cloudPrice : item.ConfiguredUnitPriceToman ?? 0m;
    }

    /// <summary>Never charge an ambiguous or stale configuration at checkout.</summary>
    public static void ValidateCheckout(IModulePricingService pricing, CartItem item)
    {
        if (item.CloudMonths != 0) return;
        var origin = EffectiveOrigin(item);
        if (item.ConfiguredUnitPriceToman is null)
        {
            if (origin == CartPricingOrigin.Module)
                throw new BusinessRuleException("قیمت این قلم نیاز به بررسی دارد؛ آن را حذف و دوباره اضافه کنید.", "cart_reconfigure_required");
            return;
        }
        var plan = item.Plan ?? throw new BusinessRuleException("طرح این قلم پیدا نشد.", "cart_reconfigure_required");
        var product = plan.Product ?? throw new BusinessRuleException("محصول این قلم پیدا نشد.", "cart_reconfigure_required");
        var category = product.Category ?? throw new BusinessRuleException("دسته این قلم پیدا نشد.", "cart_reconfigure_required");
        var selection = new ModuleSelection { ProductId = product.Id, Users = item.Users,
            ExtraCompanies = item.ExtraCompanies, IncludeAndroid = item.IncludeAndroid, IncludeIos = item.IncludeIos };
        var current = Calculate(pricing, product, category, plan, item, selection);
        if (current.TotalToman != item.ConfiguredUnitPriceToman.Value)
            throw new BusinessRuleException("قیمت یا شرایط این قلم تغییر کرده است؛ آن را از سبد حذف و دوباره اضافه کنید و قیمت را بررسی کنید.", "cart_price_changed");
    }
}
