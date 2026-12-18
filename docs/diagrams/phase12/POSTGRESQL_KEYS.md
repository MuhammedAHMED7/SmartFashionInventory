# PostgreSQL anahtar ve ilişki envanteri

Bu liste Phase 12 için ayrı kurulan PostgreSQL veritabanında `pg_constraint` üzerinden okunmuştur.

| Tablo | Birincil anahtar |
|---|---|
| `AuditLogs` | Id |
| `AuthorityTransfers` | Id |
| `CatalogValues` | Id |
| `Categories` | Id |
| `Departments` | Id |
| `EmployeeRequestReviews` | RequestId, ReviewerId |
| `EmployeeRequests` | Id |
| `InventoryAdjustments` | Id |
| `InventoryLocations` | Id |
| `InventoryStocks` | ProductId, LocationId |
| `NoticeOutbox` | Id |
| `NotificationRecipients` | NoticeId, UserId |
| `Notifications` | Id |
| `Permissions` | Id |
| `ProductImages` | ProductId |
| `Products` | Id |
| `PurchaseEvents` | Id |
| `PurchaseOrderLines` | Id |
| `PurchaseOrders` | Id |
| `PurchaseReceiptLines` | Id |
| `PurchaseReceipts` | Id |
| `RegisterSaleLines` | Id |
| `RegisterSales` | Id |
| `RolePermissions` | RoleId, PermissionId |
| `Roles` | Id |
| `SaleOrderLines` | Id |
| `SaleOrders` | Id |
| `SaleRefundLines` | Id |
| `SaleRefunds` | Id |
| `SaleSlips` | SaleId |
| `SalesEvents` | Id |
| `StaffSessionRefreshes` | Hash |
| `StaffSessions` | Id |
| `StockMovements` | Id |
| `StockRequestEvents` | Id |
| `StockRequestLines` | Id |
| `StockRequests` | Id |
| `StockTransferLines` | Id |
| `StockTransfers` | Id |
| `StoreAuthority` | Id |
| `Suppliers` | Id |
| `UserLocationAssignments` | UserId, LocationId |
| `UserPermissions` | Id |
| `Users` | Id |
| `__EFMigrationsHistory` | MigrationId |

