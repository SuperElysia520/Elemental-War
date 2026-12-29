-- 张澜耀 / 2410540810
-- 运行环境：Hadoop 2.6.5 集群上的 Hive 1.2 CLI（在 master 上执行 `hive -f 05_hive_create_table.sql`）。
-- 前置：MapReduce 成功；temperature_data 已回取到运行 Hive CLI 的 master 的 /root/temperature_data。
CREATE DATABASE IF NOT EXISTS weather;
USE weather;

DROP TABLE IF EXISTS temperature;

-- 外部表：只登记表结构，不把 HDFS 原始数据移动到 Hive 托管目录。
CREATE EXTERNAL TABLE temperature (
  t_date STRING,
  t_max  DOUBLE,
  t_min  DOUBLE,
  t_avg  DOUBLE
)
ROW FORMAT DELIMITED
FIELDS TERMINATED BY '\t'
LINES TERMINATED BY '\n'
STORED AS TEXTFILE;

-- 从本地文件系统加载 part-r-00000（每行：月/日、最高温×10、最低温×10、日均温×10）。
-- 这里一个 MapReduce 输出文件只有 365 行且已人工确认内容；不要加载到未经验收的输出。
LOAD DATA LOCAL INPATH '/root/temperature_data'
OVERWRITE INTO TABLE temperature;

SELECT * FROM temperature LIMIT 5;
