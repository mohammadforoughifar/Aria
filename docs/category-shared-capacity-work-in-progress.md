# Shared category user capacity — work in progress

This work is NOT integrated into pricing, checkout, licence activation, the UI, or production.
Do not deploy the helper by itself as a solution.

## Confirmed business rules
- One base local price per product; remove user-count-based product plans from the purchasing experience.
- Every product inherits the included users configured for its category, e.g. 30.
- Additional seats are a shared customer/category capacity; once purchased they apply to all category products, including future purchases. Charge only for the increase above verified current capacity.
- Cloud monthly and annual prices remain, and user capacity derives from the category.
- Historical orders must not be altered or automatically inferred; support must review and establish prior capacity.
- The store does not issue licences. Support activates capacity manually in the external licensing system.

## Implemented
`CategoryCapacityPricing` is a pure, isolated calculator. `CategoryCapacityCartPricing` groups cart selections by category and emits one charge per category from authoritative policy and explicitly verified capacity. Neither helper reads or writes a database or is connected to the existing cart and checkout. `tools/CategoryCapacityChecks` tests shared calculation across products, category isolation, incremental upgrades, max validation, and preservation of already verified capacity when limits are lowered.

## Required before release
- Establish durable per-customer/category verified entitlements and immutable purchase/upgrade records. Include an explicit pending-review state for historical purchases; do not silently infer their capacity. Provide support review and manual activation workflow.
- Design and implement upgrade-only purchases without requiring a product to be purchased again. Allocate additional-seat charge once per category even for multiple products, quantities and mixed local/cloud lines; capture line/charge breakdown, campaign and tax policy consistently.
- Integrate a single authoritative pricing operation into cart, quotes and checkout. Recalculate at checkout from trusted server data; handle price changes, existing carts and the legacy plan API without undercharging or charging twice. Serialize concurrent capacity purchases per account/category and ensure idempotency.
- Define safe guest-to-account behavior. Never grant or deduct existing entitlements based only on an unverified billing email. Handle refunds/cancellations without destroying historical documents or removing previously purchased capacity incorrectly.
- Update local and cloud product UI, configurators, cart, admin product/category screens, order invoices and support dashboard. Preserve historical product plan and order records; do not delete them from the database.
- Implement and test migration and historical review on a staging copy, including existing order records and the previously undeployed CartPricingOrigin migration. Do not mutate production without an approved deployment plan and backup.
- Test server and browser flows end-to-end, multiple categories, multiple products, separate orders, mixed cloud/local, invalid values, concurrent checkout, retry, discounts, tax, pending/manual review, and activation status. Confirm behavior in the external licensing system through support.
