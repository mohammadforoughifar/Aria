# Shared category capacity: implementation and release status

**Not production-ready or deployed.** Work is isolated on branch `category-shared-user-pricing` in `/home/user/aria-category-pricing`; the original dirty worktree must not be reset. Do not merge or deploy without resolving the blockers below.

## Implemented locally
- Cart and checkout group user charges by customer/category. Each product has one local base price; legacy plan IDs identify a product but do not set its new price or seats. Cloud period prices remain.
- The cart stores the requested user count; changing it updates other products of the category. Quantities do not multiply the shared charge. Historic cart rows must be removed and re-added.
- Verified category capacity and order capacity snapshots have new EF entities/migrations. Previously purchased capacity is reused on later orders. Unknown historical capacity requires review rather than inference. Support can review capacity and mark external activation pending/completed on an admin page.
- Refund/cancellation marks affected capacity for manual review. Checkout compares its recalculated total with the total displayed to the customer. Guest checkout with an existing email requires login to avoid using another account's entitlement.
- Order/invoice views show capacity charge snapshots; payment and licence activation remain the application's existing mock payment and separate manual licensing system.
- Standalone capacity upgrades are available to signed-in users with reviewed, stored category capacity, through `/dashboard/category-capacities`. The category target replaces any previous target for that user/category. It is grouped with product requests at the maximum target and charged only above verified capacity. The row can be removed, and checkout blocks it if capacity/configuration has become invalid. Old unreviewed categories are listed but cannot be upgraded.
- Added `20261227093606_CartCategoryUpgrades`; no migrations have been executed on the real host. API tests cover authorization, bounds, cart replacement, stale total, standalone checkout with no product or installation fee, invoice snapshots, later incremental upgrades, mixed carts and changed capacity; browser tests cover the mock-only upgrade checkout at 1440 and 390 pixels.
- Local API and browser tests exercise two products, 30 included users, 35 requested users, cart/checkout totals, customer capacity on a later order, stale totals, review on refund, invoice snapshots and manual activation status.

## Release blockers / remaining work
1. SQL Server migrations, unique-row contention, rowversion conflicts and real serializable transaction/concurrency behavior have not been exercised against a real SQL Server. Existing migration `20261222065705_CartPricingOrigin` must precede `SharedCategoryCapacity`, `CapacityReviewFlag`, and `CartCategoryUpgrades`. No migration has been run on the host.
2. The standalone upgrade has only been exercised against EF InMemory; test cancellation/refund, simultaneous checkout/upgrade edits, tax/coupons and price changes against SQL Server before release.
3. Checkout lacks a durable idempotency key for retry/unknown transaction-commit outcomes; verify and implement before enabling real payments. Payment provider is currently mock.
4. Legacy admin manual-order flow remains a separate old pricing path and must be migrated to the category policy or explicitly disabled after approval; it is not covered by the new online-cart pricing.
5. The historic admin review list is capped and does not yet have robust server-side paging/search or an immutable audit trail for every manual adjustment. Confirm refund/partial-refund and manual review policy with support.
6. Verify all paths after update: coupons/campaigns, tax, multi-company/mobile addons, cloud/local, concurrency, old carts, refund, checkout retries, desktop/mobile, mock and real provider isolation. Resolve any failures before release.
