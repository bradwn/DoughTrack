-- Optional starter catalog for a fresh DoughTrack demo database.
-- Run AFTER migrations 001-003, 005_normalize_4nf.sql, 006_status_flag_tax_receipts.sql and 007_statuses_table.sql
-- (it uses the 4NF tables units, menu_categories, inventory_categories, and status_id 1 = Active). It only inserts missing records;
-- it does not overwrite or delete existing menu or inventory data.
-- If appsettings.json points to another database, change the USE line first.

USE doughtrack_db;

INSERT IGNORE INTO units (unit_code) VALUES ('g'), ('ml'), ('pcs');

INSERT IGNORE INTO menu_categories (category_name) VALUES
('Coffee'),('Blended Drinks'),('Non-Coffee'),('Pastries'),('Desserts'),('Meals');

INSERT IGNORE INTO inventory_items
(item_name, inventory_category_id, quantity, unit_id, reorder_point, unit_cost, status_id)
SELECT s.item_name, ic.inventory_category_id, s.qty, u.unit_id, s.reorder_point, s.unit_cost, 1
FROM (
  SELECT 'Espresso Coffee Beans' item_name, 'Ingredients' category_name, 5000 qty, 'g' unit_code, 1000 reorder_point, 0.85 unit_cost UNION ALL
  SELECT 'Fresh Milk' item_name, 'Ingredients' category_name, 10000 qty, 'ml' unit_code, 2000 reorder_point, 0.075 unit_cost UNION ALL
  SELECT 'Caramel Syrup' item_name, 'Ingredients' category_name, 2000 qty, 'ml' unit_code, 400 reorder_point, 0.22 unit_cost UNION ALL
  SELECT 'Chocolate Syrup' item_name, 'Ingredients' category_name, 2000 qty, 'ml' unit_code, 400 reorder_point, 0.20 unit_cost UNION ALL
  SELECT 'Matcha Powder' item_name, 'Ingredients' category_name, 1000 qty, 'g' unit_code, 200 reorder_point, 1.10 unit_cost UNION ALL
  SELECT 'Black Tea Leaves' item_name, 'Ingredients' category_name, 1000 qty, 'g' unit_code, 200 reorder_point, 0.45 unit_cost UNION ALL
  SELECT 'Lemons' item_name, 'Ingredients' category_name, 100 qty, 'pcs' unit_code, 20 reorder_point, 8.00 unit_cost UNION ALL
  SELECT 'All-purpose Flour' item_name, 'Ingredients' category_name, 5000 qty, 'g' unit_code, 1000 reorder_point, 0.055 unit_cost UNION ALL
  SELECT 'Butter' item_name, 'Ingredients' category_name, 2000 qty, 'g' unit_code, 400 reorder_point, 0.32 unit_cost UNION ALL
  SELECT 'Sugar' item_name, 'Ingredients' category_name, 3000 qty, 'g' unit_code, 600 reorder_point, 0.075 unit_cost UNION ALL
  SELECT 'Blueberries' item_name, 'Ingredients' category_name, 1000 qty, 'g' unit_code, 200 reorder_point, 0.55 unit_cost UNION ALL
  SELECT 'Cocoa Powder' item_name, 'Ingredients' category_name, 1000 qty, 'g' unit_code, 200 reorder_point, 0.38 unit_cost UNION ALL
  SELECT 'Eggs' item_name, 'Ingredients' category_name, 120 qty, 'pcs' unit_code, 24 reorder_point, 8.50 unit_cost UNION ALL
  SELECT 'Sandwich Bread' item_name, 'Ingredients' category_name, 80 qty, 'pcs' unit_code, 20 reorder_point, 4.00 unit_cost UNION ALL
  SELECT 'Chicken Breast' item_name, 'Ingredients' category_name, 3000 qty, 'g' unit_code, 600 reorder_point, 0.28 unit_cost UNION ALL
  SELECT 'Lettuce' item_name, 'Ingredients' category_name, 1000 qty, 'g' unit_code, 200 reorder_point, 0.18 unit_cost UNION ALL
  SELECT 'Paper Cups' item_name, 'Supplies' category_name, 300 qty, 'pcs' unit_code, 60 reorder_point, 2.50 unit_cost UNION ALL
  SELECT 'Cup Lids' item_name, 'Supplies' category_name, 300 qty, 'pcs' unit_code, 60 reorder_point, 1.00 unit_cost UNION ALL
  SELECT 'Drinking Straws' item_name, 'Supplies' category_name, 300 qty, 'pcs' unit_code, 60 reorder_point, 0.35 unit_cost UNION ALL
  SELECT 'Paper Napkins' item_name, 'Supplies' category_name, 500 qty, 'pcs' unit_code, 100 reorder_point, 0.12 unit_cost
) s
JOIN inventory_categories ic ON ic.category_name = s.category_name
JOIN units u ON u.unit_code = s.unit_code;

