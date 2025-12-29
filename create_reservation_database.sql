CREATE TABLE IF NOT EXISTS "r-USERNAME-Reservations" (
  "Id" bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
  "Start" timestamp without time zone NOT NULL,
  "End"   timestamp without time zone NOT NULL,
  "Spaces" integer NOT NULL
);

-- Add Id column if missing
ALTER TABLE "r-demo-Reservations"
  ADD COLUMN IF NOT EXISTS "Id" bigint GENERATED ALWAYS AS IDENTITY;

-- Add primary key on Id if not already present
DO $$
BEGIN
  IF NOT EXISTS (
    SELECT 1 FROM pg_constraint c
    JOIN pg_class t ON t.oid = c.conrelid
    WHERE t.relname = 'r-demo-Reservations' AND c.contype = 'p'
  ) THEN
    ALTER TABLE "r-demo-Reservations" ADD CONSTRAINT "r-demo-Reservations_pkey" PRIMARY KEY ("Id");
  END IF;
END$$;

-- Sample data for r-demo-Reservations
INSERT INTO "r-demo-Reservations" ("Start", "End", "Spaces")
VALUES 
  ('2025-12-29 09:00:00', '2025-12-29 17:00:00', 2),
  ('2025-12-30 10:00:00', '2025-12-31 15:00:00', 1),
  ('2026-01-05 08:00:00', '2026-01-10 18:00:00', 3),
  ('2026-01-15 14:00:00', '2026-01-15 16:00:00', 1)
ON CONFLICT DO NOTHING;