# DoughTrack: setting up the new version

This version changes the database (normalized to 4NF), keeps Active/Inactive in its own
`statuses` table (1 = Active, 0 = Inactive), adds tax, and adds printable receipts. Your existing
data is kept. The database needs **three migration scripts** (005, 006, 007) run once, in order,
before you use the new app. If you already ran 005 and 006, you only need to run **007**.

Nothing here is pushed to GitHub. The folder is a normal copy of your project.

---

## A. Before you start

1. Close DoughTrack if it is open.
2. Make a backup (pick one):
   - MySQL Workbench: **Server > Data Export**, select `doughtrack_db`,
     choose *Export to Self-Contained File*, click *Start Export*.
   - Or command line: `mysqldump -u root -p doughtrack_db > backup.sql`
3. Optional but recommended: practice on a copy first.
   Create a database called `doughtrack_dev`, import your backup into it, and change the
   `USE doughtrack_db;` line at the top of both scripts to `USE doughtrack_dev;`.

## B. Run the three migrations (once)

Use an admin MySQL account such as `root`. The account the app uses cannot change tables.

1. Open **MySQL Workbench** and connect to your server.
2. **File > Open SQL Script** and choose
   `DoughTrack/Database/Migrations/005_normalize_4nf.sql`.
3. Click the lightning bolt (**Execute**, Ctrl+Shift+Enter). Wait until it finishes.
   The last result grid should show:
   `users.role_id` = 1, `users.role (must be 0)` = 0,
   `sales.total_amount (must be 0)` = 0, `lookup tables (must be 5)` = 5.
4. Open `006_status_flag_tax_receipts.sql` the same way and execute it.
   The last result grid should show: `menu_items.status is tinyint` = 1,
   `inventory_items.status is tinyint` = 1, `app_settings rows` = 6 or more,
   `sales.tax_rate column` = 1.

5. Open `007_statuses_table.sql` the same way and execute it.
   The last result grid should show: `statuses rows` = 2, `menu_items.status_id` = 1,
   `inventory_items.status_id` = 1, `old status columns (expect 0)` = 0.

Order matters: **005, then 006, then 007.** If you run one too early it stops with a message telling you so.
If you already ran 005 and 006 earlier, skip them and run only 007.

What the scripts do and do not do:
- They never drop a table and never delete a row. Every id stays the same.
- They are safe to run twice.
- Before removing a column they copy it into backup tables named `bak005_*` and `bak006_*`.
  After you have used the system for a while and are happy, you may drop those tables.
- If 005 finds that a stored total does not match its lines, it stops and says so before
  changing anything it cannot undo.
- Old sales stay exactly as they were: their tax rate is saved as 0%, so their totals do not change.

If a script shows an error, do not worry: fix the cause (or send me the exact message) and run it again.

## C. Run the new app

1. Open `DoughTrack.sln` in Visual Studio and **Rebuild Solution** (Build > Rebuild Solution).
2. Check `DoughTrack/appsettings.json` points to your database (`Name`, `User`, `Password`).
3. Press Start. The login screen should show no orange warning.
   If you see "Database update needed", a script has not been run on the database named in
   `appsettings.json`.

Optional demo menu: after 005, 006 and 007, you may run `004_seed_cafe_catalog.sql`.

## D. Set up your receipt and tax (one time, as admin)

1. Log in as the admin and open **Settings**.
2. Click **Receipt and Tax Settings** (admins only).
3. Fill in the business name, address, TIN (optional), the tax name (for example `VAT`),
   the **tax rate %** and a footer message. Click **Save**.
   The starting values are 12% VAT and "Doughtown PH"; change them to match your business.
   Enter `0` to turn tax off.

How tax works:
- Tax is **added on top of** the menu prices: tax = subtotal x rate, total = subtotal + tax.
- Each sale remembers the rate it was made with. Changing the rate later only affects new sales.
- The Sales screen shows subtotal, tax and total while you build the order.
- The dashboard's **Today's Sales** and gross profit are **before tax** (tax is not your income).
  Sales History and receipts show what the customer actually paid.

## E. Using receipts

- After you press Complete Sale, DoughTrack asks "Print the receipt?". Choose Yes to open the
  preview, then use the printer button inside it. (Windows needs a printer installed; "Microsoft
  Print to PDF" works for testing.)
- To reprint later: **Sales History > open a sale > Print Receipt**.
- Receipt number format: `DT-000123` (the sale id).
- The receipt layout is 80 mm wide (thermal receipt printer size). It also prints on A4/Letter.

## F. What else changed

- **Active / Inactive** lives in its own `statuses` table (`1` = Active, `0` = Inactive). Menu items and
  inventory items point to it with `status_id`. The screens still show the words.
- **Inventory categories and units are dynamic.** In Stocks > Add/Edit Item, pick a category or
  unit from the list or type a new one, and it is saved for next time. (Menu and expense
  categories already worked this way.)
- Roles (Admin / Cashier) stay fixed because screen access depends on them.
- Details of the new tables: see `DATABASE_STRUCTURE.md`.

## G. If something goes wrong

- **Restore the backup:** in Workbench, Server > Data Import, choose your backup file.
- **Login screen shows the orange message:** run the scripts (section B, all three) on the database that
  `appsettings.json` names. Login itself still works while you do this.
- **"Receipt could not be shown":** Windows has no printer installed. Add one (for example
  Microsoft Print to PDF) and try again.
