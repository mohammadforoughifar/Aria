# Package shared add-ons — work in progress

Package-quote logic remains unconnected to the storefront, checkout, orders or deployment. The category admin now persists separate, optional package platform base prices; these new prices are not used by current checkout. Do not use the isolated calculator for real billing until the full flow is implemented and reviewed. No SQL Server testing is authorized by the user.

## Confirmed requirements
- Existing product category is a package; each category has its own base price.
- Base prices are defined per category for Web/Desktop, Android and iOS separately. Customers may choose Android alone or any combination; the platform selection applies to all products in that package. Products selected in the package each have their own price.
- Confirmed: ownership and first-purchase charging are tracked per platform; a previously purchased Web base is not charged again, but a newly selected Android base is charged once.
- Existing product ownership is also credited when adding a new platform; its product price is not charged again.
- Cloud subscriptions and existing monthly/yearly pricing are out of scope for these changes and must remain unchanged.
- A cart can include multiple packages. Shared extras are selected and charged once per category/package, not per product. Manager configures included quantity and rate per package.
- Previously verified quantities for users, companies, mobile and other addons are credited; only the increment above verified capacity is chargeable. Unverified historical customers require support review; do not infer ownership or set verified quantities from historical sales automatically.
- Remove the configured user maximum, not the price of additional users. Other addon limits and mobile platform semantics need confirmation during implementation.
- Historical orders remain unchanged. External license activation remains manual. Monthly/yearly cloud pricing remains unchanged by the new package price fields.

## Implemented so far
`PackageQuoteCalculator` and `PackageSelectionValidator` are pure, offline units of calculation and validation only. Platform availability must be verified against trusted product data for every selected product. It supports unlimited (integer-range) user selections, per-platform category base ownership, distinct products and generic shared addons. Prices/entitlements must come from authoritative server sources. Tests are under `tools/PackageQuoteChecks` and do not connect to SQL Server.

Additional category admin work: separate nullable base prices for Web, Android and iOS (unconfigured != free), an explicit configuration switch, existing per-user and per-company prices and included quantities; old clients omitting new fields preserve them. Removing the configured user ceiling is implemented in shared capacity, cart, relevant UI and admin checks; the historical database field remains for compatibility and API outputs int.MaxValue. The ceiling removal also affects shared capacity paths used by the current cloud flow; cloud subscription price calculation itself is unchanged. New migration `20261228082133_PackagePlatformBasePrices` is generated offline and not run or tested on SQL Server. Browser and category service checks ran only against an EF InMemory temporary server. The old production system remains unchanged.

## Required before release
Define entitlement lifecycle and snapshots for category base and addons, SQL migration/backfill policy, transaction concurrency, retries/idempotency, refunds and review, shared cart/admin/manual-order/UI/API, taxes and discounts, isolation from the cloud flow, and coverage of existing data. The new migration has not been run anywhere; no deployed-site change has been made, so the live cart may still enforce the previous cap. Existing site may still have HTTP 500.30 and payment is mock.

## Package-selection page (preview only)

A standalone, noindex route `/package-purchase` reads categories and all active product pages from the existing API. It allows multiple independently configured categories, shared platform selection, products, and category-wide user/company counts. The amount shown is an indicative first-purchase estimate before tax, discount and prior ownership. Category and product platform compatibility are checked in the client for usability, including disabled mobile. No cart write or order endpoint is called; the cart button is disabled. This is not authorization or authoritative pricing: the server must repeat all checks and quote against verified entitlements and current data when checkout is implemented. The page is not linked into the public navigation.

The route, localhost proxy and page were checked with Playwright on a temporary EF InMemory server and fictional sample package base prices. SQL Server and the real hosting environment were not touched.
