-- 张澜耀 / 2410540810
-- 与 05_hive_create_table.sql 在同一 Hive CLI 会话中执行；温度先除 10 再汇总。
USE weather;

-- 1. 记录总数、日期数：MapReduce 已把同一天的小时记录归并，所以一行代表一天。
SELECT COUNT(1) AS total_rows,
       COUNT(DISTINCT t_date) AS distinct_days
FROM temperature;

-- 2. 全年平均温度。结果是摄氏度，保留一位小数供报告展示。
SELECT ROUND(AVG(t_avg / 10.0), 1) AS annual_mean_c
FROM temperature;

-- 3. 全年最高、最低温度：对所有日最高/最低值的绝对极值。
SELECT ROUND(MAX(t_max / 10.0), 1) AS annual_max_c,
       ROUND(MIN(t_min / 10.0), 1) AS annual_min_c
FROM temperature;

-- 4. 高于全年平均温度的天数（严格大于）。
--    本数据集全年均温为 13.9943208221… ℃，SQL 保留一位小数为 14.0 ℃。
--    用精确均值和 14.0 作为阈值均得到 201 天；教材的 13.9 ℃/330 天只是旧参考。
SELECT COUNT(1) AS days_above_annual_mean
FROM temperature
WHERE t_avg / 10.0 > 14.0;

-- 5. 不依赖手工阈值的稳健写法：Hive 1.2+ 支持 FROM 子句中的聚合子查询。
SELECT COUNT(1) AS days_above_unrounded_mean
FROM temperature CROSS JOIN
     (SELECT AVG(t_avg / 10.0) AS mean_c FROM temperature) annual
WHERE t_avg / 10.0 > annual.mean_c;
