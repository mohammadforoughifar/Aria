# Package shared add-ons — work in progress

Not connected to the storefront, admin, checkout, orders, persistence or deployment. Do not use this isolated calculator for real billing until the full flow is implemented and reviewed. No SQL Server testing is authorized by the user.

## Confirmed requirements
- Existing product category is a package; each category has its own base price.
- Base prices are defined per category for Web/Desktop, Android and iOS separately. Customers may choose Android alone or any combination; the platform selection applies to all products in that package. Products selected in the package each have their own price.
- Confirmed: ownership and first-purchase charging are tracked per platform; a previously purchased Web base is not charged again, but a newly selected Android base is charged once.
- Existing product ownership is also credited when adding a new platform; its product price is not charged again.
- Cloud subscriptions and existing monthly/yearly pricing are out of scope for these changes and must remain unchanged.
- A cart can include multiple packages. Shared extras are selected and charged once per category/package, not per product. Manager configures included quantity and rate per package.
- Previously verified quantities for users, companies, mobile and other addons are credited; only the increment above verified capacity is chargeable. Unverified historical customers require support review; do not infer ownership or set verified quantities from historical sales automatically.
- Remove the configured user maximum, not the price of additional users. Other addon limits and mobile platform semantics need confirmation during implementation.
- Historical orders remain unchanged. External license activation remains manual. Monthly/yearly cloud pricing remains available; interaction with package charges for cloud is not yet specified.

## Implemented so far
`PackageQuoteCalculator` and `PackageSelectionValidator` are pure, offline units of calculation and validation only. Platform availability must be verified against trusted product data for every selected product. It supports unlimited (integer-range) user selections, per-platform category base ownership, distinct products and generic shared addons. Prices/entitlements must come from authoritative server sources. Tests are under `tools/PackageQuoteChecks` and do not connect to SQL Server.

## Required before release
Define entitlement lifecycle and snapshots for category base and addons, SQL migration/backfill policy, transaction concurrency, retries/idempotency, refunds and review, shared cart/admin/manual-order/UI/API, taxes and discounts, isolation from the cloud flow, and coverage of existing data. No migration or deployed-site change has been made. Current `CategoryCapacityPricing` still enforces the existing max; it must not be claimed that the live cart has no cap. Existing site may still have HTTP 500.30 and payment is mock.
