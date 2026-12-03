-- 029: Campos para cálculo de IBUA (Ley 2277/2022) en productos
ALTER TABLE products ADD COLUMN IF NOT EXISTS volume_in_ml decimal(10,2);
ALTER TABLE products ADD COLUMN IF NOT EXISTS sugar_grams_per_hundred_ml decimal(6,2);
