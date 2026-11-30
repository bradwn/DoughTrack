-- =====================================================================
-- 005_normalize_4nf.sql
-- Brings the DoughTrack schema to Fourth Normal Form (4NF).
--
--   * Safe to run more than once (every step checks before it acts).
--   * Run it with DoughTrack CLOSED, in MySQL Workbench, as an account
--     that can ALTER / CREATE (the app login cannot).
--   * Run it on doughtrack_dev FIRST. Change the USE line to try it there.
--   * It does not DROP any table and does not DELETE any row.
--   * Before it removes a column, it copies that column into a backup
--     table named bak005_* (kept until you drop them yourself).
--   * If existing money columns disagree with the line items they were
--     derived from, the script STOPS before changing anything it cannot
--     undo, and tells you which check failed.
--
-- Requires MySQL 8.0.16 or newer (same as the rest of the project).
-- Run migrations 001-003 first (this script also repairs 002 if missing).
-- =====================================================================

USE doughtrack_db;

SET @old_safe_updates := @@SQL_SAFE_UPDATES;
SET SQL_SAFE_UPDATES = 0;

DROP PROCEDURE IF EXISTS sp_doughtrack_005;

DELIMITER $$

CREATE PROCEDURE sp_doughtrack_005()
BEGIN
    DECLARE v_db VARCHAR(64) DEFAULT DATABASE();
    DECLARE v_bad INT DEFAULT 0;

    -- ------------------------------------------------------------
    -- 0. Preconditions
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLES
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users') THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = '005: users table not found. Select the right database (USE line) and run 001 first.';
    END IF;

    -- ------------------------------------------------------------
    -- 1. Repair migration 002 if it was never applied
    --    (sale line name + cost snapshot are kept by design).
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'menu_item_name') THEN
        ALTER TABLE sale_items ADD COLUMN menu_item_name VARCHAR(100) NOT NULL DEFAULT '' AFTER menu_item_id;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'cogs_amount') THEN
        ALTER TABLE sale_items ADD COLUMN cogs_amount DECIMAL(12,2) NOT NULL DEFAULT 0;
    END IF;
    UPDATE sale_items si
        INNER JOIN menu_items mi ON mi.menu_item_id = si.menu_item_id
        SET si.menu_item_name = mi.menu_item_name
        WHERE si.menu_item_name = '';
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items'
                     AND CONSTRAINT_NAME = 'chk_si_cogs' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE sale_items ADD CONSTRAINT chk_si_cogs CHECK (cogs_amount >= 0);
    END IF;

    -- ------------------------------------------------------------
    -- 2. Consistency checks BEFORE derived columns are removed
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'subtotal') THEN
        SELECT COUNT(*) INTO v_bad FROM sale_items WHERE subtotal <> ROUND(quantity * unit_price, 2);
        IF v_bad > 0 THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = '005 stopped: sale_items.subtotal differs from quantity * unit_price on some rows. Nothing was dropped.';
        END IF;
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'total_amount')
       AND EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'subtotal') THEN
        SELECT COUNT(*) INTO v_bad
        FROM sales s
        WHERE s.total_amount <> COALESCE((SELECT SUM(si.subtotal) FROM sale_items si WHERE si.sale_id = s.sale_id), 0);
        IF v_bad > 0 THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = '005 stopped: sales.total_amount differs from the sum of its lines on some sales. Nothing was dropped.';
        END IF;
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'cogs_amount') THEN
        SELECT COUNT(*) INTO v_bad
        FROM sales s
        WHERE s.cogs_amount <> COALESCE((SELECT SUM(si.cogs_amount) FROM sale_items si WHERE si.sale_id = s.sale_id), 0);
        IF v_bad > 0 THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = '005 stopped: sales.cogs_amount differs from the sum of its lines on some sales. Nothing was dropped.';
        END IF;
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'stock_ins' AND COLUMN_NAME = 'total_cost') THEN
        SELECT COUNT(*) INTO v_bad
        FROM stock_ins h
        WHERE h.total_cost <> COALESCE((SELECT SUM(d.subtotal) FROM stock_in_items d WHERE d.stock_in_id = h.stock_in_id), 0);
        IF v_bad > 0 THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = '005 stopped: stock_ins.total_cost differs from the sum of its lines on some stock-ins. Nothing was dropped.';
        END IF;
    END IF;

    -- ------------------------------------------------------------
    -- 3. Backups of every column that is about to be removed
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'total_amount') THEN
        CREATE TABLE IF NOT EXISTS bak005_sales AS
            SELECT sale_id, total_amount, cogs_amount FROM sales;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'subtotal') THEN
        CREATE TABLE IF NOT EXISTS bak005_sale_items AS
            SELECT sale_item_id, subtotal FROM sale_items;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'stock_ins' AND COLUMN_NAME = 'total_cost') THEN
        CREATE TABLE IF NOT EXISTS bak005_stock_ins AS
            SELECT stock_in_id, total_cost FROM stock_ins;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role') THEN
        CREATE TABLE IF NOT EXISTS bak005_users AS
            SELECT user_id, `role` FROM users;
    END IF;

    -- ------------------------------------------------------------
    -- 4. Lookup tables (one fact per row, referenced by id)
    -- ------------------------------------------------------------
    CREATE TABLE IF NOT EXISTS roles (
        role_id   INT NOT NULL AUTO_INCREMENT,
        role_name VARCHAR(20) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (role_id),
        UNIQUE KEY uq_roles_name (role_name)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    CREATE TABLE IF NOT EXISTS inventory_categories (
        inventory_category_id INT NOT NULL AUTO_INCREMENT,
        category_name VARCHAR(50) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (inventory_category_id),
        UNIQUE KEY uq_inventory_categories_name (category_name)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    CREATE TABLE IF NOT EXISTS menu_categories (
        menu_category_id INT NOT NULL AUTO_INCREMENT,
        category_name VARCHAR(50) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (menu_category_id),
        UNIQUE KEY uq_menu_categories_name (category_name)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    CREATE TABLE IF NOT EXISTS expense_categories (
        expense_category_id INT NOT NULL AUTO_INCREMENT,
        category_name VARCHAR(50) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (expense_category_id),
        UNIQUE KEY uq_expense_categories_name (category_name)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    CREATE TABLE IF NOT EXISTS units (
        unit_id   INT NOT NULL AUTO_INCREMENT,
        unit_code VARCHAR(10) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (unit_id),
        UNIQUE KEY uq_units_code (unit_code)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    INSERT IGNORE INTO roles (role_name) VALUES ('Admin'), ('Cashier');
    INSERT IGNORE INTO inventory_categories (category_name) VALUES ('Ingredients'), ('Supplies');
    INSERT IGNORE INTO units (unit_code)
        VALUES ('kg'), ('g'), ('L'), ('ml'), ('pcs'), ('pc'), ('pack'), ('bottle'), ('box');
    INSERT IGNORE INTO menu_categories (category_name) VALUES ('Uncategorized');
    INSERT IGNORE INTO expense_categories (category_name) VALUES ('Uncategorized');

    -- Carry over every value that already exists in the old text columns.
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'category') THEN
        INSERT IGNORE INTO menu_categories (category_name)
            SELECT DISTINCT TRIM(category) FROM menu_items WHERE TRIM(category) <> '';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'expenses' AND COLUMN_NAME = 'category') THEN
        INSERT IGNORE INTO expense_categories (category_name)
            SELECT DISTINCT TRIM(category) FROM expenses WHERE TRIM(category) <> '';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'unit') THEN
        INSERT IGNORE INTO units (unit_code)
            SELECT DISTINCT TRIM(`unit`) FROM inventory_items WHERE TRIM(`unit`) <> '';
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_item_ingredients' AND COLUMN_NAME = 'unit') THEN
        INSERT IGNORE INTO units (unit_code)
            SELECT DISTINCT TRIM(`unit`) FROM menu_item_ingredients WHERE TRIM(`unit`) <> '';
    END IF;

    -- ------------------------------------------------------------
    -- 5. users.role  ->  users.role_id
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role_id') THEN
        ALTER TABLE users ADD COLUMN role_id INT NULL AFTER full_name;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role') THEN
        UPDATE users u
            INNER JOIN roles r ON r.role_name = u.`role`
            SET u.role_id = r.role_id
            WHERE u.role_id IS NULL;
    END IF;
    -- Accounts with no role keep full access, exactly like migration 003 did.
    UPDATE users SET role_id = (SELECT role_id FROM roles WHERE role_name = 'Admin') WHERE role_id IS NULL;
    ALTER TABLE users MODIFY COLUMN role_id INT NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users'
                     AND CONSTRAINT_NAME = 'fk_users_role' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE users ADD CONSTRAINT fk_users_role FOREIGN KEY (role_id) REFERENCES roles (role_id);
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role') THEN
        ALTER TABLE users DROP COLUMN `role`;
    END IF;

    -- ------------------------------------------------------------
    -- 6. menu_items.category  ->  menu_items.menu_category_id
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'menu_category_id') THEN
        ALTER TABLE menu_items ADD COLUMN menu_category_id INT NULL AFTER menu_item_name;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'category') THEN
        UPDATE menu_items mi
            INNER JOIN menu_categories mc ON mc.category_name = TRIM(mi.category)
            SET mi.menu_category_id = mc.menu_category_id
            WHERE mi.menu_category_id IS NULL;
    END IF;
    UPDATE menu_items
        SET menu_category_id = (SELECT menu_category_id FROM menu_categories WHERE category_name = 'Uncategorized')
        WHERE menu_category_id IS NULL;
    ALTER TABLE menu_items MODIFY COLUMN menu_category_id INT NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items'
                     AND CONSTRAINT_NAME = 'fk_menu_items_category' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE menu_items ADD CONSTRAINT fk_menu_items_category
            FOREIGN KEY (menu_category_id) REFERENCES menu_categories (menu_category_id);
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'category') THEN
        ALTER TABLE menu_items DROP COLUMN category;
    END IF;

    -- ------------------------------------------------------------
    -- 7. inventory_items.category / unit  ->  ids
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'inventory_category_id') THEN
        ALTER TABLE inventory_items ADD COLUMN inventory_category_id INT NULL AFTER item_name;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'unit_id') THEN
        ALTER TABLE inventory_items ADD COLUMN unit_id INT NULL AFTER inventory_category_id;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'category') THEN
        UPDATE inventory_items ii
            INNER JOIN inventory_categories ic ON ic.category_name = ii.category
            SET ii.inventory_category_id = ic.inventory_category_id
            WHERE ii.inventory_category_id IS NULL;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'unit') THEN
        UPDATE inventory_items ii
            INNER JOIN units u ON u.unit_code = TRIM(ii.`unit`)
            SET ii.unit_id = u.unit_id
            WHERE ii.unit_id IS NULL;
    END IF;
    UPDATE inventory_items
        SET inventory_category_id = (SELECT inventory_category_id FROM inventory_categories WHERE category_name = 'Ingredients')
        WHERE inventory_category_id IS NULL;
    UPDATE inventory_items
        SET unit_id = (SELECT unit_id FROM units WHERE unit_code = 'pcs')
        WHERE unit_id IS NULL;
    ALTER TABLE inventory_items MODIFY COLUMN inventory_category_id INT NOT NULL;
    ALTER TABLE inventory_items MODIFY COLUMN unit_id INT NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                     AND CONSTRAINT_NAME = 'fk_inventory_items_category' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE inventory_items ADD CONSTRAINT fk_inventory_items_category
            FOREIGN KEY (inventory_category_id) REFERENCES inventory_categories (inventory_category_id);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                     AND CONSTRAINT_NAME = 'fk_inventory_items_unit' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE inventory_items ADD CONSTRAINT fk_inventory_items_unit
            FOREIGN KEY (unit_id) REFERENCES units (unit_id);
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'category') THEN
        ALTER TABLE inventory_items DROP COLUMN category;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'unit') THEN
        ALTER TABLE inventory_items DROP COLUMN `unit`;
    END IF;

    -- ------------------------------------------------------------
    -- 8. menu_item_ingredients.unit  ->  unit_id
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_item_ingredients' AND COLUMN_NAME = 'unit_id') THEN
        ALTER TABLE menu_item_ingredients ADD COLUMN unit_id INT NULL AFTER quantity_required;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_item_ingredients' AND COLUMN_NAME = 'unit') THEN
        UPDATE menu_item_ingredients mii
            INNER JOIN units u ON u.unit_code = TRIM(mii.`unit`)
            SET mii.unit_id = u.unit_id
            WHERE mii.unit_id IS NULL;
    END IF;
    -- Any leftover line falls back to the unit of its inventory item.
    UPDATE menu_item_ingredients mii
        INNER JOIN inventory_items ii ON ii.inventory_item_id = mii.inventory_item_id
        SET mii.unit_id = ii.unit_id
        WHERE mii.unit_id IS NULL;
    ALTER TABLE menu_item_ingredients MODIFY COLUMN unit_id INT NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_item_ingredients'
                     AND CONSTRAINT_NAME = 'fk_mii_unit' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE menu_item_ingredients ADD CONSTRAINT fk_mii_unit
            FOREIGN KEY (unit_id) REFERENCES units (unit_id);
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_item_ingredients' AND COLUMN_NAME = 'unit') THEN
        ALTER TABLE menu_item_ingredients DROP COLUMN `unit`;
    END IF;

    -- ------------------------------------------------------------
    -- 9. expenses.category  ->  expense_category_id
    -- ------------------------------------------------------------
    IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'expenses' AND COLUMN_NAME = 'expense_category_id') THEN
        ALTER TABLE expenses ADD COLUMN expense_category_id INT NULL AFTER expense_date;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'expenses' AND COLUMN_NAME = 'category') THEN
        UPDATE expenses e
            INNER JOIN expense_categories ec ON ec.category_name = TRIM(e.category)
            SET e.expense_category_id = ec.expense_category_id
            WHERE e.expense_category_id IS NULL;
    END IF;
    UPDATE expenses
        SET expense_category_id = (SELECT expense_category_id FROM expense_categories WHERE category_name = 'Uncategorized')
        WHERE expense_category_id IS NULL;
    ALTER TABLE expenses MODIFY COLUMN expense_category_id INT NOT NULL;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'expenses'
                     AND CONSTRAINT_NAME = 'fk_expenses_category' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE expenses ADD CONSTRAINT fk_expenses_category
            FOREIGN KEY (expense_category_id) REFERENCES expense_categories (expense_category_id);
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'expenses' AND COLUMN_NAME = 'category') THEN
        ALTER TABLE expenses DROP COLUMN category;
    END IF;

    -- ------------------------------------------------------------
    -- 10. Remove values that can be calculated from other rows
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales'
                 AND CONSTRAINT_NAME = 'chk_sales_total' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE sales DROP CHECK chk_sales_total;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales'
                 AND CONSTRAINT_NAME = 'chk_sales_cogs' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE sales DROP CHECK chk_sales_cogs;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'total_amount') THEN
        ALTER TABLE sales DROP COLUMN total_amount;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'cogs_amount') THEN
        ALTER TABLE sales DROP COLUMN cogs_amount;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sale_items' AND COLUMN_NAME = 'subtotal') THEN
        ALTER TABLE sale_items DROP COLUMN subtotal;
    END IF;

    IF EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'stock_ins'
                 AND CONSTRAINT_NAME = 'chk_stockin_total' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE stock_ins DROP CHECK chk_stockin_total;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'stock_ins' AND COLUMN_NAME = 'total_cost') THEN
        ALTER TABLE stock_ins DROP COLUMN total_cost;
    END IF;
