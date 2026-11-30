DoughTrack starter cafe catalog

The starter catalog is optional and is not executed automatically.

1. Confirm the database name in appsettings.json.
2. Open Database/Migrations/004_seed_cafe_catalog.sql in MySQL Workbench.
3. If your configured database is not doughtrack_db, change the USE line in the SQL file.
4. Run the script after the existing table migrations AND 005_normalize_4nf.sql AND 006_status_flag_tax_receipts.sql have been applied.
5. Keep the MenuImages folder beside the published DoughTrack executable. The project copies these PNG files to the build/publish output automatically.

The script uses INSERT IGNORE. Existing rows are not updated or deleted. The sample menu items include basic starter recipes and starter stock quantities for a demo. Adjust prices, quantities, unit costs, and recipes to match the actual cafe before using this as live inventory data.
