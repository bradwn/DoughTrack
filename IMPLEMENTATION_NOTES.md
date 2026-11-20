# DoughTrack implementation notes — November 21, 2026

## Changes made
- Main window now starts maximized.
- Sales split layout uses a 58/42 initial split with minimum panel widths to give the order panel more usable room.
- Shared UI input/button/grid fonts were increased slightly.
- Data-grid columns whose names or headers identify record IDs are hidden; IDs remain in the models/database. Search-by-ID is supported in menu-item, sales product, inventory, expense, and sales-history searches.
- Ingredient/supply unit picker includes kg, g, L, ml, pcs, pack, bottle, and box. The selected unit remains saved on the inventory item.
- Removed Stock-In and Low Stock navigation entries. Existing stock-in tables/repositories were retained to preserve historic data and existing logic.
- Added a notification bell with a low-stock count badge, a 30-second refresh, and a dialog listing active items at/below their reorder point.
- Added Admin/Cashier role support. Existing accounts default to Admin. Cashiers see only Sales and Sales History; Cashier account creation is available from Admin Settings.

## Required database step
Run `Database/Migrations/003_user_roles.sql` in MySQL Workbench against the same database used by the application. The script currently targets `doughtrack_db`; change its `USE` line if your `DoughTrack/appsettings.json` uses a different schema.

## Configuration safety
The uploaded project archive contained a database password in `DoughTrack/appsettings.json`. The packaged copy replaces it with the safe placeholder values from `appsettings.example.json`. Enter your own local database password before running the app. Do not share the configured file publicly.

## Important operational note
The Stock-In navigation tab is removed as requested, but the existing stock-in data structures and repository code are intentionally retained. Inventory quantities can still be corrected from the Stocks item editor. If you later want a dedicated receiving workflow without a Stock-In tab, it should be added as an action inside Stocks.

## Verification status
The source files and project structure were inspected and edited. A .NET build could not be run in this environment because the .NET SDK is not installed. Please open the solution on Windows with the .NET 10 SDK, run the SQL migration, build, and test both roles before presentation. No claim is made that a Windows runtime test has been completed.