INSERT IGNORE INTO menu_items (menu_item_name, menu_category_id, selling_price, image_path, status_id)
SELECT s.menu_item_name, mc.menu_category_id, s.selling_price, s.image_path, 1
FROM (
  SELECT 'Iced Americano' menu_item_name, 'Coffee' category_name, 95.00 selling_price, 'MenuImages/iced_coffee.png' image_path UNION ALL
  SELECT 'Cafe Latte' menu_item_name, 'Coffee' category_name, 120.00 selling_price, 'MenuImages/cafe_latte.png' image_path UNION ALL
  SELECT 'Caramel Macchiato' menu_item_name, 'Coffee' category_name, 145.00 selling_price, 'MenuImages/caramel_macchiato.png' image_path UNION ALL
  SELECT 'Chocolate Frappe' menu_item_name, 'Blended Drinks' category_name, 150.00 selling_price, 'MenuImages/chocolate_frappe.png' image_path UNION ALL
  SELECT 'Matcha Latte' menu_item_name, 'Non-Coffee' category_name, 135.00 selling_price, 'MenuImages/matcha_latte.png' image_path UNION ALL
  SELECT 'Lemon Iced Tea' menu_item_name, 'Non-Coffee' category_name, 85.00 selling_price, 'MenuImages/lemon_tea.png' image_path UNION ALL
  SELECT 'Butter Croissant' menu_item_name, 'Pastries' category_name, 85.00 selling_price, 'MenuImages/croissant.png' image_path UNION ALL
  SELECT 'Blueberry Muffin' menu_item_name, 'Pastries' category_name, 75.00 selling_price, 'MenuImages/blueberry_muffin.png' image_path UNION ALL
  SELECT 'Chocolate Cake Slice' menu_item_name, 'Desserts' category_name, 125.00 selling_price, 'MenuImages/chocolate_cake.png' image_path UNION ALL
  SELECT 'Chicken Club Sandwich' menu_item_name, 'Meals' category_name, 165.00 selling_price, 'MenuImages/club_sandwich.png' image_path
) s
JOIN menu_categories mc ON mc.category_name = s.category_name;

