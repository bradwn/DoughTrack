# DoughTrack database structure

Updated 2026-11-24 for **migration 005 (Fourth Normal Form)** **migration 006 (status flag, tax, receipts)** and **migration 007 (statuses table)**. The server and connection
notes below were checked against live MySQL on 2026-11-04; the table section describes the
schema *after* `005_normalize_4nf.sql`, `006_status_flag_tax_receipts.sql` and `007_statuses_table.sql` have been run.
See `SETUP_INSTRUCTIONS.md` for the step-by-step.
`PROJECT_REQUIREMENTS.md` is not the source for this document.

## Server

- Product: MySQL 9.6.0 (migration 005 needs 8.0.16 or newer)
- Application port: **3306**. Port 33060 is the X Protocol port and is not used by the VB app.
- Charset: `utf8mb4`. Table collation: `utf8mb4_unicode_ci` (text comparison is case-insensitive).
- Engine: InnoDB

## Connection

`DoughTrack/Data/DatabaseHelper.vb` reads `DoughTrack/appsettings.json`
(`Server`, `Port`, `Name`, `User`, `Password`). The password stays in `appsettings.json` only.
`appsettings.example.json` uses the placeholder `your-password`.

The application login needs `SELECT`, `INSERT`, `UPDATE`, `DELETE` on the DoughTrack database.
It does **not** need `ALTER` or `CREATE`; migrations are run by an administrator in Workbench.

## Running the migration (read this first)

1. Close DoughTrack.
2. Back up: `mysqldump` the database, or at least try the script on `doughtrack_dev` first
   (change the `USE` line at the top of the script).
3. In MySQL Workbench run `Database/Migrations/005_normalize_4nf.sql`, then `006_status_flag_tax_receipts.sql`, then `007_statuses_table.sql` (Ctrl+Shift+Enter each).
4. The last result grid should show: `users.role_id` = 1, `users.role (must be 0)` = 0,
   `sales.total_amount (must be 0)` = 0, `lookup tables (must be 5)` = 5.

Properties of the script:

- Safe to run twice. Each step checks whether it is already done.
- Never drops a table and never deletes a row.
- Copies every column it is about to remove into `bak005_sales`, `bak005_sale_items`,
  `bak005_stock_ins`, `bak005_users`. Drop those yourself once you are satisfied.
- Stops before changing anything irreversible if a stored total does not match the lines it was
  calculated from (it tells you which check failed).
- Also repairs migration 002 (sale name + cost snapshot) if that was never applied.
- Ids are preserved, so existing sales, recipes and stock-ins keep pointing at the right rows.

Login safety: `UserRepository.GetByUsername` tries the new layout first and falls back to the old
`users` layout, so you can still log in on a database that has not been migrated yet. The login
screen shows "Database update needed" in that case. Other screens need migration 005.

Run `004_seed_cafe_catalog.sql` (optional demo data) only **after** 005, 006 and 007.

## Tables after migration 005

### Lookup tables (new)

| Table | Columns | Notes |
| --- | --- | --- |
| roles | role_id PK, role_name | unique; seeded `Admin`, `Cashier` |
| inventory_categories | inventory_category_id PK, category_name | unique; seeded `Ingredients`, `Supplies` |
| menu_categories | menu_category_id PK, category_name | unique; filled from existing menu items |
| expense_categories | expense_category_id PK, category_name | unique; filled from existing expenses |
| statuses | status_id PK (1 or 0, not auto-numbered), status_name | unique; `1 = Active`, `0 = Inactive` |
| units | unit_id PK, unit_code | unique; kg, g, L, ml, pcs, pc, pack, bottle, box plus any unit already in the data |

Blank old categories become `Uncategorized`. Menu, inventory and expense categories and units typed in the app are created on
demand by `Data/LookupRepository.vb`. Roles stay fixed (screen access depends on them).

### users

| Column | Type | Notes |
| --- | --- | --- |
| user_id | int | PK, auto-increment |
| username | varchar(50) | NOT NULL, unique |
| password_hash | varchar(255) | NOT NULL (PBKDF2, `iterations.salt.hash`) |
| full_name | varchar(100) | NOT NULL |
| role_id | int | NOT NULL, FK roles (was `role` enum) |
| created_at | datetime | NOT NULL, default CURRENT_TIMESTAMP |

