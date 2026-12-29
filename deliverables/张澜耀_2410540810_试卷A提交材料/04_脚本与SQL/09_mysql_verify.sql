-- 张澜耀 / 2410540810
-- 在 master 上运行：mysql -u root -p --default-character-set=utf8mb4 < 09_mysql_verify.sql
USE weather;

SELECT COUNT(*) AS total_rows,
       COUNT(DISTINCT Tem_Date) AS distinct_days,
       SUM(Tem_Date IS NULL) AS null_dates,
       SUM(Tem_Max IS NULL OR Tem_Min IS NULL OR Tem_Avg IS NULL) AS rows_with_null_temperature
FROM temperature;

SELECT ROUND(AVG(Tem_Avg / 10.0), 1) AS annual_mean_c,
       ROUND(MAX(Tem_Max / 10.0), 1) AS annual_max_c,
       ROUND(MIN(Tem_Min / 10.0), 1) AS annual_min_c
FROM temperature;

-- 与 Hive 的年均值保留位数一致：本次年均 13.9943208221… ℃ → 14.0 ℃。
SELECT COUNT(*) AS days_above_annual_mean
FROM temperature
WHERE Tem_Avg / 10.0 > 14.0;

-- Tem_Date 为零填充 MM/DD，同一年内字典序即时间顺序。
SELECT Tem_Date, Tem_Max, Tem_Min, Tem_Avg
FROM temperature
ORDER BY Tem_Date
LIMIT 10;