| Bağımlı tablo | FK alanları | Hedef tablo | Hedef alanlar | Tekillik |
|---|---|---|---|---|
| `AuditLogs` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `AuditLogs` | ActorUserId | `Users` | Id | Birden çok satır |
| `AuthorityTransfers` | FromUserId | `Users` | Id | Birden çok satır |
| `AuthorityTransfers` | ToUserId | `Users` | Id | Birden çok satır |
| `EmployeeRequestReviews` | RequestId | `EmployeeRequests` | Id | Birden çok satır |
| `EmployeeRequestReviews` | ReviewerId | `Users` | Id | Birden çok satır |
| `EmployeeRequests` | RequestedLocationId | `InventoryLocations` | Id | Birden çok satır |
| `EmployeeRequests` | RequestedRoleId | `Roles` | Id | Birden çok satır |
| `EmployeeRequests` | ApplicantUserId | `Users` | Id | Birden çok satır |
| `EmployeeRequests` | DecidedByUserId | `Users` | Id | Birden çok satır |
| `InventoryAdjustments` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `InventoryAdjustments` | ProductId | `Products` | Id | Birden çok satır |
| `InventoryAdjustments` | MovementId | `StockMovements` | Id | Benzersiz |
| `InventoryAdjustments` | OriginalMovementId | `StockMovements` | Id | Birden çok satır |
| `InventoryAdjustments` | DecidedBy | `Users` | Id | Birden çok satır |
| `InventoryAdjustments` | RequestedBy | `Users` | Id | Birden çok satır |
| `InventoryLocations` | DepartmentId | `Departments` | Id | Birden çok satır |
| `InventoryStocks` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `InventoryStocks` | ProductId | `Products` | Id | Birden çok satır |
| `NoticeOutbox` | AuditId | `AuditLogs` | Id | Benzersiz |
| `NotificationRecipients` | NoticeId | `Notifications` | Id | Birden çok satır |
| `NotificationRecipients` | UserId | `Users` | Id | Birden çok satır |
| `Notifications` | OutboxId | `NoticeOutbox` | Id | Benzersiz |
| `ProductImages` | ProductId | `Products` | Id | Benzersiz |
| `Products` | BrandOptionId | `CatalogValues` | Id | Birden çok satır |
| `Products` | ColorOptionId | `CatalogValues` | Id | Birden çok satır |
| `Products` | SizeOptionId | `CatalogValues` | Id | Birden çok satır |
| `Products` | CategoryId | `Categories` | Id | Birden çok satır |
| `PurchaseEvents` | OrderId | `PurchaseOrders` | Id | Birden çok satır |
| `PurchaseEvents` | OrderId, ReceiptId | `PurchaseReceipts` | OrderId, Id | Birden çok satır |
| `PurchaseEvents` | ActorId | `Users` | Id | Birden çok satır |
| `PurchaseOrderLines` | ProductId | `Products` | Id | Birden çok satır |
| `PurchaseOrderLines` | OrderId | `PurchaseOrders` | Id | Birden çok satır |
| `PurchaseOrders` | WarehouseId | `InventoryLocations` | Id | Birden çok satır |
| `PurchaseOrders` | SupplierId | `Suppliers` | Id | Birden çok satır |
| `PurchaseOrders` | ApprovedBy | `Users` | Id | Birden çok satır |
| `PurchaseOrders` | CreatedBy | `Users` | Id | Birden çok satır |
| `PurchaseReceiptLines` | OrderId, OrderLineId | `PurchaseOrderLines` | OrderId, Id | Birden çok satır |
| `PurchaseReceiptLines` | OrderId, ReceiptId | `PurchaseReceipts` | OrderId, Id | Birden çok satır |
| `PurchaseReceiptLines` | MovementId | `StockMovements` | Id | Benzersiz |
| `PurchaseReceipts` | OrderId | `PurchaseOrders` | Id | Birden çok satır |
| `PurchaseReceipts` | ReceivedBy | `Users` | Id | Birden çok satır |
| `RegisterSaleLines` | ProductId | `Products` | Id | Birden çok satır |
| `RegisterSaleLines` | SaleId | `RegisterSales` | Id | Birden çok satır |
| `RegisterSaleLines` | MovementId | `StockMovements` | Id | Benzersiz |
| `RegisterSales` | OrderId | `SaleOrders` | Id | Benzersiz |
| `RegisterSales` | CashierId | `Users` | Id | Birden çok satır |
| `RolePermissions` | PermissionId | `Permissions` | Id | Birden çok satır |
| `RolePermissions` | RoleId | `Roles` | Id | Birden çok satır |
| `SaleOrderLines` | ProductId | `Products` | Id | Birden çok satır |
| `SaleOrderLines` | OrderId | `SaleOrders` | Id | Birden çok satır |
| `SaleOrders` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `SaleOrders` | SellerId | `Users` | Id | Birden çok satır |
| `SaleRefundLines` | SaleId, SaleLineId | `RegisterSaleLines` | SaleId, Id | Birden çok satır |
| `SaleRefundLines` | SaleId, RefundId | `SaleRefunds` | SaleId, Id | Birden çok satır |
| `SaleRefundLines` | MovementId | `StockMovements` | Id | Benzersiz |
| `SaleRefunds` | SaleId | `RegisterSales` | Id | Birden çok satır |
| `SaleRefunds` | CreatedBy | `Users` | Id | Birden çok satır |
| `SaleRefunds` | DecidedBy | `Users` | Id | Birden çok satır |
| `SalesEvents` | OrderId | `SaleOrders` | Id | Birden çok satır |
| `SalesEvents` | RefundId | `SaleRefunds` | Id | Birden çok satır |
| `SalesEvents` | ActorId | `Users` | Id | Birden çok satır |
| `SaleSlips` | SaleId | `RegisterSales` | Id | Benzersiz |
| `StaffSessionRefreshes` | SessionId | `StaffSessions` | Id | Birden çok satır |
| `StaffSessions` | UserId | `Users` | Id | Birden çok satır |
| `StockMovements` | ProductId, LocationId | `InventoryStocks` | ProductId, LocationId | Birden çok satır |
| `StockMovements` | OriginalMovementId | `StockMovements` | Id | Benzersiz |
| `StockMovements` | ActorUserId | `Users` | Id | Birden çok satır |
| `StockRequestEvents` | RequestId | `StockRequests` | Id | Birden çok satır |
| `StockRequestEvents` | ActorId | `Users` | Id | Birden çok satır |
| `StockRequestLines` | ProductId | `Products` | Id | Birden çok satır |
| `StockRequestLines` | RequestId | `StockRequests` | Id | Birden çok satır |
| `StockRequests` | FromLocationId | `InventoryLocations` | Id | Birden çok satır |
| `StockRequests` | ToLocationId | `InventoryLocations` | Id | Birden çok satır |
| `StockRequests` | RequestedBy | `Users` | Id | Birden çok satır |
| `StockTransferLines` | RequestLineId | `StockRequestLines` | Id | Birden çok satır |
| `StockTransferLines` | ShipmentLineId | `StockTransferLines` | Id | Birden çok satır |
| `StockTransferLines` | StockTransferId | `StockTransfers` | Id | Birden çok satır |
| `StockTransfers` | RequestId | `StockRequests` | Id | Birden çok satır |
| `StockTransfers` | ShipmentId | `StockTransfers` | Id | Birden çok satır |
| `StockTransfers` | ActorId | `Users` | Id | Birden çok satır |
| `StoreAuthority` | ManagerUserId | `Users` | Id | Birden çok satır |
| `UserLocationAssignments` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `UserLocationAssignments` | UserId | `Users` | Id | Birden çok satır |
| `UserPermissions` | LocationId | `InventoryLocations` | Id | Birden çok satır |
| `UserPermissions` | PermissionId | `Permissions` | Id | Birden çok satır |
| `UserPermissions` | GrantedByUserId | `Users` | Id | Birden çok satır |
| `UserPermissions` | UserId | `Users` | Id | Birden çok satır |
| `Users` | RoleId | `Roles` | Id | Birden çok satır |

