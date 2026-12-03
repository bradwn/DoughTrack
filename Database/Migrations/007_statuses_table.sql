-- =====================================================================
-- 007_statuses_table.sql
--
-- Moves "Active / Inactive" into its own lookup table:
--     statuses ( status_id, status_name )   1 = Active, 0 = Inactive
-- menu_items.status and inventory_items.status become status_id, a foreign
-- key to statuses. The values stay the same (1 and 0), so no data changes.
--
-- RUN 005 and 006 FIRST. Close DoughTrack before running this.
-- Safe to run more than once. Never drops a table or deletes a row.
-- Run on doughtrack_dev first if you want to try it (change the USE line).
-- =====================================================================

USE doughtrack_db;

DROP PROCEDURE IF EXISTS sp_doughtrack_007;

DELIMITER $$

CREATE PROCEDURE sp_doughtrack_007()
BEGIN
    DECLARE v_db VARCHAR(64) DEFAULT DATABASE();

    -- Precondition: 005 and 006 already applied
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLES
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'app_settings')
       OR NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'sales' AND COLUMN_NAME = 'tax_rate') THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = '007: run 005_normalize_4nf.sql and 006_status_flag_tax_receipts.sql first.';
    END IF;

    -- The lookup table (ids 1 and 0 are fixed, not auto-numbered)
    CREATE TABLE IF NOT EXISTS statuses (
        status_id   TINYINT(1) NOT NULL,
        status_name VARCHAR(20) COLLATE utf8mb4_unicode_ci NOT NULL,
        PRIMARY KEY (status_id),
        UNIQUE KEY uq_statuses_name (status_name)
    ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

    INSERT IGNORE INTO statuses (status_id, status_name) VALUES (1, 'Active'), (0, 'Inactive');

    -- ------------------------------------------------------------
    -- menu_items.status -> status_id (+ foreign key)
    -- The old CHECK (status IN (0,1)) is replaced by the foreign key.
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items'
                 AND CONSTRAINT_NAME = 'chk_menu_status' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE menu_items DROP CHECK chk_menu_status;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status')
       AND NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status_id') THEN
        ALTER TABLE menu_items CHANGE COLUMN status status_id TINYINT(1) NOT NULL DEFAULT 1;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'menu_items'
                     AND CONSTRAINT_NAME = 'fk_menu_items_status' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE menu_items ADD CONSTRAINT fk_menu_items_status
            FOREIGN KEY (status_id) REFERENCES statuses (status_id);
    END IF;

    -- ------------------------------------------------------------
    -- inventory_items.status -> status_id (+ foreign key)
    -- ------------------------------------------------------------
    IF EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                 AND CONSTRAINT_NAME = 'chk_inv_status' AND CONSTRAINT_TYPE = 'CHECK') THEN
        ALTER TABLE inventory_items DROP CHECK chk_inv_status;
    END IF;
    IF EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status')
       AND NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
               WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status_id') THEN
        ALTER TABLE inventory_items CHANGE COLUMN status status_id TINYINT(1) NOT NULL DEFAULT 1;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM information_schema.TABLE_CONSTRAINTS
                   WHERE TABLE_SCHEMA = v_db AND TABLE_NAME = 'inventory_items'
                     AND CONSTRAINT_NAME = 'fk_inventory_items_status' AND CONSTRAINT_TYPE = 'FOREIGN KEY') THEN
        ALTER TABLE inventory_items ADD CONSTRAINT fk_inventory_items_status
            FOREIGN KEY (status_id) REFERENCES statuses (status_id);
    END IF;
END$$

DELIMITER ;

CALL sp_doughtrack_007();
DROP PROCEDURE IF EXISTS sp_doughtrack_007;

-- Quick result. Expected: statuses = 2, menu_items.status_id = 1, inventory_items.status_id = 1,
-- and the old "status" columns = 0.
SELECT 'statuses rows (expect 2)' AS check_name, COUNT(*) AS found FROM statuses
UNION ALL SELECT 'menu_items.status_id (expect 1)', COUNT(*)
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'menu_items' AND COLUMN_NAME = 'status_id'
UNION ALL SELECT 'inventory_items.status_id (expect 1)', COUNT(*)
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'inventory_items' AND COLUMN_NAME = 'status_id'
UNION ALL SELECT 'old status columns (expect 0)', COUNT(*)
  FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND COLUMN_NAME = 'status' AND TABLE_NAME IN ('menu_items', 'inventory_items')
UNION ALL SELECT 'active menu items', COUNT(*) FROM menu_items WHERE status_id = 1
UNION ALL SELECT 'inactive menu items', COUNT(*) FROM menu_items WHERE status_id = 0;
