# Package shared add-ons — work in progress

Package selections now have separate unpriced cart storage; package-quote logic remains unconnected to checkout, orders or deployment. The category admin now persists separate, optional package platform base prices; these new prices are not used by current checkout. Do not use the isolated calculator for real billing until the full flow is implemented and reviewed. No SQL Server testing is authorized by the user.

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

## Package-selection page and unpriced cart

A standalone, noindex route `/package-purchase` reads categories and all active product pages from the existing API. It allows multiple independently configured categories, shared platform selection, products, and category-wide user/company counts. The amount shown is an indicative first-purchase estimate before tax, discount and prior ownership. Category and product platform compatibility are checked in the client for usability, including disabled mobile. The active category is saved explicitly to the server-side cart; each package is saved separately. Reopening restores selections, and the cart can remove them. No package price is accepted from the browser or written as a legacy plan line. This is not authorization or authoritative pricing: the server must repeat all checks and quote against verified entitlements and current data when checkout is implemented. The page is not linked into the public navigation.

The route, localhost proxy and page were checked with Playwright on a temporary EF InMemory server and fictional sample package base prices. SQL Server and the real hosting environment were not touched.

## Unpriced package cart (stage 1)

`PackageCartSelections` is a separate table with category, product IDs, shared flags and shared user/company counts; it contains no price or order. `PUT /api/v1/cart/packages/{categoryId}` validates active products, category membership, platform compatibility, configured package prices, and user/company rules against current server data. `DELETE /api/v1/cart/packages/{id}` is owner-scoped. `GET /api/v1/cart` revalidates saved rows and marks outdated selections for review. Multiple categories are supported. A customer saves each configured package explicitly; unsaved edits are not included.

Guest ownership uses the existing browser cart key. On a signed-in cart read, nonconflicting guest package rows are adopted by the account. If the account and guest each have a selection in the same category, both remain visible; the customer must explicitly remove one before editing. The guest key remains necessary to see and resolve that conflict, so the customer should resolve it before signing out or changing browsers. No automatic choice or data merging is performed for conflicts. Account and guest authorization share the existing cart ownership policy.

Cart and checkout UI clearly block payment while any package is present, including a mixed cart. Server-side `OrderService` also rejects new checkout with `package_checkout_not_available` inside the serializable checkout transaction; idempotent recovery of an existing request remains available. Existing legacy/cloud lines continue using the previous pricing. No package entitlement, final quote, discount/tax treatment, order snapshot, payment or external activation is implemented. The first-purchase estimate is not a payable amount, and excludes prior ownership. These safeguards do not prove SQL Server locking or race behavior.

The incremental migration `20261228102939_PackageCartSelections` was generated but not applied or tested on SQL Server. Its prerequisite `20261228082133_PackagePlatformBasePrices` must already be applied before deployment; actual production schema and startup failure are not verified. Do not deploy this code without a separately reviewed migration/rollback and backup plan. Tests `tools/PackageCartChecks` and `tools/package-cart-ui-regression.mjs` use EF InMemory only; they do not validate SQL migrations, transaction isolation, concurrent requests, IIS or production deployment.