-- Recipes are inserted only when that menu-item/inventory-item pair is not already present.
INSERT IGNORE INTO menu_item_ingredients (menu_item_id, inventory_item_id, quantity_required, unit_id)
SELECT m.menu_item_id, i.inventory_item_id, r.qty, u.unit_id
FROM (
  SELECT 'Iced Americano' menu_name, 'Espresso Coffee Beans' item_name, 18.000 qty, 'g' unit UNION ALL
  SELECT 'Iced Americano','Paper Cups',1,'pcs' UNION ALL SELECT 'Iced Americano','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Cafe Latte','Espresso Coffee Beans',18,'g' UNION ALL SELECT 'Cafe Latte','Fresh Milk',180,'ml' UNION ALL
  SELECT 'Cafe Latte','Paper Cups',1,'pcs' UNION ALL SELECT 'Cafe Latte','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Caramel Macchiato','Espresso Coffee Beans',18,'g' UNION ALL SELECT 'Caramel Macchiato','Fresh Milk',180,'ml' UNION ALL
  SELECT 'Caramel Macchiato','Caramel Syrup',20,'ml' UNION ALL SELECT 'Caramel Macchiato','Paper Cups',1,'pcs' UNION ALL
  SELECT 'Caramel Macchiato','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Chocolate Frappe','Fresh Milk',180,'ml' UNION ALL SELECT 'Chocolate Frappe','Chocolate Syrup',30,'ml' UNION ALL
  SELECT 'Chocolate Frappe','Paper Cups',1,'pcs' UNION ALL SELECT 'Chocolate Frappe','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Chocolate Frappe','Drinking Straws',1,'pcs' UNION ALL
  SELECT 'Matcha Latte','Matcha Powder',5,'g' UNION ALL SELECT 'Matcha Latte','Fresh Milk',180,'ml' UNION ALL
  SELECT 'Matcha Latte','Paper Cups',1,'pcs' UNION ALL SELECT 'Matcha Latte','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Lemon Iced Tea','Black Tea Leaves',4,'g' UNION ALL SELECT 'Lemon Iced Tea','Lemons',1,'pcs' UNION ALL
  SELECT 'Lemon Iced Tea','Paper Cups',1,'pcs' UNION ALL SELECT 'Lemon Iced Tea','Cup Lids',1,'pcs' UNION ALL
  SELECT 'Butter Croissant','All-purpose Flour',80,'g' UNION ALL SELECT 'Butter Croissant','Butter',30,'g' UNION ALL
  SELECT 'Butter Croissant','Sugar',8,'g' UNION ALL
  SELECT 'Blueberry Muffin','All-purpose Flour',70,'g' UNION ALL SELECT 'Blueberry Muffin','Blueberries',30,'g' UNION ALL
  SELECT 'Blueberry Muffin','Eggs',1,'pcs' UNION ALL SELECT 'Blueberry Muffin','Sugar',20,'g' UNION ALL
  SELECT 'Chocolate Cake Slice','All-purpose Flour',80,'g' UNION ALL SELECT 'Chocolate Cake Slice','Cocoa Powder',15,'g' UNION ALL
  SELECT 'Chocolate Cake Slice','Sugar',40,'g' UNION ALL SELECT 'Chocolate Cake Slice','Eggs',1,'pcs' UNION ALL
  SELECT 'Chicken Club Sandwich','Sandwich Bread',2,'pcs' UNION ALL SELECT 'Chicken Club Sandwich','Chicken Breast',80,'g' UNION ALL
  SELECT 'Chicken Club Sandwich','Lettuce',20,'g' UNION ALL SELECT 'Chicken Club Sandwich','Paper Napkins',1,'pcs'
) r
JOIN menu_items m ON m.menu_item_name = r.menu_name
JOIN inventory_items i ON i.item_name = r.item_name
JOIN units u ON u.unit_code = r.unit;

SELECT 'Starter cafe catalog ready' AS result,
       (SELECT COUNT(*) FROM menu_items WHERE menu_item_name IN ('Iced Americano','Cafe Latte','Caramel Macchiato','Chocolate Frappe','Matcha Latte','Lemon Iced Tea','Butter Croissant','Blueberry Muffin','Chocolate Cake Slice','Chicken Club Sandwich')) AS menu_items,
       (SELECT COUNT(*) FROM inventory_items WHERE item_name IN ('Espresso Coffee Beans','Fresh Milk','Caramel Syrup','Chocolate Syrup','Matcha Powder','Black Tea Leaves','Lemons','All-purpose Flour','Butter','Sugar','Blueberries','Cocoa Powder','Eggs','Sandwich Bread','Chicken Breast','Lettuce','Paper Cups','Cup Lids','Drinking Straws','Paper Napkins')) AS inventory_items;
