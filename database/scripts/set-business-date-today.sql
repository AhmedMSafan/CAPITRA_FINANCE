-- =====================================================================================================================
-- Capitra: make the business date today (Ahmed, 11 Dec 2026)
-- Run in pgAdmin > Query Tool on CAPITRA_DB. Press F5. Safe to run again.
--
-- The business date is the business day after the last day the night batch closed (or today when it never ran). This script
-- moves it to today (Cairo time), or to the next business day when today is a weekend day or a holiday:
--   * a night batch day of today or later is removed (with its task results), and so is a day left open by a failed task;
--   * when the last closed day is before the previous business day, the previous business day is marked closed
--     ("Set by script"), so the days in between are not run one by one.
-- Nothing else changes: interest and fees are never lost, because the next run catches up every day not accrued yet.
-- =====================================================================================================================
BEGIN;

-- today in Cairo, and the previous business day (weekend days: ADM_WEEKEND_DAYS, Fri and Sat when none; holidays: ADM_HOLIDAYS)
CREATE TEMP TABLE bd_dates ON COMMIT DROP AS
WITH t AS (SELECT (now() AT TIME ZONE 'Africa/Cairo')::date AS today),
     wk AS (SELECT "DAY_OF_WEEK_NO" AS d FROM "ADM_WEEKEND_DAYS"
            UNION ALL SELECT x FROM (VALUES (5), (6)) v(x) WHERE NOT EXISTS (SELECT 1 FROM "ADM_WEEKEND_DAYS"))
SELECT t.today,
       (SELECT max(g::date) FROM generate_series(t.today - 60, t.today - 1, interval '1 day') g
         WHERE extract(dow FROM g)::int NOT IN (SELECT d FROM wk)
           AND g::date NOT IN (SELECT "HOLIDAY_DATE" FROM "ADM_HOLIDAYS")) AS previous_day
  FROM t;

-- days of today or later, and days left open, go (with their task results)
DELETE FROM "EOD_DAY_JOBS" WHERE "DAY_ID" IN (
    SELECT d."DAY_ID" FROM "EOD_DAYS" d, bd_dates b WHERE d."BUSINESS_DATE" >= b.today OR d."STATUS_CODE" = 'OPEN');
DELETE FROM "EOD_DAYS" d USING bd_dates b WHERE d."BUSINESS_DATE" >= b.today OR d."STATUS_CODE" = 'OPEN';

-- the previous business day is marked closed when the night batch is behind it
INSERT INTO "EOD_DAYS" ("BUSINESS_DATE", "STATUS_CODE", "STARTED_AT", "FINISHED_AT", "RUN_BY", "ACCRUED_TO_DATE", "CREATED_BY", "CREATED_AT", "ROW_VERSION")
SELECT b.previous_day, 'DONE', now(), now(), 'Set by script', b.previous_day, 'SCRIPT', now(), 0
  FROM bd_dates b
 WHERE b.previous_day IS NOT NULL
   AND EXISTS (SELECT 1 FROM "EOD_DAYS")
   AND NOT EXISTS (SELECT 1 FROM "EOD_DAYS" d WHERE d."BUSINESS_DATE" >= b.previous_day);

COMMIT;

-- the result: the last closed day; the business date is the business day after it (today when nothing is closed)
SELECT (now() AT TIME ZONE 'Africa/Cairo')::date AS today,
       (SELECT max("BUSINESS_DATE") FROM "EOD_DAYS") AS last_closed_day,
       (SELECT count(*) FROM "EOD_DAYS") AS days_in_history;
