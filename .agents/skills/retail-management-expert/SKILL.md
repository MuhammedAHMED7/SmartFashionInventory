---
name: retail-management-expert
description: "Analyze SmartFashionInventory clothing-store operations across catalog, inventory, replenishment, purchasing, POS, returns, and reports."
---

# Fashion retail

Start at the clerk's actual trigger, then trace actor, location, required record, status changes, quantities and exceptions to the next employee. Keep identifiers and possible fulfillment separate. A style groups SKU variants, while size/color/location decide availability. Check OnHand, Reserved and Available and follow the stock movement trail.

- Internal replenishment goes through request, reservation, shipment and receipt, including partial/damaged receipts and open remainder. Track sender/receiver and quantity conservation.
- Purchase flow covers supplier, order approval, partial receipt and discrepancies. Measure supplier lead time and fulfilled quantities only against scoped records.
- A seller prepares a request and a cashier confirms stock and receipt. Inspect replay, last-unit contention, cancellations and refunds against prior line quantities and disposition. Keep adjustment, return and stock-in-transit distinct.
- For assortment, distinguish best sellers from margin, slow-moving from zero availability, and seasonal performance from incomplete time windows. Specify date range, sites, return treatment and stock basis. Preserve usability for staff and customer handoffs in Turkish.
- Validate the complete work cycle with role/location handoffs and records. A successful build provides compilation evidence only.

Use the [V3 operating model](../../../docs/MVP_V3_DRAFT.md), [user guide](../../../docs/USER_GUIDE_TR.md) and scenario evidence that matches the task.