### menu_items

| Column | Type | Notes |
| --- | --- | --- |
| menu_item_id | int | PK, auto-increment |
| menu_item_name | varchar(100) | NOT NULL, unique |
| menu_category_id | int | NOT NULL, FK menu_categories (was `category` text) |
| selling_price | decimal(10,2) | NOT NULL, check >= 0 |
| image_path | varchar(255) | NULL |
| status_id | tinyint(1) | NOT NULL, default 1, FK statuses. 1 = Active, 0 = Inactive |

### inventory_items

| Column | Type | Notes |
| --- | --- | --- |
| inventory_item_id | int | PK, auto-increment |
| item_name | varchar(100) | NOT NULL, unique |
| inventory_category_id | int | NOT NULL, FK inventory_categories (was `category` enum) |
| unit_id | int | NOT NULL, FK units (was `unit` text) |
| quantity | decimal(12,3) | NOT NULL, default 0, check >= 0. On-hand balance |
| reorder_point | decimal(12,3) | NOT NULL, default 0, check >= 0 |
| unit_cost | decimal(12,4) | NOT NULL, default 0, check >= 0. Weighted-average cost |
| status_id | tinyint(1) | NOT NULL, default 1, FK statuses. 1 = Active, 0 = Inactive |

### menu_item_ingredients

| Column | Type | Notes |
| --- | --- | --- |
| menu_item_ingredient_id | int | PK, auto-increment |
| menu_item_id | int | NOT NULL, FK menu_items |
| inventory_item_id | int | NOT NULL, FK inventory_items |
| quantity_required | decimal(12,3) | NOT NULL, check > 0 |
| unit_id | int | NOT NULL, FK units (was `unit` text). May differ from the item's own unit (g vs kg) |

Unique (`menu_item_id`, `inventory_item_id`).

### sales

| Column | Type | Notes |
| --- | --- | --- |
| sale_id | int | PK, auto-increment |
| sale_date_time | datetime | NOT NULL, default CURRENT_TIMESTAMP, indexed |
| tax_rate | decimal(5,2) | NOT NULL, default 0.00, check 0..100. Rate used by this sale (old sales = 0) |
| user_id | int | NOT NULL, FK users |

`total_amount` and `cogs_amount` were removed: they are calculated from the sale's lines.
Tax is added on top: `tax = ROUND(subtotal * tax_rate / 100, 2)`, `total = subtotal + tax`
(see view `v_sale_totals`).

### sale_items

| Column | Type | Notes |
| --- | --- | --- |
| sale_item_id | int | PK, auto-increment |
| sale_id | int | NOT NULL, FK sales |
| menu_item_id | int | NOT NULL, FK menu_items |
| menu_item_name | varchar(100) | NOT NULL. Name at the time of sale (historical snapshot) |
| quantity | int | NOT NULL, check > 0 |
| unit_price | decimal(10,2) | NOT NULL, check >= 0. Price at the time of sale |
| cogs_amount | decimal(12,2) | NOT NULL, default 0, check >= 0. Cost of goods at the time of sale |

`subtotal` was removed: it is `quantity * unit_price`.

### stock_ins

| Column | Type | Notes |
| --- | --- | --- |
| stock_in_id | int | PK, auto-increment |
| stock_in_date | date | NOT NULL |
| user_id | int | NOT NULL, FK users |

`total_cost` was removed: it is `SUM(stock_in_items.subtotal)` (see view `v_stock_in_totals`).

### stock_in_items

