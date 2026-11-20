-- Optional starter catalog for a fresh DoughTrack demo database.
-- Run after migrations 001-003. This script only inserts missing records;
-- it does not overwrite or delete existing menu or inventory data.
-- If appsettings.json points to another database, change the USE line first.

USE doughtrack_db;

INSERT IGNORE INTO inventory_items
(item_name, category, quantity, unit, reorder_point, unit_cost, status) VALUES
('Espresso Coffee Beans','Ingredients',5000,'g',1000,0.85,'Active'),
('Fresh Milk','Ingredients',10000,'ml',2000,0.075,'Active'),
('Caramel Syrup','Ingredients',2000,'ml',400,0.22,'Active'),
('Chocolate Syrup','Ingredients',2000,'ml',400,0.20,'Active'),
('Matcha Powder','Ingredients',1000,'g',200,1.10,'Active'),
('Black Tea Leaves','Ingredients',1000,'g',200,0.45,'Active'),
('Lemons','Ingredients',100,'pcs',20,8.00,'Active'),
('All-purpose Flour','Ingredients',5000,'g',1000,0.055,'Active'),
('Butter','Ingredients',2000,'g',400,0.32,'Active'),
('Sugar','Ingredients',3000,'g',600,0.075,'Active'),
('Blueberries','Ingredients',1000,'g',200,0.55,'Active'),
('Cocoa Powder','Ingredients',1000,'g',200,0.38,'Active'),
('Eggs','Ingredients',120,'pcs',24,8.50,'Active'),
('Sandwich Bread','Ingredients',80,'pcs',20,4.00,'Active'),
('Chicken Breast','Ingredients',3000,'g',600,0.28,'Active'),
('Lettuce','Ingredients',1000,'g',200,0.18,'Active'),
('Paper Cups','Supplies',300,'pcs',60,2.50,'Active'),
('Cup Lids','Supplies',300,'pcs',60,1.00,'Active'),
('Drinking Straws','Supplies',300,'pcs',60,0.35,'Active'),
('Paper Napkins','Supplies',500,'pcs',100,0.12,'Active');

INSERT IGNORE INTO menu_items (menu_item_name, category, selling_price, image_path, status) VALUES
('Iced Americano','Coffee',95.00,'MenuImages/iced_coffee.png','Active'),
('Cafe Latte','Coffee',120.00,'MenuImages/cafe_latte.png','Active'),
('Caramel Macchiato','Coffee',145.00,'MenuImages/caramel_macchiato.png','Active'),
('Chocolate Frappe','Blended Drinks',150.00,'MenuImages/chocolate_frappe.png','Active'),
('Matcha Latte','Non-Coffee',135.00,'MenuImages/matcha_latte.png','Active'),
('Lemon Iced Tea','Non-Coffee',85.00,'MenuImages/lemon_tea.png','Active'),
('Butter Croissant','Pastries',85.00,'MenuImages/croissant.png','Active'),
('Blueberry Muffin','Pastries',75.00,'MenuImages/blueberry_muffin.png','Active'),
('Chocolate Cake Slice','Desserts',125.00,'MenuImages/chocolate_cake.png','Active'),
('Chicken Club Sandwich','Meals',165.00,'MenuImages/club_sandwich.png','Active');

-- Recipes are inserted only when that menu-item/inventory-item pair is not already present.
INSERT IGNORE INTO menu_item_ingredients (menu_item_id, inventory_item_id, quantity_required, unit)
SELECT m.menu_item_id, i.inventory_item_id, r.qty, r.unit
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
JOIN inventory_items i ON i.item_name = r.item_name;

SELECT 'Starter cafe catalog ready' AS result,
       (SELECT COUNT(*) FROM menu_items WHERE menu_item_name IN ('Iced Americano','Cafe Latte','Caramel Macchiato','Chocolate Frappe','Matcha Latte','Lemon Iced Tea','Butter Croissant','Blueberry Muffin','Chocolate Cake Slice','Chicken Club Sandwich')) AS menu_items,
       (SELECT COUNT(*) FROM inventory_items WHERE item_name IN ('Espresso Coffee Beans','Fresh Milk','Caramel Syrup','Chocolate Syrup','Matcha Powder','Black Tea Leaves','Lemons','All-purpose Flour','Butter','Sugar','Blueberries','Cocoa Powder','Eggs','Sandwich Bread','Chicken Breast','Lettuce','Paper Cups','Cup Lids','Drinking Straws','Paper Napkins')) AS inventory_items;
