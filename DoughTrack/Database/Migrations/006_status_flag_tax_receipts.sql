-- =====================================================================
-- 006_status_flag_tax_receipts.sql
--
--   1. menu_items.status and inventory_items.status become TINYINT(1):
--        1 = Active, 0 = Inactive   (was ENUM('Active','Inactive'))
--   2. New table app_settings (business name/address, tax label, tax rate,
--      receipt footer) so receipts and tax are configurable, not hard-coded.
--   3. sales.tax_rate: the tax rate used by each sale, saved with the sale.
--      Old sales get 0.00 (they were recorded without tax), so their totals
--      do not change. Tax amount and grand total are calculated, not stored.
--   4. View v_sale_totals is rebuilt to include tax.
--
-- RUN 005_normalize_4nf.sql FIRST. Close DoughTrack before running this.
-- Safe to run more than once. Never drops a table or deletes a row.
-- Copies the old status text into bak006_* tables before replacing it.
-- Run on doughtrack_dev first if you want to try it (change the USE line).
-- =====================================================================

USE doughtrack_db;

SET @old_safe_updates := @@SQL_SAFE_UPDATES;
SET SQL_SAFE_UPDATES = 0;

DROP PROCEDURE IF EXISTS sp_doughtrack_006;

DELIMITER $$

CREATE PROCEDURE sp_doughtrack_006()
BEGIN
    DECLARE v_db VARCHAR(64) DEFAULT DATABASE();

    -- ------------------------------------------------------------
    -- 0. Precondition: migration 005 must already be applied
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLES
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'roles')
       OR NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role_id') THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = '006: run 005_normalize_4nf.sql first, then run this script again.';
    END IF;

    -- ------------------------------------------------------------
    -- 1. Receipt / tax settings
    -- ------------------------------------------------------------
    CREATE TABLE IF NOT EXISTS app_settings (
        setting_key   VARCHAR(50)  COLLATE utf8mb4_unicode_ci NOT NULL,
        setting_value VARCHAR(255) COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT '',
        PRIMARY KEY (setting_key)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    -- INSERT IGNORE: values you already changed are never overwritten.
    INSERT IGNORE INTO app_settings (setting_key, setting_value) VALUES
        ('business_name',    'Doughtown PH'),
        ('business_address', ''),
        ('business_tin',     ''),
        ('tax_label',        'VAT'),
        ('tax_rate_percent', '12.00'),
        ('receipt_footer',   'Thank you! Please come again.');

    -- ------------------------------------------------------------
    -- 2. sales.tax_rate (rate used by that sale; old sales = 0.00)
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'tax_rate') THEN
        ALTER TABLE sales ADD COLUMN tax_rate DECIMAL(5,2) NOT NULL DEFAULT 0.00 AFTER sale_date_time;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales'
                     AND CONSTRAINT_NAME = 'chk_sales_tax_rate' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE sales ADD CONSTRAINT chk_sales_tax_rate CHECK (tax_rate >= 0 AND tax_rate <= 100);
    END IF;

    -- ------------------------------------------------------------
    -- 3. menu_items.status  ENUM -> TINYINT(1)   (1 active, 0 inactive)
    --    (A direct MODIFY would turn 'Active'/'Inactive' into 1/2, so the
    --     values are converted explicitly.)
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items'
                 AND COLUMN_NAME = 'status' AND DATA_TYPE = 'enum') THEN
        CREATE TABLE IF NOT EXISTS bak006_menu_status AS
            SELECT menu_item_id, status FROM menu_items;
        IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                       WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status_flag') THEN
            ALTER TABLE menu_items ADD COLUMN status_flag TINYINT(1) NOT NULL DEFAULT 1 AFTER image_path;
        END IF;
        UPDATE menu_items SET status_flag = IF(status = 'Active', 1, 0);
        ALTER TABLE menu_items DROP COLUMN status;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status_flag')
       AND NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status') THEN
        ALTER TABLE menu_items CHANGE COLUMN status_flag status TINYINT(1) NOT NULL DEFAULT 1;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status')
       AND NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items'
                     AND CONSTRAINT_NAME = 'chk_menu_status' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE menu_items ADD CONSTRAINT chk_menu_status CHECK (status IN (0, 1));
    END IF;

    -- ------------------------------------------------------------
    -- 4. inventory_items.status  ENUM -> TINYINT(1)
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                 AND COLUMN_NAME = 'status' AND DATA_TYPE = 'enum') THEN
        CREATE TABLE IF NOT EXISTS bak006_inventory_status AS
            SELECT inventory_item_id, status FROM inventory_items;
        IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                       WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status_flag') THEN
            ALTER TABLE inventory_items ADD COLUMN status_flag TINYINT(1) NOT NULL DEFAULT 1 AFTER unit_cost;
        END IF;
        UPDATE inventory_items SET status_flag = IF(status = 'Active', 1, 0);
        ALTER TABLE inventory_items DROP COLUMN status;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status_flag')
       AND NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status') THEN
        ALTER TABLE inventory_items CHANGE COLUMN status_flag status TINYINT(1) NOT NULL DEFAULT 1;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status')
       AND NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                     AND CONSTRAINT_NAME = 'chk_inv_status' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE inventory_items ADD CONSTRAINT chk_inv_status CHECK (status IN (0, 1));
    END IF;
END$$

DELIMITER ;

CALL sp_doughtrack_006();
DROP PROCEDURE IF EXISTS sp_doughtrack_006;

-- ---------------------------------------------------------------------
-- Reporting view, now with tax. Tax is added on top of the item prices:
--   subtotal     = sum of quantity * unit_price
--   tax_amount   = ROUND(subtotal * tax_rate / 100, 2)
--   total_amount = subtotal + tax_amount
-- The application does not depend on this view; it is for Workbench queries.
-- ---------------------------------------------------------------------
CREATE OR REPLACE SQL SECURITY INVOKER VIEW v_sale_totals AS
    SELECT s.sale_id,
           s.sale_date_time,
           s.user_id,
           s.tax_rate,
           COALESCE(SUM(si.quantity * si.unit_price), 0) AS subtotal,
           ROUND(COALESCE(SUM(si.quantity * si.unit_price), 0) * s.tax_rate / 100, 2) AS tax_amount,
           COALESCE(SUM(si.quantity * si.unit_price), 0)
             + ROUND(COALESCE(SUM(si.quantity * si.unit_price), 0) * s.tax_rate / 100, 2) AS total_amount,
           COALESCE(SUM(si.cogs_amount), 0) AS cogs_amount
    FROM sales s
    LEFT JOIN sale_items si ON si.sale_id = s.sale_id
    GROUP BY s.sale_id, s.sale_date_time, s.user_id, s.tax_rate;

SET SQL_SAFE_UPDATES = @old_safe_updates;

-- Quick result. Expected:  status columns = 2 tinyint, app_settings = 6, tax_rate = 1.
SELECT 'menu_items.status is tinyint (expect 1)' AS check_name, COUNT(*) AS found
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'menu_items' AND COLUMN_NAME IN ('status', 'status_id') AND DATA_TYPE = 'tinyint'
UNION ALL SELECT 'inventory_items.status is tinyint (expect 1)', COUNT(*)
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME IN ('status', 'status_id') AND DATA_TYPE = 'tinyint'
UNION ALL SELECT 'app_settings rows (expect 6 or more)', COUNT(*) FROM app_settings
UNION ALL SELECT 'sales.tax_rate column (expect 1)', COUNT(*)
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'tax_rate'
UNION ALL SELECT 'menu items', COUNT(*) FROM menu_items;