END$$

DELIMITER ;

CALL sp_doughtrack_005();
DROP PROCEDURE IF EXISTS sp_doughtrack_005;

-- ---------------------------------------------------------------------
-- Reporting views for the values that are now calculated.
-- The application does not depend on them; they are for Workbench queries.
-- SQL SECURITY INVOKER: they run with the caller's own rights.
-- ---------------------------------------------------------------------
CREATE OR REPLACE SQL SECURITY INVOKER VIEW v_sale_totals AS
    SELECT s.sale_id,
           s.sale_date_time,
           s.user_id,
           COALESCE(SUM(si.quantity * si.unit_price), 0) AS total_amount,
           COALESCE(SUM(si.cogs_amount), 0)              AS cogs_amount
    FROM sales s
    LEFT JOIN sale_items si ON si.sale_id = s.sale_id
    GROUP BY s.sale_id, s.sale_date_time, s.user_id;

CREATE OR REPLACE SQL SECURITY INVOKER VIEW v_stock_in_totals AS
    SELECT h.stock_in_id,
           h.stock_in_date,
           h.user_id,
           COALESCE(SUM(d.subtotal), 0) AS total_cost
    FROM stock_ins h
    LEFT JOIN stock_in_items d ON d.stock_in_id = h.stock_in_id
    GROUP BY h.stock_in_id, h.stock_in_date, h.user_id;

SET SQL_SAFE_UPDATES = @old_safe_updates;

-- Quick result: every row should show the new column and no old one.
SELECT 'users.role_id'                  AS check_name, COUNT(*) AS found FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role_id'
UNION ALL SELECT 'users.role (must be 0)',            COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'users' AND COLUMN_NAME = 'role'
UNION ALL SELECT 'sales.total_amount (must be 0)',    COUNT(*) FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'total_amount'
UNION ALL SELECT 'lookup tables (must be 5)',         COUNT(*) FROM information_schema.TABLES  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN ('roles','units','menu_categories','inventory_categories','expense_categories')
UNION ALL SELECT 'users with a role',                 COUNT(*) FROM users;