| Column | Type | Notes |
| --- | --- | --- |
| stock_in_item_id | int | PK, auto-increment |
| stock_in_id | int | NOT NULL, FK stock_ins |
| inventory_item_id | int | NOT NULL, FK inventory_items |
| quantity | decimal(12,3) | NOT NULL, check > 0 (in the item's own unit) |
| unit_cost | decimal(12,4) | NOT NULL, check >= 0 |
| subtotal | decimal(12,2) | NOT NULL. Amount paid for the line (see exceptions) |

### expenses

| Column | Type | Notes |
| --- | --- | --- |
| expense_id | int | PK, auto-increment |
| expense_date | date | NOT NULL |
| expense_category_id | int | NOT NULL, FK expense_categories (was `category` text) |
| amount | decimal(10,2) | NOT NULL, check > 0 |
| description | varchar(255) | NULL |

### app_settings (new in 006)

| Column | Type | Notes |
| --- | --- | --- |
| setting_key | varchar(50) | PK |
| setting_value | varchar(255) | NOT NULL |

Keys: `business_name`, `business_address`, `business_tin`, `tax_label`, `tax_rate_percent`,
`receipt_footer`. Edited in the app under Settings > Receipt and Tax Settings.

### Views (reporting convenience; the app does not depend on them)

`v_sale_totals` (sale_id, sale_date_time, user_id, tax_rate, subtotal, tax_amount, total_amount, cogs_amount) and
`v_stock_in_totals` (stock_in_id, stock_in_date, user_id, total_cost). Both are
`SQL SECURITY INVOKER`.

## Foreign keys

| Name | From | To |
| --- | --- | --- |
| fk_users_role | users.role_id | roles.role_id |
| fk_menu_items_category | menu_items.menu_category_id | menu_categories.menu_category_id |
| fk_inventory_items_category | inventory_items.inventory_category_id | inventory_categories.inventory_category_id |
| fk_inventory_items_unit | inventory_items.unit_id | units.unit_id |
| fk_menu_items_status | menu_items.status_id | statuses.status_id |
| fk_inventory_items_status | inventory_items.status_id | statuses.status_id |
| fk_mii_menu_item | menu_item_ingredients.menu_item_id | menu_items.menu_item_id |
| fk_mii_inventory_item | menu_item_ingredients.inventory_item_id | inventory_items.inventory_item_id |
| fk_mii_unit | menu_item_ingredients.unit_id | units.unit_id |
| fk_sales_user | sales.user_id | users.user_id |
| fk_si_sale | sale_items.sale_id | sales.sale_id |
| fk_si_menu_item | sale_items.menu_item_id | menu_items.menu_item_id |
| fk_stockin_user | stock_ins.user_id | users.user_id |
| fk_sii_stock_in | stock_in_items.stock_in_id | stock_ins.stock_in_id |
| fk_sii_inventory_item | stock_in_items.inventory_item_id | inventory_items.inventory_item_id |
| fk_expenses_category | expenses.expense_category_id | expense_categories.expense_category_id |

## Normalization notes

| Form | How the schema meets it |
| --- | --- |
| 1NF | Every column is atomic. Repeating groups live in child tables (`sale_items`, `stock_in_items`, `menu_item_ingredients`). |
| 2NF | Every non-key column depends on the whole key. The only composite natural key is (`menu_item_id`, `inventory_item_id`) on a recipe line, and both of its columns (`quantity_required`, `unit_id`) describe that pair. |
| 3NF / BCNF | No non-key column determines another. Repeated text (role, categories, units) moved to lookup tables so each fact is stored once. Values calculated from other rows (sale totals, line subtotals, stock-in totals, sale COGS total) were removed. |
| 4NF | No table holds two independent multi-valued facts about the same key. Recipe lines, sale lines and stock-in lines each belong to a different parent, and there is no table that lists, say, both "ingredients" and "allergens" for one menu item. The original schema had no multi-valued dependency violations; most of the work was in 2NF-3NF/BCNF. |

Deliberate exceptions (kept on purpose, not forgotten):

- `sale_items.unit_price`, `sale_items.menu_item_name`, `sale_items.cogs_amount` are historical
  facts about that sale. Editing a menu item later must not change old receipts or profit figures.
- `stock_in_items.subtotal` is the amount actually paid. `unit_cost` is stored rounded to 4
  decimals, so `quantity * unit_cost` is not always exactly the subtotal. Recomputing it would
  change money by cents.
- `inventory_items.quantity` and `inventory_items.unit_cost` are running values maintained inside
  the sale and stock-in transactions (on-hand balance, weighted-average cost).
- `sale_items.unit_price` etc. are snapshots; the sale's `tax_rate` is a snapshot too, so changing the tax setting never rewrites old receipts.
- Whether a recipe unit is compatible with an inventory unit (g vs kg) is enforced by the
  application (`UnitConverter`), not by the database.
