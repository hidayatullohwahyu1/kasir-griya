-- Schema.sql  (migrasi versi 1)
-- Catatan: PRAGMA (WAL, foreign_keys, dll.) diatur di Database.cs, bukan di sini.

CREATE TABLE users (
  id INTEGER PRIMARY KEY,
  name TEXT NOT NULL,
  role TEXT NOT NULL CHECK (role IN ('PEMILIK','KASIR')),
  pin_hash TEXT NOT NULL,
  is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE settings (
  key TEXT PRIMARY KEY,
  value TEXT
);

CREATE TABLE categories (
  id INTEGER PRIMARY KEY,
  name TEXT NOT NULL UNIQUE
);

CREATE TABLE products (
  id INTEGER PRIMARY KEY,
  sku TEXT NOT NULL UNIQUE,
  barcode TEXT,
  name TEXT NOT NULL,
  category_id INTEGER REFERENCES categories(id),
  base_unit TEXT NOT NULL,
  sell_price INTEGER NOT NULL DEFAULT 0,
  avg_cost INTEGER NOT NULL DEFAULT 0,
  stock INTEGER NOT NULL DEFAULT 0,
  min_stock INTEGER NOT NULL DEFAULT 0,
  is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE product_units (
  id INTEGER PRIMARY KEY,
  product_id INTEGER NOT NULL REFERENCES products(id),
  unit_name TEXT NOT NULL,
  qty_in_base INTEGER NOT NULL CHECK (qty_in_base > 0),
  sell_price INTEGER NOT NULL,
  UNIQUE (product_id, unit_name)
);

CREATE TABLE services (
  id INTEGER PRIMARY KEY,
  code TEXT NOT NULL UNIQUE,
  name TEXT NOT NULL,
  is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE service_variants (
  id INTEGER PRIMARY KEY,
  service_id INTEGER NOT NULL REFERENCES services(id),
  name TEXT NOT NULL,
  unit TEXT NOT NULL,
  material_product_id INTEGER REFERENCES products(id),
  material_qty INTEGER NOT NULL DEFAULT 0,
  unit_cost INTEGER NOT NULL DEFAULT 0,
  is_quick INTEGER NOT NULL DEFAULT 0,
  is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE service_price_tiers (
  id INTEGER PRIMARY KEY,
  variant_id INTEGER NOT NULL REFERENCES service_variants(id),
  min_qty INTEGER NOT NULL CHECK (min_qty >= 1),
  price INTEGER NOT NULL,
  UNIQUE (variant_id, min_qty)
);

CREATE TABLE customers (
  id INTEGER PRIMARY KEY,
  name TEXT NOT NULL,
  phone TEXT,
  address TEXT,
  is_active INTEGER NOT NULL DEFAULT 1
);

CREATE TABLE suppliers (
  id INTEGER PRIMARY KEY,
  name TEXT NOT NULL,
  phone TEXT
);

CREATE TABLE cash_shifts (
  id INTEGER PRIMARY KEY,
  opened_at TEXT NOT NULL,
  closed_at TEXT,
  opened_by INTEGER NOT NULL REFERENCES users(id),
  opening_cash INTEGER NOT NULL,
  expected_cash INTEGER,
  counted_cash INTEGER,
  difference INTEGER,
  note TEXT
);

CREATE TABLE sales (
  id INTEGER PRIMARY KEY,
  invoice_no TEXT NOT NULL UNIQUE,
  sale_date TEXT NOT NULL,
  customer_id INTEGER REFERENCES customers(id),
  shift_id INTEGER REFERENCES cash_shifts(id),
  subtotal INTEGER NOT NULL,
  discount INTEGER NOT NULL DEFAULT 0,
  total INTEGER NOT NULL,
  payment_status TEXT NOT NULL DEFAULT 'LUNAS'
    CHECK (payment_status IN ('LUNAS','SEBAGIAN','BELUM')),
  status TEXT NOT NULL DEFAULT 'SELESAI'
    CHECK (status IN ('SELESAI','VOID')),
  void_reason TEXT,
  voided_at TEXT,
  voided_by INTEGER REFERENCES users(id),
  created_by INTEGER NOT NULL REFERENCES users(id)
);

CREATE TABLE orders (
  id INTEGER PRIMARY KEY,
  order_no TEXT NOT NULL UNIQUE,
  created_at TEXT NOT NULL,
  customer_id INTEGER REFERENCES customers(id),
  description TEXT NOT NULL,
  estimate_total INTEGER NOT NULL DEFAULT 0,
  due_date TEXT,
  status TEXT NOT NULL DEFAULT 'DITERIMA'
    CHECK (status IN ('DITERIMA','DIKERJAKAN','SELESAI','DIAMBIL','BATAL')),
  sale_id INTEGER REFERENCES sales(id),
  created_by INTEGER NOT NULL REFERENCES users(id)
);

CREATE TABLE sale_items (
  id INTEGER PRIMARY KEY,
  sale_id INTEGER NOT NULL REFERENCES sales(id),
  item_type TEXT NOT NULL CHECK (item_type IN ('PRODUCT','SERVICE')),
  product_id INTEGER REFERENCES products(id),
  variant_id INTEGER REFERENCES service_variants(id),
  item_name TEXT NOT NULL,
  unit_name TEXT NOT NULL,
  quantity INTEGER NOT NULL,
  base_qty INTEGER NOT NULL,
  unit_price INTEGER NOT NULL,
  unit_cost INTEGER NOT NULL DEFAULT 0,
  line_total INTEGER NOT NULL
);

CREATE TABLE payments (
  id INTEGER PRIMARY KEY,
  sale_id INTEGER REFERENCES sales(id),
  order_id INTEGER REFERENCES orders(id),
  paid_at TEXT NOT NULL,
  method TEXT NOT NULL CHECK (method IN ('TUNAI','TRANSFER','QRIS')),
  amount INTEGER NOT NULL,
  shift_id INTEGER REFERENCES cash_shifts(id),
  created_by INTEGER NOT NULL REFERENCES users(id),
  CHECK (sale_id IS NOT NULL OR order_id IS NOT NULL)
);

CREATE TABLE purchases (
  id INTEGER PRIMARY KEY,
  purchase_no TEXT NOT NULL UNIQUE,
  purchase_date TEXT NOT NULL,
  supplier_id INTEGER REFERENCES suppliers(id),
  total INTEGER NOT NULL,
  note TEXT,
  created_by INTEGER NOT NULL REFERENCES users(id)
);

CREATE TABLE purchase_items (
  id INTEGER PRIMARY KEY,
  purchase_id INTEGER NOT NULL REFERENCES purchases(id),
  product_id INTEGER NOT NULL REFERENCES products(id),
  unit_name TEXT NOT NULL,
  quantity INTEGER NOT NULL,
  base_qty INTEGER NOT NULL,
  unit_price INTEGER NOT NULL,
  line_total INTEGER NOT NULL
);

CREATE TABLE stock_movements (
  id INTEGER PRIMARY KEY,
  product_id INTEGER NOT NULL REFERENCES products(id),
  moved_at TEXT NOT NULL,
  type TEXT NOT NULL CHECK (type IN
    ('PURCHASE','SALE','SERVICE_USE','VOID','ADJUSTMENT','OPNAME')),
  qty_change INTEGER NOT NULL,
  ref_type TEXT,
  ref_id INTEGER,
  note TEXT,
  created_by INTEGER REFERENCES users(id)
);

CREATE TABLE expenses (
  id INTEGER PRIMARY KEY,
  expense_date TEXT NOT NULL,
  category TEXT NOT NULL,
  description TEXT,
  amount INTEGER NOT NULL,
  from_cash INTEGER NOT NULL DEFAULT 1,
  shift_id INTEGER REFERENCES cash_shifts(id),
  created_by INTEGER NOT NULL REFERENCES users(id)
);

CREATE INDEX ix_sales_date ON sales(sale_date);
CREATE INDEX ix_sale_items_sale ON sale_items(sale_id);
CREATE INDEX ix_movements_product ON stock_movements(product_id, moved_at);
CREATE INDEX ix_payments_sale ON payments(sale_id);
CREATE INDEX ix_products_name ON products(name);

-- Data awal -------------------------------------------------------------
INSERT INTO settings (key, value) VALUES
  ('store_name',           'Toko ATK & Fotokopi'),
  ('store_address',        ''),
  ('store_phone',          ''),
  ('receipt_width_mm',     '58'),
  ('auto_print_receipt',   '0'),
  ('tier_mode',            'ALL'),   -- ALL atau MARGINAL (belum diputuskan)
  ('allow_negative_stock', '0'),
  ('invoice_prefix',       'INV');

INSERT INTO categories (name) VALUES
  ('Alat Tulis'),
  ('Kertas'),
  ('Perlengkapan Kantor'),
  ('Bahan Jilid & Laminating'),
  ('Lain-lain');