## Kısmi indeksler

- `CREATE UNIQUE INDEX "IX_EmployeeRequests_ApplicantUserId" ON sfi_v3."EmployeeRequests" USING btree ("ApplicantUserId") WHERE ("Status" = 0)`
- `CREATE INDEX "IX_NoticeOutbox_NextAttemptAt_Id" ON sfi_v3."NoticeOutbox" USING btree ("NextAttemptAt", "Id") WHERE ("CompletedAt" IS NULL)`
- `CREATE INDEX "IX_NotificationRecipients_Unread" ON sfi_v3."NotificationRecipients" USING btree ("UserId", "NoticeId") WHERE ("ReadAt" IS NULL)`
- `CREATE UNIQUE INDEX "UX_UserPermissions_OpenGlobal" ON sfi_v3."UserPermissions" USING btree ("UserId", "PermissionId") WHERE (("RevokedAt" IS NULL) AND ("LocationId" IS NULL))`
- `CREATE UNIQUE INDEX "UX_UserPermissions_OpenLocation" ON sfi_v3."UserPermissions" USING btree ("UserId", "PermissionId", "LocationId") WHERE (("RevokedAt" IS NULL) AND ("LocationId" IS NOT NULL))`
- `CREATE UNIQUE INDEX "UX_Users_OnePrimaryManager" ON sfi_v3."Users" USING btree ("RoleId") WHERE ("RoleId" = 1)`

## MVP V4 eki

Phase 17 şemasında 47 tablo vardır. Phase 12 envanterindeki 45 tabloya `StoreSetupGrant` ve `StoreSettings` eklenmiştir. Her ikisi `Id` birincil anahtarını ve `Id = 1` singleton kısıtını taşır. Kurulum kaydı hash, geçerlilik ve tüketim durumunu birlikte doğrulayan check constraint içerir. Mağaza ayarı ad, sürüm ve logo sınırlarını denetler. İki kayıt arasında fiziksel FK bulunmaz. Kurulum hizmeti tutarlılığı işlem içinde yönetir.
